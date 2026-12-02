using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

namespace Daybreak;

public partial class MainWindow : Window
{
    private readonly Dictionary<GameEntry, Window> openGames = new();
    private bool closing;

    public MainWindow()
    {
        InitializeComponent();
        VersionLabel.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        GameList.ItemsSource = GameLibrary.Entries;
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

    private void SelectGame(object sender, RoutedEventArgs e) => Featured.DataContext = GameList.SelectedItem;

    private void PlaySelected(object sender, RoutedEventArgs e)
    {
        if (e is MouseButtonEventArgs mouse &&
            System.Windows.Controls.ItemsControl.ContainerFromElement(GameList, (DependencyObject)mouse.OriginalSource) is null)
            return;
        if (GameList.SelectedItem is not GameEntry game)
            return;

        if (openGames.TryGetValue(game, out Window? existing))
        {
            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        Window window = game.OpenWindow();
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
