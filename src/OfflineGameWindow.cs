using System;
using System.IO;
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
    private readonly string package;
    private readonly string directory;
    private readonly string path;
    private bool closed;

    internal OfflineGameWindow(CatalogGame game, string path)
        : this(game.Title, game.Package, GameCatalog.PackageDirectory(game), path)
    {
    }

    internal OfflineGameWindow(string title, string package, string directory, string path)
    {
        this.package = package;
        this.directory = directory;
        this.path = path;
        Title = $"{title} | Daybreak";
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
        view.Dispose();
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
            string host = $"{package}.daybreak.invalid";
            core.SetVirtualHostNameToFolderMapping(host, directory, CoreWebView2HostResourceAccessKind.DenyCors);
            var origin = new Uri($"https://{host}/");
            string relative = Path.GetRelativePath(directory, path).Replace('\\', '/');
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
            core.Navigate(new Uri(origin, relative).AbsoluteUri);

            bool IsLocal(string address) => Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme is "data" or "blob" or "about" || origin.IsBaseOf(uri));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or
            UnauthorizedAccessException or System.Runtime.InteropServices.COMException or
            System.ComponentModel.Win32Exception)
        {
            if (!closed)
                status.Text = $"Could not open the offline game. {ex.Message}";
        }
    }
}
