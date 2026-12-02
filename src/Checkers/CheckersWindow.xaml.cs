using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Daybreak.Lan;

namespace Daybreak.Checkers;

public partial class CheckersWindow : Window
{
    private const int Port = 46829;
    private static readonly Brush Light = Paint("#E2BC94");
    private static readonly Brush Dark = Paint("#875654");
    private static readonly Brush Selected = Paint("#A66649");
    private static readonly Brush Last = Paint("#A87360");
    private static readonly Brush Mark = Paint("#E9C691");
    private readonly Tile[] tiles = new Tile[64];
    private CheckersMatch match = new();
    private LanSession? lan;
    private string? disconnected;
    private bool waiting;
    private bool flipped;
    private int? selection;
    private CheckersDifficulty? computer;
    private CancellationTokenSource? thinking;

    public CheckersWindow()
    {
        InitializeComponent();
        Emblem.Source = CheckerArt.For(Checker.RedKing);
        RedToken.Source = CheckerArt.For(Checker.RedMan);
        IvoryToken.Source = CheckerArt.For(Checker.IvoryMan);
        var style = (Style)FindResource("BoardCell");
        for (int i = 0; i < 64; i++)
        {
            int visual = i;
            var icon = new Image { IsHitTestVisible = false, Margin = new Thickness(3) };
            var marker = new Ellipse
            {
                Width = 16, Height = 16, Fill = Mark, IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };
            var face = new Grid { IsHitTestVisible = false };
            face.Children.Add(icon);
            face.Children.Add(marker);
            var button = new Button { Style = style, Content = face };
            button.Click += (_, _) => Choose(SquareAt(visual));
            Board.Children.Add(button);
            tiles[i] = new Tile(button, icon, marker);
        }
        Render();
    }

    protected override void OnClosed(EventArgs e)
    {
        thinking?.Cancel();
        lan?.Dispose();
        base.OnClosed(e);
    }

    private int SquareAt(int visual) => flipped ? visual / 8 * 8 + 7 - visual % 8 : (7 - visual / 8) * 8 + visual % 8;
    private Team MySide => lan?.IsHost == true ? Team.Red : Team.Ivory;
    private bool CanChoose => match.Result is null && !waiting && (computer is null || match.Turn == Team.Red) &&
        (lan is null || lan.Active && match.Turn == MySide);

    private void Choose(int square)
    {
        if (!CanChoose)
            return;
        if (selection is int from && match.Legal.Contains(new CheckersMove(from, square)))
        {
            var move = new CheckersMove(from, square);
            if (lan is { IsHost: false })
            {
                waiting = true;
                _ = lan.SendAsync("move", new NetworkMove(match.Step + 1, move));
            }
            else
            {
                Apply(move);
                if (lan is not null)
                    _ = lan.SendAsync("applied", new NetworkMove(match.Step, move));
            }
        }
        else if (match.ContinueFrom is null)
        {
            selection = selection != square && match.Legal.Any(move => move.From == square) ? square : null;
        }
        Render();
        QueueComputer();
    }

    private void Apply(CheckersMove move)
    {
        if (!match.Play(move))
            throw new InvalidDataException("Illegal checkers move.");
        selection = match.ContinueFrom;
        waiting = false;
    }

    private void Receive(LanMessage message)
    {
        bool host = lan?.IsHost == true;
        if (message.Kind != (host ? "move" : "applied"))
            throw new InvalidDataException("Unexpected checkers message.");
        NetworkMove played = message.Read<NetworkMove>();
        Team remoteSide = host ? Team.Ivory : waiting ? Team.Ivory : Team.Red;
        if (match.Turn != remoteSide || played.Step != match.Step + 1)
            throw new InvalidDataException("Unexpected checkers turn.");
        Apply(played.Move);
        if (host)
            _ = lan!.SendAsync("applied", played);
        Render();
    }

    private void HostLan(object sender, RoutedEventArgs e) => OpenLobby(host: true);
    private void JoinLan(object sender, RoutedEventArgs e) => OpenLobby(host: false);

    private void OpenLobby(bool host)
    {
        var lobby = new LanLobby(this, "checkers", Port, host ? "{}" : null);
        if (lobby.ShowDialog() != true || lobby.Peer is not { } peer)
            return;

        Reset();
        flipped = !host;
        lan = new LanSession(peer, host, Receive, reason =>
        {
            disconnected = reason;
            waiting = false;
            selection = null;
            Render();
        });
        Render();
        _ = lan.ReceiveLoopAsync();
    }

    private void NewLocal(object sender, RoutedEventArgs e)
    {
        Reset();
        Render();
    }

