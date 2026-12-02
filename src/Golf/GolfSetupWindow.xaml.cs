using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Windows;

namespace Daybreak.Golf;

public partial class GolfSetupWindow : Window
{
    private readonly CancellationTokenSource cancellation = new();

    public GolfSetupWindow()
    {
        InitializeComponent();
        Loaded += Download;
    }

    internal string? Executable { get; private set; }

    protected override void OnClosed(EventArgs e)
    {
        cancellation.Cancel();
        base.OnClosed(e);
    }

    private async void Download(object sender, RoutedEventArgs e)
    {
        Loaded -= Download;
        var progress = new Progress<double>(fraction =>
        {
            if (cancellation.IsCancellationRequested)
                return;
            DownloadBar.Value = fraction;
            DownloadBar.IsIndeterminate = fraction >= 1;
            Message.Text = fraction >= 1 ? "Verifying and unpacking the original release…" :
                $"Downloading from the creator’s GitHub release · {fraction:P0}";
        });
        try
        {
            Executable = await SuperVideoGolf.InstallAsync(progress, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
                DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or InvalidDataException)
        {
            if (!cancellation.IsCancellationRequested)
            {
                DownloadBar.IsIndeterminate = false;
                DownloadBar.Visibility = Visibility.Collapsed;
                Message.Text = ex is OperationCanceledException ? "The download timed out. Close this window to try again." : ex.Message;
                CloseButton.Content = "Close";
            }
        }
    }

    private void OpenRelease(object sender, RoutedEventArgs e)
    {
        try
        {
            using Process? browser = Process.Start(new ProcessStartInfo(SuperVideoGolf.ReleasePage) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            Message.Text = SuperVideoGolf.ReleasePage;
        }
    }
}
