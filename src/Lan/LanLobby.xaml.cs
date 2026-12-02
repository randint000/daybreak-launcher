using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows;

namespace Daybreak.Lan;

public partial class LanLobby : Window
{
    private readonly string game;
    private readonly string? hostSetup;
    private readonly CancellationTokenSource cancellation = new();

    internal LanLobby(Window owner, string game, int port, string? hostSetup)
    {
        this.game = game;
        this.hostSetup = hostSetup;
        InitializeComponent();
        Owner = owner;
        bool hosting = hostSetup is not null;
        Title = Heading.Text = hosting ? "Host LAN game" : "Join LAN game";
        Instructions.Text = hosting
            ? "Share an address, the port, and the pairing code with a friend on the same network."
            : "Enter the details shown by your friend. Both computers must be on the same network.";
        AddressFields.Visibility = hosting ? Visibility.Collapsed : Visibility.Visible;
        HostInfo.Visibility = hosting ? Visibility.Visible : Visibility.Collapsed;
        PortBox.Text = port.ToString();
        CodeBox.IsReadOnly = hosting;
        if (hosting)
        {
            Addresses.Text = LanPeer.LocalAddresses();
            CodeBox.Text = LanPeer.PairingCode();
        }
        ConnectButton.Content = hosting ? "Start hosting" : "Connect";
        Loaded += (_, _) =>
        {
            if (hosting) ConnectButton.Focus();
            else AddressBox.Focus();
        };
    }

    internal LanPeer? Peer { get; private set; }
    internal string? Setup { get; private set; }

    protected override void OnClosed(EventArgs e)
    {
        cancellation.Cancel();
        base.OnClosed(e);
    }

    private async void Connect(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(PortBox.Text, out int port) || port is < 1024 or > 65535)
        {
            Status.Text = "Enter a port from 1024 to 65535.";
            return;
        }

        IPAddress? address = null;
        string code = CodeBox.Text.Trim();
        if (hostSetup is null &&
            (AddressBox.Text.Trim().Split('.').Length != 4 ||
             !IPAddress.TryParse(AddressBox.Text.Trim(), out address) ||
             address.AddressFamily != AddressFamily.InterNetwork ||
             code.Length != 6 || !code.All(char.IsAsciiDigit)))
        {
            Status.Text = "Enter the host's IPv4 address and six-digit pairing code.";
            return;
        }

        ConnectButton.IsEnabled = false;
        PortBox.IsReadOnly = AddressBox.IsReadOnly = CodeBox.IsReadOnly = true;
        try
        {
            if (hostSetup is not null)
            {
                Peer = await LanPeer.HostAsync(game, port, code, hostSetup,
                    _ => Status.Text = "Waiting for your friend to connect…", cancellation.Token);
                Setup = hostSetup;
            }
            else
            {
                Status.Text = "Connecting…";
                (Peer, Setup) = await LanPeer.JoinAsync(game, address!, port, code, cancellation.Token);
            }
            if (cancellation.IsCancellationRequested)
            {
                Peer.Dispose();
                Peer = null;
                return;
            }
            DialogResult = true;
        }
        catch (Exception ex) when (LanPeer.IsNetworkError(ex))
        {
            if (cancellation.IsCancellationRequested)
                return;
            Status.Text = ex switch
            {
                InvalidDataException => ex.Message,
                SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } => "That port is already in use. Pick another port.",
                _ => "Could not connect. Check the address, port, and Windows Firewall access on the host."
            };
            ConnectButton.IsEnabled = true;
            PortBox.IsReadOnly = AddressBox.IsReadOnly = false;
            CodeBox.IsReadOnly = hostSetup is not null;
        }
    }
}
