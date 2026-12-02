using System;
using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Daybreak.Lan;

internal sealed record LanMessage(string Kind, string? Payload = null)
{
    public static LanMessage Pack<T>(string kind, T payload) => new(kind, JsonSerializer.Serialize(payload));

    public T Read<T>() => Payload is not null && JsonSerializer.Deserialize<T>(Payload) is { } value
        ? value
        : throw new InvalidDataException($"Missing {Kind} data.");
}

internal sealed class LanPeer : IDisposable
{
    private const int Protocol = 1;
    private const int FrameLimit = 4096;
    private readonly TcpClient client;
    private readonly NetworkStream stream;
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private int closed;

    private LanPeer(TcpClient client)
    {
        this.client = client;
        client.NoDelay = true;
        stream = client.GetStream();
    }

    internal static string PairingCode() => RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");

    internal static string LocalAddresses()
    {
        string[] addresses = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up &&
                              network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Select(entry => entry.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork)
            .Select(address => address.ToString()).Distinct().ToArray();
        return addresses.Length == 0 ? "127.0.0.1" : string.Join("  ·  ", addresses);
    }

    internal static async Task<LanPeer> HostAsync(string game, int port, string code, string setup,
        Action<int> listening, CancellationToken cancellation)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start(4);
        try
        {
            listening(((IPEndPoint)listener.LocalEndpoint).Port);
            while (true)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(cancellation);
                LanPeer? peer = null;
                bool joined = false;
                try
                {
                    peer = new LanPeer(client);
                    using var deadline = Deadline(cancellation, 6);
                    LanMessage message = await peer.ReceiveAsync(deadline.Token);
                    if (message.Kind == "hello" && message.Read<Hello>() == new Hello(Protocol, game, code))
                    {
                        await peer.SendAsync(new LanMessage("ready", setup), deadline.Token);
                        joined = true;
                        return peer;
                    }
                    await peer.SendAsync(new LanMessage("reject",
                        "Check the game, pairing code, and Daybreak version."), deadline.Token);
                }
                catch (Exception ex) when (!cancellation.IsCancellationRequested && IsNetworkError(ex))
                {
                    // Keep the lobby open when a connection fails before it finishes pairing.
                }
                finally
                {
                    if (!joined)
                    {
                        if (peer is null) client.Dispose();
                        else peer.Dispose();
                    }
                }
                await Task.Delay(300, cancellation);
            }
        }
        finally
        {
            listener.Stop();
        }
    }

    internal static async Task<(LanPeer Peer, string Setup)> JoinAsync(string game, IPAddress address, int port,
        string code, CancellationToken cancellation)
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            using var deadline = Deadline(cancellation, 9);
            await client.ConnectAsync(address, port, deadline.Token);
            var peer = new LanPeer(client);
            await peer.SendAsync(LanMessage.Pack("hello", new Hello(Protocol, game, code)), deadline.Token);
            LanMessage answer = await peer.ReceiveAsync(deadline.Token);
            return answer is { Kind: "ready", Payload: { } setup }
                ? (peer, setup)
                : throw new InvalidDataException(answer.Kind == "reject" ? answer.Payload : "Unexpected reply from host.");
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static CancellationTokenSource Deadline(CancellationToken cancellation, int seconds)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
        return deadline;
    }

    internal async Task SendAsync(LanMessage message, CancellationToken cancellation = default)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(message);
        if (data.Length > FrameLimit)
            throw new InvalidDataException("LAN message exceeds the allowed size.");
        byte[] frame = new byte[4 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, data.Length);
        data.CopyTo(frame.AsSpan(4));
        await sendLock.WaitAsync(cancellation);
        try
        {
            await stream.WriteAsync(frame, cancellation);
        }
        finally
        {
            sendLock.Release();
        }
    }

    internal async Task<LanMessage> ReceiveAsync(CancellationToken cancellation = default)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, cancellation);
        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length is <= 0 or > FrameLimit)
            throw new InvalidDataException("Invalid LAN frame size.");
        var data = new byte[length];
        await stream.ReadExactlyAsync(data, cancellation);
        return JsonSerializer.Deserialize<LanMessage>(data) is { Kind.Length: > 0 } message
            ? message
            : throw new InvalidDataException("Invalid LAN message.");
    }

    internal static bool IsNetworkError(Exception ex) =>
        ex is IOException or InvalidDataException or SocketException or JsonException or OperationCanceledException or ObjectDisposedException;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref closed, 1) == 0)
            client.Dispose();
    }

    private sealed record Hello(int Version, string Game, string Code);
}

internal sealed class LanSession(LanPeer peer, bool isHost, Action<LanMessage> receive, Action<string> disconnected) : IDisposable
{
    private readonly PeriodicTimer heartbeat = new(TimeSpan.FromSeconds(5));

    public bool IsHost { get; } = isHost;
    public bool Active { get; private set; } = true;

    internal async Task ReceiveLoopAsync()
    {
        _ = HeartbeatAsync();
        try
        {
            while (Active)
            {
                using var inactivity = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                LanMessage message = await peer.ReceiveAsync(inactivity.Token);
                if (Active && message.Kind != "ping")
                    receive(message);
            }
        }
        catch (Exception ex) when (LanPeer.IsNetworkError(ex))
        {
            Lost(ex is InvalidDataException or JsonException ? "The LAN match fell out of sync." :
                "The other player disconnected.");
        }
    }

    private async Task HeartbeatAsync()
    {
        while (await heartbeat.WaitForNextTickAsync() && Active)
            await SendAsync("ping", 0);
    }

    internal async Task SendAsync<T>(string kind, T payload)
    {
        if (!Active)
            return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await peer.SendAsync(LanMessage.Pack(kind, payload), timeout.Token);
        }
        catch (Exception ex) when (LanPeer.IsNetworkError(ex))
        {
            Lost("The other player disconnected.");
        }
    }

    private void Lost(string reason)
    {
        if (!Active)
            return;
        Dispose();
        disconnected(reason);
    }

    public void Dispose()
    {
        if (!Active)
            return;
        Active = false;
        heartbeat.Dispose();
        peer.Dispose();
    }
}
