using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Daybreak;

internal static class LanChecks
{
    internal static async Task RunAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        CancellationToken token = deadline.Token;
        string roomName = $"Test {Guid.NewGuid():N}"[..18];
        using var host = new LanChatHost(roomName);
        var hostPlayer = new LanPlayer(Guid.NewGuid(), "Robin");
        var visitor = new LanPlayer(Guid.NewGuid(), "Jun");
        using var first = await LanChatClient.JoinAsync(host.LocalAddress, hostPlayer, token);
        Expect(first.RoomName == roomName, "Host received the room name.");
        await ReadUntilAsync(first, packet => packet.Kind == "players", token);

        using var second = await LanChatClient.JoinAsync(host.Address, visitor, token);
        await ReadUntilAsync(first, packet => packet.Players?.Length == 2, token);
        await ReadUntilAsync(second, packet => packet.Players?.Length == 2, token);
        await second.SpeakAsync("Ready to play ♟", token);
        foreach (LanChatClient client in new[] { first, second })
        {
            LanPacket chat = await ReadUntilAsync(client, packet => packet.Kind == "chat", token);
            Expect(chat.Player == visitor && chat.Text == "Ready to play ♟", "Both clients see the attributed message.");
        }

        try
        {
            using var duplicate = await LanChatClient.JoinAsync(host.Address, visitor, token);
            throw new InvalidOperationException("The same player joined twice.");
        }
        catch (EndOfStreamException) { }

        if (!IPAddress.IsLoopback(host.Address.Address))
        {
            var nearby = await LanDiscovery.FindAsync(token);
            Expect(nearby.Any(room => room.Name == roomName && room.Address.Port == host.Address.Port),
                "The hosted room appears in UDP discovery.");
            Console.WriteLine("Verified LAN discovery on the local adapter.");
        }
        else
            Console.WriteLine("No active LAN adapter was available for broadcast discovery.");

        second.Dispose();
        await ReadUntilAsync(first, packet => packet.Players?.Length == 1, token);
        using var rejoined = await LanChatClient.JoinAsync(host.Address, visitor, token);
        await ReadUntilAsync(rejoined, packet => packet.Players?.Length == 2, token);
        host.Dispose();
        try
        {
            await first.ReadAsync(token);
            await first.ReadAsync(token);
            throw new InvalidOperationException("The client remained open after the host exited.");
        }
        catch (EndOfStreamException) { }

        byte[] oversized = [0, 0, 16, 1];
        try
        {
            using var stream = new MemoryStream(oversized);
            await LanWire.ReadAsync(stream, token);
            throw new InvalidOperationException("The oversized frame was accepted.");
        }
        catch (InvalidDataException) { }
        Console.WriteLine("Verified LAN chat with two clients, sender labels, duplicate handling, reconnect, and host shutdown.");
    }

    private static async Task<LanPacket> ReadUntilAsync(LanChatClient client, Func<LanPacket, bool> matches,
        CancellationToken token)
    {
        while (true)
        {
            LanPacket packet = await client.ReadAsync(token);
            if (matches(packet))
                return packet;
        }
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
