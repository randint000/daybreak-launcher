using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Daybreak;

public partial class FriendsWindow : Window
{
    private readonly LauncherPreferences preferences = LauncherPreferences.Current;
    private readonly ObservableCollection<ChatLine> conversation = [];
    private readonly CancellationTokenSource closing = new();
    private readonly Action dismiss;
    private LanPlayer[] players = [];
    private LanChatHost? host;
    private LanChatClient? client;
    private bool connecting;
    private bool searching;
    private bool sending;
    private bool isClosing;

    internal FriendsWindow(Action dismiss)
    {
        this.dismiss = dismiss;
        InitializeComponent();
        Nickname.Text = preferences.LanNickname;
        Messages.ItemsSource = conversation;
        UpdatePeople();
        Status.Text = "Host or join a room on your Wi-Fi or wired network.";
    }

    internal void Present(nint foreground, string shortcut)
    {
        ShortcutLabel.Text = shortcut;
        PlaceOnMonitor(foreground);
        Show();
        Activate();
        if (client is null)
        {
            if (string.IsNullOrWhiteSpace(Nickname.Text))
                Nickname.Focus();
            else
                RoomList.Focus();
            _ = FindRoomsAsync();
        }
        else
        {
            if (conversation.Count > 0)
                Messages.ScrollIntoView(conversation[^1]);
            MessageInput.Focus();
        }
    }

    internal void Release()
    {
        isClosing = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!isClosing)
        {
            e.Cancel = true;
            Dispatcher.BeginInvoke(dismiss);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        isClosing = true;
        closing.Cancel();
        Disconnect();
        closing.Dispose();
        base.OnClosed(e);
    }

