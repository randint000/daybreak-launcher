using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Daybreak;

internal sealed record LanRoom(Guid Id, string Name, IPEndPoint Address);

internal static class LanDiscovery
{
    private const int Port = 40957;
    private static readonly byte[] Query = "Daybreak LAN chat v1"u8.ToArray();

    internal static IPAddress HostAddress => Networks()
        .OrderByDescending(network => network.HasGateway)
        .Select(network => network.Address)
        .FirstOrDefault() ?? IPAddress.Loopback;

    internal static bool IsLocal(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        if (IPAddress.IsLoopback(address))
            return true;
        byte[] bytes = address.GetAddressBytes();
        if (bytes[0] is 0 or 127 or >= 224)
            return false;
        uint numeric = AsNumber(address);
        return Networks().Any(network => (numeric & network.Mask) == (AsNumber(network.Address) & network.Mask)
            && numeric != (AsNumber(network.Address) | ~network.Mask));
    }

    internal static async Task<IReadOnlyList<LanRoom>> FindAsync(CancellationToken token)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.EnableBroadcast = true;
        var targets = Networks().Select(network => network.Broadcast).Append(IPAddress.Broadcast).Distinct();
        foreach (IPAddress address in targets)
        {
            try { await udp.SendAsync(Query, new IPEndPoint(address, Port), token).ConfigureAwait(false); }
            catch (SocketException) { }
        }

        var results = new Dictionary<Guid, LanRoom>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMilliseconds(800));
        try
        {
            while (results.Count < 24)
            {
                UdpReceiveResult response = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                if (response.Buffer.Length > 512 || !IsLocal(response.RemoteEndPoint.Address))
                    continue;
                Announcement? room;
                try { room = JsonSerializer.Deserialize<Announcement>(response.Buffer); }
                catch (JsonException) { continue; }
                if (room is { Id: var id, Port: > 0 and <= 65535 } && id != Guid.Empty &&
                    LanWire.Clean(room.Name, LanWire.NameLimit) is { } name)
                    results[id] = new LanRoom(id, name, new IPEndPoint(response.RemoteEndPoint.Address, room.Port));
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return results.Values.OrderBy(room => room.Name).ToArray();
    }

    internal static async Task AnnounceAsync(Guid id, string name, int tcpPort, CancellationToken token)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
        byte[] reply = JsonSerializer.SerializeToUtf8Bytes(new Announcement(id, name, tcpPort));
        while (!token.IsCancellationRequested)
        {
            UdpReceiveResult request = await udp.ReceiveAsync(token).ConfigureAwait(false);
            if (request.Buffer.AsSpan().SequenceEqual(Query) && IsLocal(request.RemoteEndPoint.Address))
                await udp.SendAsync(reply, request.RemoteEndPoint, token).ConfigureAwait(false);
        }
    }

    private static IEnumerable<Network> Networks()
    {
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;
            IPInterfaceProperties properties = adapter.GetIPProperties();
            bool gateway = properties.GatewayAddresses.Any(entry =>
                entry.Address.AddressFamily == AddressFamily.InterNetwork && !entry.Address.Equals(IPAddress.Any));
            foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.IPv4Mask is not { } mask)
                    continue;
                uint subnetMask = AsNumber(mask);
                if (subnetMask == 0 || subnetMask >= 0xfffffffe)
                    continue;
                uint broadcast = AsNumber(unicast.Address) | ~subnetMask;
                yield return new Network(unicast.Address, subnetMask, new IPAddress(
                    new byte[] { (byte)(broadcast >> 24), (byte)(broadcast >> 16), (byte)(broadcast >> 8), (byte)broadcast }), gateway);
            }
        }
    }

    private static uint AsNumber(IPAddress address) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());

    private sealed record Network(IPAddress Address, uint Mask, IPAddress Broadcast, bool HasGateway);
    private sealed record Announcement(Guid Id, string Name, int Port);
}
