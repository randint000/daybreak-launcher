using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

namespace Daybreak;

public partial class MainWindow : Window
{
    private readonly Dictionary<GameEntry, Window> openGames = new();
    private readonly ObservableCollection<GameEntry> entries = new(GameLibrary.Entries);
    private readonly List<ExternalGame> externalGames = ExternalGames.Load();
    private bool closing;

    public MainWindow()
    {
        InitializeComponent();
        VersionLabel.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        foreach (ExternalGame game in externalGames)
            entries.Add(GameLibrary.ForExternal(game));
        GameList.ItemsSource = entries;
        GameList.SelectedIndex = 0;
        HideLauncherOption.IsChecked = LauncherPreferences.Current.HideLauncherWhilePlaying;
        RefreshShortcut();
    }

    protected override void OnClosed(EventArgs e)
    {
        closing = true;
        base.OnClosed(e);
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (SettingsPanel is null)
            return;
        bool library = LibraryTab.IsChecked == true;
        LibraryPanel.Visibility = library ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        if (!library)
            RefreshShortcut();
    }

    private void SelectGame(object sender, RoutedEventArgs e)
    {
        Featured.DataContext = GameList.SelectedItem;
        RemoveExternalButton.Visibility = GameList.SelectedItem is GameEntry { External: not null }
            ? Visibility.Visible : Visibility.Collapsed;
        ShowLaunchStatus("");
    }

    private void PlaySelected(object sender, RoutedEventArgs e)
    {
        if (e is MouseButtonEventArgs mouse &&
            System.Windows.Controls.ItemsControl.ContainerFromElement(GameList, (DependencyObject)mouse.OriginalSource) is null)
            return;
        if (GameList.SelectedItem is not GameEntry game)
            return;
        if (game.External is { } external)
        {
            LaunchExecutable(external.Title, external.Path);
            return;
        }
        if (game.PrepareExecutable is { } prepare)
        {
            if (prepare(this) is { } path)
                LaunchExecutable(game.Title, path);
            return;
        }

        if (openGames.TryGetValue(game, out Window? existing))
        {
            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        if (game.OpenWindow?.Invoke() is not { } window)
            return;
        openGames.Add(game, window);
        window.Closed += (_, _) =>
        {
            openGames.Remove(game);
            if (!closing && !IsVisible)
            {
                Show();
                Activate();
            }
        };
        window.Show();
        if (LauncherPreferences.Current.HideLauncherWhilePlaying)
            Hide();
    }

    private async void LaunchExecutable(string title, string executable)
    {
        bool hidden = false;
        try
        {
            string path = ExternalGames.FindExecutable(executable);
            using Process? process = Process.Start(new ProcessStartInfo(path)
                { WorkingDirectory = Path.GetDirectoryName(path)!, UseShellExecute = true });
            ShowLaunchStatus("");
            if (process is not null && IsVisible && LauncherPreferences.Current.HideLauncherWhilePlaying)
            {
                Hide();
                hidden = true;
                await process.WaitForExitAsync();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            ShowLaunchStatus($"Could not launch {title}. {ex.Message}");
        }
        finally
        {
            if (hidden && !closing && !IsVisible)
            {
                Show();
                Activate();
            }
        }
    }

    private void AddExternal(object sender, RoutedEventArgs e)
    {
        var dialog = new ExternalGameDialog(this);
        if (dialog.ShowDialog() != true || dialog.Game is not { } shortcut)
            return;
        GameEntry? existing = entries.FirstOrDefault(entry =>
            string.Equals(entry.External?.Path, shortcut.Path, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            GameList.SelectedItem = existing;
            ShowLaunchStatus("This game is already in your library.");
            return;
        }
        if (!SaveExternal(externalGames.Append(shortcut)))
            return;
        externalGames.Add(shortcut);
        GameEntry entry = GameLibrary.ForExternal(shortcut);
        entries.Add(entry);
        GameList.SelectedItem = entry;
        GameList.ScrollIntoView(entry);
    }

    private void RemoveExternal(object sender, RoutedEventArgs e)
    {
        if (GameList.SelectedItem is not GameEntry { External: { } shortcut } selected ||
            !SaveExternal(externalGames.Where(game => game != shortcut)))
            return;
        GameList.SelectedIndex = 0;
        externalGames.Remove(shortcut);
        entries.Remove(selected);
    }

    private bool SaveExternal(IEnumerable<ExternalGame> games)
    {
        try
        {
            ExternalGames.Save(games);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowLaunchStatus("Could not save the game library.");
            return false;
        }
    }

    private void ShowLaunchStatus(string status)
    {
        LaunchStatus.Text = status;
        LaunchStatus.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        LauncherPreferences.Current.HideLauncherWhilePlaying = HideLauncherOption.IsChecked == true;
        SettingsMessage.Text = LauncherPreferences.Current.Save() ? "Settings saved." : "Could not save settings.";
    }

    private void RefreshShortcut() =>
        ShortcutButton.Content = StartMenuShortcut.IsInstalled ? "Refresh shortcut" : "Add shortcut";

    private void InstallShortcut(object sender, RoutedEventArgs e)
    {
        try
        {
            StartMenuShortcut.Install(Environment.ProcessPath ?? throw new InvalidOperationException("The app path is unavailable."));
            RefreshShortcut();
            SettingsMessage.Text = "Daybreak is available in your Start menu.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or COMException)
        {
            SettingsMessage.Text = $"Could not create the Start menu shortcut. {ex.Message}";
        }
    }
}