    private void DismissOverlay(object sender, RoutedEventArgs e) => dismiss();
    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (IsVisible && !isClosing)
            Hide();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        dismiss();
        e.Handled = true;
    }

    private async void RefreshRooms(object sender, RoutedEventArgs e) => await FindRoomsAsync();

    private async Task FindRoomsAsync()
    {
        if (searching || client is not null || closing.IsCancellationRequested)
            return;
        searching = true;
        RefreshButton.IsEnabled = false;
        NoRooms.Text = "Looking for nearby rooms…";
        try
        {
            IReadOnlyList<LanRoom> rooms = await LanDiscovery.FindAsync(closing.Token);
            Guid? selected = (RoomList.SelectedItem as LanRoom)?.Id;
            RoomList.ItemsSource = rooms;
            RoomList.SelectedItem = rooms.FirstOrDefault(room => room.Id == selected);
            NoRooms.Visibility = rooms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            NoRooms.Text = "No rooms found. Enter the host address to join directly.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is SocketException or System.Net.NetworkInformation.NetworkInformationException)
        {
            NoRooms.Visibility = Visibility.Visible;
            NoRooms.Text = "Nearby discovery is unavailable. Use the host address.";
        }
        finally
        {
            searching = false;
            RefreshButton.IsEnabled = true;
        }
    }

    private void SelectRoom(object sender, SelectionChangedEventArgs e)
    {
        if (RoomList.SelectedItem is LanRoom room)
            HostAddress.Text = room.Address.ToString();
    }

    private async void JoinFromList(object sender, MouseButtonEventArgs e)
    {
        if (RoomList.SelectedItem is LanRoom room &&
            ItemsControl.ContainerFromElement(RoomList, (DependencyObject)e.OriginalSource) is not null)
            await ConnectAsync(room.Address, false);
    }

    private async void JoinRoom(object sender, RoutedEventArgs e)
    {
        if (IPEndPoint.TryParse(HostAddress.Text.Trim(), out IPEndPoint? address) &&
            address.AddressFamily == AddressFamily.InterNetwork && address.Port > 0)
            await ConnectAsync(address, false);
        else
            Status.Text = "Enter the address and port shown in the host’s Friends overlay.";
    }

    private async void HostRoom(object sender, RoutedEventArgs e) => await ConnectAsync(null, true);

    private async Task ConnectAsync(IPEndPoint? address, bool create)
    {
        if (connecting || client is not null || closing.IsCancellationRequested)
            return;
        if (LanWire.Clean(Nickname.Text, LanWire.NameLimit) is not { } nickname)
        {
            Status.Text = "Choose a nickname to enter a room.";
            Nickname.Focus();
            return;
        }

        connecting = true;
        Lobby.IsEnabled = false;
        Status.Text = create ? "Opening your room…" : "Joining the room…";
        CancellationToken token = closing.Token;
        try
        {
            if (create)
                host = new LanChatHost(nickname);
            var me = new LanPlayer(preferences.LanIdentity, nickname);
            LanChatClient connected = await LanChatClient.JoinAsync(host?.LocalAddress ?? address!, me, token);
            if (token.IsCancellationRequested)
            {
                connected.Dispose();
                return;
            }
            client = connected;
            preferences.LanNickname = nickname;
            bool saved = preferences.Save();
            RoomTitle.Text = $"{connected.RoomName} · room chat";
            RoomAddress.Text = (host?.Address ?? address)!.ToString();
            CopyButton.Visibility = create ? Visibility.Visible : Visibility.Collapsed;
            Lobby.Visibility = Visibility.Collapsed;
            Chat.Visibility = Visibility.Visible;
            MessageInput.Focus();
            Status.Text = saved ? (create ? "Share your address if a friend can’t see the room." : "Joined the room.")
                : "Room connected. Your nickname could not be saved.";
            _ = ReadChatAsync(connected, token);
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            Disconnect();
            if (!token.IsCancellationRequested)
                Status.Text = create
                    ? "Couldn’t host a room. Check your local network and try again."
                    : "Couldn’t join. Check the host address and confirm the room is still open.";
        }
        finally
        {
            connecting = false;
            Lobby.IsEnabled = true;
        }
    }

    private async Task ReadChatAsync(LanChatClient current, CancellationToken token)
    {
        try
        {
            while (ReferenceEquals(client, current))
            {
                LanPacket packet = await current.ReadAsync(token);
                if (!ReferenceEquals(client, current) || token.IsCancellationRequested)
                    return;
                if (packet.Kind == "players" && packet.Players is { Length: <= LanWire.RoomLimit } updated)
                {
                    players = updated.Select(LanWire.ValidPlayer).OfType<LanPlayer>().DistinctBy(player => player.Id).ToArray();
                    UpdatePeople();
                }
                else if (packet.Kind == "chat" && LanWire.ValidPlayer(packet.Player) is { } player &&
                         LanWire.Clean(packet.Text, LanWire.TextLimit) is { } text)
                {
                    if (conversation.Count >= 160)
                        conversation.RemoveAt(0);
                    var line = new ChatLine(player.Id == preferences.LanIdentity ? $"{player.Name} · you" : player.Name, text);
                    conversation.Add(line);
                    if (IsVisible)
                        Messages.ScrollIntoView(line);
                }
            }
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            if (ReferenceEquals(client, current) && !token.IsCancellationRequested)
            {
                Disconnect();
                Status.Text = "The room was closed or disconnected.";
                if (IsVisible)
                    _ = FindRoomsAsync();
            }
        }
    }

    private async void SendMessage(object sender, RoutedEventArgs e) => await SendAsync();

    private async void MessageKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SendAsync();
        }
    }

    private async Task SendAsync()
    {
        if (sending || client is not { } current || LanWire.Clean(MessageInput.Text, LanWire.TextLimit) is not { } text)
            return;
        sending = true;
        SendButton.IsEnabled = false;
        CancellationToken token = closing.Token;
        try
        {
            await current.SpeakAsync(text, token);
            if (ReferenceEquals(client, current) && MessageInput.Text.Trim() == text)
                MessageInput.Clear();
            await Task.Delay(225, token);
        }
        catch (Exception ex) when (LanWire.IsDisconnect(ex))
        {
            if (ReferenceEquals(client, current))
            {
                Disconnect();
                Status.Text = "The room disconnected before the message could be sent.";
            }
        }
        finally
        {
            sending = false;
            SendButton.IsEnabled = true;
        }
    }

    private void LeaveRoom(object sender, RoutedEventArgs e)
    {
        Disconnect();
        Status.Text = "You left the room.";
        _ = FindRoomsAsync();
    }

    private void Disconnect()
    {
        LanChatClient? oldClient = client;
        client = null;
        oldClient?.Dispose();
        host?.Dispose();
        host = null;
        players = [];
        conversation.Clear();
        MessageInput.Clear();
        Chat.Visibility = Visibility.Collapsed;
        Lobby.Visibility = Visibility.Visible;
        UpdatePeople();
    }

    private void CopyAddress(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(RoomAddress.Text);
            Status.Text = "Room address copied.";
        }
        catch (ExternalException)
        {
            Status.Text = "Copy is unavailable. Share the address shown below the room name.";
        }
    }

    private void UpdatePeople()
    {
        Guid? previous = (People.SelectedItem as PersonRow)?.Player.Id;
        HashSet<Guid> present = players.Select(player => player.Id).ToHashSet();
        HashSet<Guid> saved = preferences.LanFriends.Select(player => player.Id).ToHashSet();
        var rows = players.Select(player => new PersonRow(player, player.Id == preferences.LanIdentity ? "You" :
                saved.Contains(player.Id) ? "Friend · in room" : "In room", saved.Contains(player.Id)))
            .Concat(preferences.LanFriends.Where(player => !present.Contains(player.Id))
                .Select(player => new PersonRow(player, "Saved friend", true)))
            .ToArray();
        People.ItemsSource = rows;
        People.SelectedItem = rows.FirstOrDefault(row => row.Player.Id == previous);
        PeopleSummary.Text = rows.Length == 0 ? "Join a room to meet and save friends." :
            $"{players.Length} in room · {saved.Count} saved";
        UpdateFriendAction();
    }

    private void SelectPerson(object sender, SelectionChangedEventArgs e) => UpdateFriendAction();

    private void UpdateFriendAction()
    {
        var selected = People.SelectedItem as PersonRow;
        SaveFriendButton.Content = selected?.Saved == true ? "Remove friend" : "Save friend";
        SaveFriendButton.IsEnabled = selected is not null && selected.Player.Id != preferences.LanIdentity;
    }

    private void ToggleFriend(object sender, RoutedEventArgs e)
    {
        if (People.SelectedItem is not PersonRow row || row.Player.Id == preferences.LanIdentity)
            return;
        if (!row.Saved && preferences.LanFriends.Count >= 100)
        {
            Status.Text = "Your saved friends list is full.";
            return;
        }
        List<LanPlayer> before = preferences.LanFriends;
        preferences.LanFriends = row.Saved ? before.Where(player => player.Id != row.Player.Id).ToList()
            : [.. before, row.Player];
        if (preferences.Save())
            Status.Text = row.Saved ? $"Removed {row.Player.Name}." : $"Saved {row.Player.Name} as a friend.";
        else
        {
            preferences.LanFriends = before;
            Status.Text = "Could not save the friends list.";
        }
        UpdatePeople();
    }

    private void PlaceOnMonitor(nint foreground)
    {
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        nint monitor = MonitorFromWindow(foreground, 2);
        if (!GetMonitorInfo(monitor, ref info))
            return;
        int availableWidth = info.Work.Right - info.Work.Left;
        int availableHeight = info.Work.Bottom - info.Work.Top;
        if (MonitorFromWindow(handle, 2) != monitor)
            SetWindowPos(handle, 0, info.Work.Left + availableWidth / 4, info.Work.Top + availableHeight / 4,
                0, 0, 0x0015);
        double scale = Math.Max(GetDpiForWindow(handle), 96u) / 96.0;
        Width = Math.Min(780, (availableWidth - 24) / scale);
        Height = Math.Min(548, (availableHeight - 24) / scale);
        int width = (int)Math.Round(Width * scale);
        int height = (int)Math.Round(Height * scale);
        SetWindowPos(handle, 0, info.Work.Left + (availableWidth - width) / 2,
            info.Work.Top + (availableHeight - height) / 2, width, height, 0x0014);
    }

    private sealed record ChatLine(string Sender, string Text);
    private sealed record PersonRow(LanPlayer Player, string Status, bool Saved);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectBounds { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public RectBounds Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
