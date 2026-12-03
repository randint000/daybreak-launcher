using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Daybreak;

internal sealed record LanPlayer(Guid Id, string Name);
internal sealed record LanPacket(string Kind, LanPlayer? Player = null, string? Text = null, LanPlayer[]? Players = null);

internal static class LanWire
{
    internal const int NameLimit = 24;
    internal const int TextLimit = 400;
    internal const int RoomLimit = 12;
    private const int FrameLimit = 4096;

    internal static string? Clean(string? text, int limit)
    {
        text = text?.Trim();
        return text is { Length: > 0 } && text.Length <= limit &&
            !text.Any(char.IsControl) ? text : null;
    }

    internal static LanPlayer? ValidPlayer(LanPlayer? player) =>
        player is { Id: var id } && id != Guid.Empty && Clean(player.Name, NameLimit) is { } name
            ? new LanPlayer(id, name) : null;

    internal static async Task SendAsync(Stream stream, LanPacket packet, CancellationToken token)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(packet);
        if (body.Length > FrameLimit)
            throw new InvalidDataException("Chat packet is too large.");
        byte[] frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        await stream.WriteAsync(frame, token).ConfigureAwait(false);
    }

    internal static async Task<LanPacket> ReadAsync(Stream stream, CancellationToken token)
    {
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length is <= 0 or > FrameLimit)
            throw new InvalidDataException("Invalid chat packet size.");
        byte[] body = new byte[length];
        await stream.ReadExactlyAsync(body, token).ConfigureAwait(false);
        return JsonSerializer.Deserialize<LanPacket>(body) ?? throw new InvalidDataException("Empty chat packet.");
    }

    internal static bool IsDisconnect(Exception error) =>
        error is IOException or SocketException or ObjectDisposedException or OperationCanceledException or JsonException
            or NetworkInformationException;
}

internal sealed class LanChatHost : IDisposable
{
    private readonly object gate = new();
    private readonly TcpListener listener = new(IPAddress.Any, 0);
    private readonly CancellationTokenSource closing = new();
    private readonly Dictionary<TcpClient, Peer> peers = [];
    private bool disposed;

    internal LanChatHost(string name)
    {
        Name = LanWire.Clean(name, LanWire.NameLimit) ?? throw new ArgumentException("Enter a room name.");
        IPAddress address = LanDiscovery.HostAddress;
        listener.Start(LanWire.RoomLimit);
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Address = new IPEndPoint(address, port);
        LocalAddress = new IPEndPoint(IPAddress.Loopback, port);
        _ = AcceptAsync(closing.Token);
        _ = PublishAsync(Guid.NewGuid(), port, closing.Token);
    }

    internal string Name { get; }
    internal IPEndPoint Address { get; }
    internal IPEndPoint LocalAddress { get; }