    private void NewComputer(object sender, RoutedEventArgs e)
    {
        RadioButton option = DifficultyButtons.Children.OfType<RadioButton>().FirstOrDefault(item => item.IsChecked == true)
            ?? DefaultDifficulty;
        Reset();
        computer = Enum.Parse<CheckersDifficulty>((string)option.Tag);
        Render();
    }

    private void QueueComputer()
    {
        if (computer is not { } difficulty || thinking is not null || match.Turn != Team.Ivory || match.Result is not null)
            return;
        thinking = new CancellationTokenSource();
        _ = ComputerMoveAsync(match, difficulty, thinking);
    }

    private async Task ComputerMoveAsync(CheckersMatch game, CheckersDifficulty difficulty, CancellationTokenSource work)
    {
        using (work)
        {
            try
            {
                await Task.Delay(260, work.Token);
                CheckersMatch snapshot = game.Fork();
                CheckersMove move = await Task.Run(() => CheckersComputer.Choose(snapshot, difficulty, work.Token), work.Token);
                if (!work.IsCancellationRequested && ReferenceEquals(game, match))
                {
                    thinking = null;
                    Apply(move);
                    Render();
                    QueueComputer();
                }
            }
            catch (OperationCanceledException) when (work.IsCancellationRequested) { }
        }
    }

    private void Reset()
    {
        thinking?.Cancel();
        thinking = null;
        computer = null;
        lan?.Dispose();
        lan = null;
        disconnected = null;
        flipped = waiting = false;
        match = new CheckersMatch();
        selection = null;
    }

    private void Render()
    {
        for (int i = 0; i < 64; i++)
        {
            Tile tile = tiles[i];
            int square = SquareAt(i);
            Checker checker = match[square];
            bool playable = CheckersMatch.IsPlayable(square);
            tile.Button.Background = !playable ? Light : square == selection ? Selected :
                match.LastMove is { } move && (square == move.From || square == move.To) ? Last : Dark;
            tile.Button.IsHitTestVisible = tile.Button.Focusable = playable;
            tile.Icon.Source = checker == Checker.Empty ? null : CheckerArt.For(checker);
            tile.Marker.Visibility = CanChoose && selection is int from &&
                match.Legal.Contains(new CheckersMove(from, square)) ? Visibility.Visible : Visibility.Collapsed;
            string name = $"{(char)('a' + square % 8)}{square / 8 + 1}";
            AutomationProperties.SetName(tile.Button, checker == Checker.Empty ? $"{name}, empty" :
                $"{name}, {CheckersMatch.ColorOf(checker)} {(CheckersMatch.IsKing(checker) ? "king" : "man")}");
        }

        MatchType.Text = lan is not null ? $"LAN · You play {MySide}" :
            computer is { } level ? $"Computer · {level} · You play Red" : "Local two-player";
        RedCount.Text = $"{match.Count(Team.Red)} pieces";
        IvoryCount.Text = $"{match.Count(Team.Ivory)} pieces";
        HostButton.IsEnabled = JoinButton.IsEnabled = ComputerButton.IsEnabled = DifficultyButtons.IsEnabled = lan is null;
        NewGame.Content = lan is null ? "New local game" : "Leave LAN game";
        if (match.Result is { } result)
        {
            TurnLabel.Text = result.Winner is { } winner ? $"{winner} wins" : "Draw";
            Hint.Text = result.Reason;
        }
        else if (disconnected is not null)
        {
            TurnLabel.Text = "Connection lost";
            Hint.Text = disconnected;
        }
        else
        {
            TurnLabel.Text = computer is not null && match.Turn == Team.Ivory ? "Computer is thinking…" : $"{match.Turn} to move";
            Hint.Text = waiting ? "Waiting for the host." : match.ContinueFrom is not null ? "Jump again with the same piece." :
                match.Legal.Any(move => move.IsJump) ? "A capture is required." : "Move diagonally on the dark squares.";
        }
    }

    private void NavigateBoard(object sender, KeyEventArgs e)
    {
        int index = Array.FindIndex(tiles, tile => tile.Button.IsKeyboardFocused);
        if (index < 0)
            return;
        int target = e.Key switch
        {
            Key.Left when index % 8 >= 2 => index - 2,
            Key.Right when index % 8 <= 5 => index + 2,
            Key.Up when index >= 8 => index - 8 + (index % 8 == 7 ? -1 : 1),
            Key.Down when index < 56 => index + 8 + (index % 8 == 7 ? -1 : 1),
            _ => -1
        };
        if (target >= 0)
        {
            tiles[target].Button.Focus();
            e.Handled = true;
        }
    }

    private static Brush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private sealed record Tile(Button Button, Image Icon, Ellipse Marker);
    private sealed record NetworkMove(int Step, CheckersMove Move);
}
