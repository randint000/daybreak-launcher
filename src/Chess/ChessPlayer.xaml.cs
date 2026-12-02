using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Daybreak.Chess;

public partial class ChessPlayer : UserControl
{
    private static readonly Brush ActiveClock = Brush("#D2E7B9");
    private static readonly Brush IdleClock = Brush("#101410");
    private static readonly Brush ActiveText = Brush("#202A1E");
    private static readonly Brush IdleText = Brush("#CDD2C8");
    private static readonly Brush Critical = Brush("#FFC3B8");
    private static readonly Brush ActiveEdge = Brush("#667E57");
    private static readonly Brush IdleEdge = Brush("#343832");

    private readonly Button[] pocketButtons = new Button[5];
    private readonly Image[] pocketIcons = new Image[5];
    private readonly TextBlock[] pocketCounts = new TextBlock[5];
    private Side side;

    public ChessPlayer()
    {
        InitializeComponent();
        for (int i = 0; i < Position.PocketKinds.Count; i++)
        {
            Kind kind = Position.PocketKinds[i];
            var icon = new Image { Width = 24, Height = 24 };
            var count = new TextBlock { Foreground = IdleText, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            var stack = new StackPanel { Orientation = Orientation.Horizontal };
            stack.Children.Add(icon);
            stack.Children.Add(count);
            var button = new Button
            {
                Content = stack,
                Style = (Style)FindResource("Action"),
                Width = 51,
                Height = 31,
                MinHeight = 31,
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 4, 0)
            };
            button.Click += (_, _) => PocketClicked?.Invoke(side, kind);
            pocketButtons[i] = button;
            pocketIcons[i] = icon;
            pocketCounts[i] = count;
            PocketPanel.Children.Add(button);
        }
    }

    internal event Action<Side, Kind>? PocketClicked;

    internal void ShowPlayer(Side player, Match match, Kind selectedDrop, bool allowInput)
    {
        side = player;
        PlayerName.Text = side.ToString();
        PlayerIcon.Source = PieceArt.For(Kind.King, side);
        bool active = match.CanPlay && side == match.Position.Turn;
        ActiveMark.Visibility = active ? Visibility.Visible : Visibility.Hidden;
        PlayerFrame.BorderBrush = active ? ActiveEdge : IdleEdge;
        bool crazyhouse = match.Position.Variant == Variant.Crazyhouse;
        PocketPanel.Visibility = crazyhouse ? Visibility.Visible : Visibility.Collapsed;
        if (crazyhouse)
        {
            for (int i = 0; i < pocketButtons.Length; i++)
            {
                Kind kind = Position.PocketKinds[i];
                Button button = pocketButtons[i];
                int count = match.Position.PocketCount(side, kind);
                pocketIcons[i].Source = PieceArt.For(kind, side);
                pocketCounts[i].Text = count.ToString();
                button.IsEnabled = allowInput && active && count != 0 && match.Legal.Any(move => move.Drop == kind);
                button.BorderBrush = active && selectedDrop == kind ? ActiveClock : IdleEdge;
                AutomationProperties.SetName(button, $"{side} {kind} reserve, {count} available");
                button.ToolTip = count == 1 ? $"Drop {side.ToString().ToLowerInvariant()} {kind.ToString().ToLowerInvariant()}" :
                    $"{count} {kind.ToString().ToLowerInvariant()}s in reserve";
            }
        }
        ShowClock(match);
    }

    internal void ShowClock(Match match)
    {
        ClockFrame.Visibility = match.Control.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (!match.Control.HasValue)
            return;
        bool active = match.CanPlay && side == match.Position.Turn;
        TimeSpan remaining = match.Remaining(side);
        int seconds = (int)Math.Ceiling(remaining.TotalSeconds);
        int tenths = (int)Math.Ceiling(remaining.TotalSeconds * 10);
        ClockText.Text = remaining.TotalSeconds is > 0 and < 9.9
            ? $"0:{tenths / 10:00}.{tenths % 10}"
            : $"{seconds / 60:00}:{seconds % 60:00}";
        ClockText.Foreground = active ? ActiveText : IdleText;
        ClockFrame.Background = active ? remaining.TotalSeconds <= 10 ? Critical : ActiveClock : IdleClock;
        AutomationProperties.SetName(ClockText, $"{side} clock");
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
