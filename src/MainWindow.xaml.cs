using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Daybreak;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<GameEntry> entries = new(GameLibrary.Entries);
    private readonly List<ExternalGame> externalGames = ExternalGames.Load();
    private ICollectionView? libraryView;
    private GameCategory? category;
    private string search = "";
    private bool closing;

    public MainWindow()
    {
        InitializeComponent();
        VersionLabel.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        foreach (ExternalGame game in externalGames)
            entries.Add(GameLibrary.ForExternal(game));
        libraryView = CollectionViewSource.GetDefaultView(entries);
        libraryView.SortDescriptions.Add(new SortDescription(nameof(GameEntry.LibraryOrder), ListSortDirection.Ascending));
        libraryView.SortDescriptions.Add(new SortDescription(nameof(GameEntry.Title), ListSortDirection.Ascending));
        libraryView.Filter = Matches;
        GameList.ItemsSource = libraryView;
        GameList.SelectedItem = entries.First(game => game.Title == "Chess");
        GameList.ScrollIntoView(GameList.SelectedItem);
        UpdateGameCount();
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
        var game = GameList.SelectedItem as GameEntry;
        Featured.DataContext = game;
        SelectedDetails.Visibility = game is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyDetails.Visibility = game is null ? Visibility.Visible : Visibility.Collapsed;
        if (game is not null)
        {
            PublisherLabel.Text = game.Similar ? $"{game.Publisher}  ·  Similar game" : game.Publisher;
            PlayButton.Content = game.External is not null || game.PrepareExecutable is not null ? "Play" : "Play online";
            SourceButton.Visibility = game.DesktopPage is not null || game.PrepareExecutable is not null
                ? Visibility.Visible : Visibility.Collapsed;
            SourceButton.Content = game.DesktopPage is not null ? "Desktop download" : "Official release";
            LocalPlayButton.Visibility = game.LocalPlayPage is not null ? Visibility.Visible : Visibility.Collapsed;
            RemoveExternalButton.Visibility = game.External is not null ? Visibility.Visible : Visibility.Collapsed;
        }
        ShowLaunchStatus("");
    }

    private void FiltersChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton filter)
            category = Enum.TryParse(filter.Tag as string, out GameCategory selected) ? selected : null;
        if (libraryView is null)
            return;

        search = SearchBox.Text.Trim();
        GameEntry? previous = GameList.SelectedItem as GameEntry;
        libraryView.Refresh();
        if (previous is not null && GameList.Items.Contains(previous))
            GameList.SelectedItem = previous;
        else
            GameList.SelectedIndex = 0;

        if (GameList.SelectedItem is { } current)
            GameList.ScrollIntoView(current);
        UpdateGameCount();
    }

    private bool Matches(object item) => item is GameEntry game &&
        (category is null || category == game.Category) &&
        (game.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
         game.Publisher.Contains(search, StringComparison.OrdinalIgnoreCase) ||
         game.Description.Contains(search, StringComparison.OrdinalIgnoreCase));

    private void UpdateGameCount()
    {
        int count = GameList.Items.Count;
        GameCount.Text = count == 1 ? "1 game" : $"{count} games";
    }

    private void GameListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        PlaySelected(sender, e);
        e.Handled = true;
    }

    private void PlaySelected(object sender, RoutedEventArgs e)
    {
        if (e is MouseButtonEventArgs mouse &&
            ItemsControl.ContainerFromElement(GameList, (DependencyObject)mouse.OriginalSource) is null)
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

        if (game.Website is { } website)
            OpenWebsite(website);
    }

    private void OpenGameSource(object sender, RoutedEventArgs e)
    {
        if (GameList.SelectedItem is GameEntry game && (game.DesktopPage ?? game.Website) is { } website)
            OpenWebsite(website);
    }

    private void OpenLocalPlay(object sender, RoutedEventArgs e)
    {
        if (GameList.SelectedItem is GameEntry { LocalPlayPage: { } website })
            OpenWebsite(website);
    }

    private void OpenWebsite(string website)
    {
        if (!Uri.TryCreate(website, UriKind.Absolute, out Uri? address) || address.Scheme != Uri.UriSchemeHttps)
        {
            ShowLaunchStatus("This game has an invalid web address.");
            return;
        }
        try
        {
            using Process? browser = Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
            ShowLaunchStatus("");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            ShowLaunchStatus($"Could not open the browser. {ex.Message}");
        }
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
            SelectShortcut(existing);
            ShowLaunchStatus("This game is already in your library.");
            return;
        }
        if (!SaveExternal(externalGames.Append(shortcut)))
            return;
        externalGames.Add(shortcut);
        GameEntry entry = GameLibrary.ForExternal(shortcut);
        entries.Add(entry);
        SelectShortcut(entry);
    }

    private void SelectShortcut(GameEntry entry)
    {
        SearchBox.Clear();
        AllFilter.IsChecked = true;
        GameList.SelectedItem = entry;
        GameList.ScrollIntoView(entry);
        UpdateGameCount();
    }

    private void RemoveExternal(object sender, RoutedEventArgs e)
    {
        if (GameList.SelectedItem is not GameEntry { External: { } shortcut } selected ||
            !SaveExternal(externalGames.Where(game => game != shortcut)))
            return;
        externalGames.Remove(shortcut);
        entries.Remove(selected);
        GameList.SelectedIndex = 0;
        UpdateGameCount();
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
