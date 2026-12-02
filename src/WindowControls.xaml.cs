using System.Windows;
using System.Windows.Controls;

namespace Daybreak;

public partial class WindowControls : UserControl
{
    public WindowControls() => InitializeComponent();

    private void Minimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(Window.GetWindow(this));

    private void ToggleMaximize(object sender, RoutedEventArgs e)
    {
        Window window = Window.GetWindow(this);
        if (window.WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(window);
        else
            SystemCommands.MaximizeWindow(window);
    }

    private void Close(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(Window.GetWindow(this));
}
