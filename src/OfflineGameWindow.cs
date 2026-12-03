using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Daybreak;

internal sealed class OfflineGameWindow : Window
{
    private readonly WebView2 view = new();
    private readonly TextBlock status = new()
    {
        Text = "Opening game…",
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(22)
    };
    private readonly CatalogGame game;
    private readonly string path;
    private readonly CancellationTokenSource closing = new();
    private Process? service;
    private bool closed;

    internal OfflineGameWindow(CatalogGame game, string path)
    {
        this.game = game;
        this.path = path;
        Title = $"{game.Title} | Daybreak";
        Width = 1100;
        Height = 800;
        MinWidth = 540;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "AppBackground");
        status.SetResourceReference(TextBlock.ForegroundProperty, "BodyText");
        view.Visibility = Visibility.Hidden;
        var layout = new Grid();
        layout.Children.Add(view);
        layout.Children.Add(status);
        Content = layout;
        Loaded += OpenGame;
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        closing.Cancel();
        view.Dispose();
        if (service is not null)
        {
            try
            {
                if (!service.HasExited)
                    service.Kill();
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            service.Dispose();
        }
        base.OnClosed(e);
    }

    private async void OpenGame(object sender, RoutedEventArgs e)
    {
        Loaded -= OpenGame;
        try
        {
            string runtime = Path.Combine(AppContext.BaseDirectory, "WebView2Runtime");
            string? fixedRuntime = File.Exists(Path.Combine(runtime, "msedgewebview2.exe")) ? runtime : null;
            string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Daybreak", "OfflineGameData");
            var options = new CoreWebView2EnvironmentOptions(
                "--disable-background-networking --no-pings --disable-component-update");
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(fixedRuntime, profile, options);
            if (closed)
                return;

            await view.EnsureCoreWebView2Async(environment);
            if (closed)
                return;

            CoreWebView2 core = view.CoreWebView2;
            string host = $"{game.Package}.daybreak.invalid";
            Uri origin;
            string address;
            if (game.Kind == GameKind.CardService)
            {
                origin = await StartCards();
                if (closed)
                    return;
                await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    "if (location.hostname === '127.0.0.1' && !localStorage.getItem('i18n_lang')) localStorage.setItem('i18n_lang', 'en');");
                if (closed)
                    return;
                address = new Uri(origin, $"#/{game.Route}").AbsoluteUri;
            }
            else
            {
                core.SetVirtualHostNameToFolderMapping(host, GameCatalog.PackageDirectory(game),
                    CoreWebView2HostResourceAccessKind.DenyCors);
                origin = new Uri($"https://{host}/");
                string relative = Path.GetRelativePath(GameCatalog.PackageDirectory(game), path).Replace('\\', '/');
                address = new Uri(origin, relative).AbsoluteUri;
            }
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            core.NavigationStarting += (_, args) => args.Cancel = !IsLocal(args.Uri);
            core.FrameNavigationStarting += (_, args) => args.Cancel = !IsLocal(args.Uri);
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
                CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += (_, args) =>
            {
                if (!IsLocal(args.Request.Uri))
                    args.Response = environment.CreateWebResourceResponse(null, 403, "Offline game", "");
            };
            core.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess)
                {
                    status.Visibility = Visibility.Collapsed;
                    view.Visibility = Visibility.Visible;
                    view.Focus();
                }
                else if (args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    status.Text = args.HttpStatusCode >= 400
                        ? $"The bundled game returned HTTP {args.HttpStatusCode}."
                        : $"The bundled game could not open. {args.WebErrorStatus}";
                    status.Visibility = Visibility.Visible;
                    view.Visibility = Visibility.Hidden;
                }
            };
            core.Navigate(address);

            bool IsLocal(string address) => Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme is "data" or "blob" or "about" || origin.IsBaseOf(uri));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or
            UnauthorizedAccessException or System.Runtime.InteropServices.COMException or
            System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            if (!closed)
                status.Text = $"Could not open the offline game. {ex.Message}";
        }
    }

    private async Task<Uri> StartCards()
    {
        var start = new ProcessStartInfo(path)
        {
            WorkingDirectory = Path.GetDirectoryName(path)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        foreach (string argument in new[] { "web", "--host", "127.0.0.1", "--port", "0" })
            start.ArgumentList.Add(argument);
        start.Environment["LOG_LEVEL"] = "info";
        start.Environment["LOG_FORMAT"] = "json";
        Process process = Process.Start(start) ?? throw new InvalidOperationException("The card game could not start.");
        service = process;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        StreamReader log = process.StandardError;
        while (await log.ReadLineAsync(timeout.Token) is { } line)
        {
            try
            {
                using var json = JsonDocument.Parse(line);
                JsonElement root = json.RootElement;
                if (root.TryGetProperty("msg", out var message) && message.GetString() == "web server listening" &&
                    root.TryGetProperty("addr", out var bind) && Uri.TryCreate($"http://{bind.GetString()}/",
                        UriKind.Absolute, out Uri? origin) && origin.Host == "127.0.0.1" && origin.Port > 0)
                {
                    _ = DrainLog(log);
                    return origin;
                }
            }
            catch (JsonException) { }
        }
        throw new InvalidOperationException("The card game stopped before it opened.");
    }

    private static async Task DrainLog(StreamReader log)
    {
        try
        {
            char[] buffer = new char[1024];
            while (await log.ReadAsync(buffer).ConfigureAwait(false) > 0) { }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }
}
