using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Daybreak;

public partial class ExternalGameDialog : Window
{
    internal ExternalGameDialog(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        Loaded += (_, _) => PathBox.Focus();
    }

    internal ExternalGame? Game { get; private set; }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Choose a game executable",
            Filter = "Windows executables (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == true)
        {
            PathBox.Text = picker.FileName;
            if (string.IsNullOrWhiteSpace(NameBox.Text))
                NameBox.Text = Path.GetFileNameWithoutExtension(picker.FileName);
            Status.Text = "";
        }
    }

    private void Add(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = ExternalGames.FindExecutable(PathBox.Text);
            string title = NameBox.Text.Trim();
            Game = new ExternalGame(title.Length == 0 ? Path.GetFileNameWithoutExtension(path) : title, path);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            Status.Text = ex.Message;
        }
    }
}