    private async Task PublishAsync(Guid id, int port, CancellationToken token)
    {
        try { await LanDiscovery.AnnounceAsync(id, Name, port, token).ConfigureAwait(false); }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            if (!token.IsCancellationRequested)
                Trace.WriteLine($"Daybreak room discovery stopped: {ex.Message}");
        }
    }

    private async Task AcceptAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                if (client.Client.RemoteEndPoint is IPEndPoint remote && LanDiscovery.IsLocal(remote.Address))
                {
                    lock (gate)
                    {
                        if (!disposed && peers.Count < LanWire.RoomLimit)
                        {
                            var peer = new Peer(client);
                            peers.Add(client, peer);
                            _ = RunPeerAsync(peer, token);
                            continue;
                        }
                    }
                }
                client.Dispose();
            }
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            if (!token.IsCancellationRequested)
            {
                Trace.WriteLine($"Daybreak room listener stopped: {ex.Message}");
                Dispose();
            }
        }
    }

    private async Task RunPeerAsync(Peer peer, CancellationToken token)
    {
        try
        {
            peer.Client.NoDelay = true;
            using NetworkStream stream = peer.Client.GetStream();
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(token);
            handshake.CancelAfter(TimeSpan.FromSeconds(5));
            LanPacket message = await LanWire.ReadAsync(stream, handshake.Token).ConfigureAwait(false);
            if (message.Kind != "hello" || LanWire.ValidPlayer(message.Player) is not { } player)
                return;

            lock (gate)
            {
                if (disposed || peers.Values.Any(other => other.Player?.Id == player.Id))
                    return;
                peer.Player = player;
                peer.Outgoing.Writer.TryWrite(new LanPacket("welcome", Text: Name));
                Broadcast(new LanPacket("players", Players: CurrentPlayers()));
            }

            Task send = SendPeerAsync(peer, stream, token);
            try
            {
                while (!token.IsCancellationRequested)
                {
                    LanPacket packet = await LanWire.ReadAsync(stream, token).ConfigureAwait(false);
                    if (packet.Kind != "say" || LanWire.Clean(packet.Text, LanWire.TextLimit) is not { } text)
                        return;
                    if (peer.LastMessage.IsRunning && peer.LastMessage.ElapsedMilliseconds < 200)
                        continue;
                    peer.LastMessage.Restart();
                    lock (gate)
                        Broadcast(new LanPacket("chat", player, text));
                }
            }
            finally
            {
                peer.Outgoing.Writer.TryComplete();
                peer.Client.Dispose();
                await send.ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex)) { }
        finally
        {
            peer.Client.Dispose();
            lock (gate)
            {
                if (peers.Remove(peer.Client) && peer.Player is not null)
                    Broadcast(new LanPacket("players", Players: CurrentPlayers()));
            }
        }
    }

    private static async Task SendPeerAsync(Peer peer, Stream stream, CancellationToken token)
    {
        try
        {
            await foreach (LanPacket packet in peer.Outgoing.Reader.ReadAllAsync(token).ConfigureAwait(false))
                await LanWire.SendAsync(stream, packet, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            peer.Client.Dispose();
        }
    }

    private LanPlayer[] CurrentPlayers() => peers.Values.Select(peer => peer.Player).OfType<LanPlayer>().ToArray();

    private void Broadcast(LanPacket packet)
    {
        foreach (Peer peer in peers.Values.Where(peer => peer.Player is not null))
        {
            if (!peer.Outgoing.Writer.TryWrite(packet))
                peer.Client.Dispose();
        }
    }

    public void Dispose()
    {
        TcpClient[] connected;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            connected = peers.Keys.ToArray();
            peers.Clear();
        }
        closing.Cancel();
        listener.Stop();
        foreach (TcpClient client in connected)
            client.Dispose();
        closing.Dispose();
    }

    private sealed class Peer(TcpClient client)
    {
        public TcpClient Client { get; } = client;
        public LanPlayer? Player { get; set; }
        public Channel<LanPacket> Outgoing { get; } = Channel.CreateBounded<LanPacket>(64);
        public Stopwatch LastMessage { get; } = new();
    }
}

internal sealed class LanChatClient : IDisposable
{
    private readonly TcpClient client;
    private readonly NetworkStream stream;

    private LanChatClient(TcpClient client, NetworkStream stream, string name)
    {
        this.client = client;
        this.stream = stream;
        RoomName = name;
    }

    internal string RoomName { get; }

    internal static async Task<LanChatClient> JoinAsync(IPEndPoint address, LanPlayer player, CancellationToken token)
    {
        if (!LanDiscovery.IsLocal(address.Address))
            throw new IOException("Enter the host address shown in Friends on your local network.");
        var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await client.ConnectAsync(address.Address, address.Port, timeout.Token).ConfigureAwait(false);
            NetworkStream stream = client.GetStream();
            await LanWire.SendAsync(stream, new LanPacket("hello", player), timeout.Token).ConfigureAwait(false);
            LanPacket welcome = await LanWire.ReadAsync(stream, timeout.Token).ConfigureAwait(false);
            if (welcome.Kind != "welcome" || LanWire.Clean(welcome.Text, LanWire.NameLimit) is not { } name)
                throw new IOException("The host did not accept the connection.");
            return new LanChatClient(client, stream, name);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    internal Task SpeakAsync(string text, CancellationToken token) =>
        LanWire.SendAsync(stream, new LanPacket("say", Text: text), token);

    internal Task<LanPacket> ReadAsync(CancellationToken token) => LanWire.ReadAsync(stream, token);

    public void Dispose() => client.Dispose();
}
