using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Daybreak.Chess;

public partial class ChessWindow : Window
{
    private static readonly Brush LightSquare = ColorBrush("#EEECD4");
    private static readonly Brush DarkSquare = ColorBrush("#769363");
    private static readonly Brush LightLast = ColorBrush("#E5DE8E");
    private static readonly Brush DarkLast = ColorBrush("#B3BC6C");
    private static readonly Brush Selected = ColorBrush("#D5CA71");
    private static readonly Brush InCheck = ColorBrush("#DA8572");
    private static readonly Brush MoveMark = ColorBrush("#5F213C2E");
    private static readonly Brush AlternateRow = ColorBrush("#202620");

    private readonly Cell[] cells = new Cell[64];
    private readonly ObservableCollection<MoveRow> history = [];
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly LauncherPreferences preferences = LauncherPreferences.Current;
    private Match match = new(Variant.Standard);
    private int? selectedSquare;
    private Kind selectedDrop;
    private bool flipped;
    private Point? dragOrigin;
    private int dragSquare;
    private IInputElement? previousFocus;
    private Action? confirmAction;

    public ChessWindow()
    {
        InitializeComponent();
        ChessEmblem.Source = PieceArt.For(Kind.Knight, Side.White);
        BuildBoard();
        TopPlayer.PocketClicked += SelectDrop;
        BottomPlayer.PocketClicked += SelectDrop;
        MoveList.ItemsSource = history;
        clock.Tick += ClockTick;
        Refresh();
    }

    protected override void OnClosed(EventArgs e)
    {
        clock.Stop();
        base.OnClosed(e);
    }

    private void BuildBoard()
    {
        var style = (Style)FindResource("BoardCell");
        for (int visual = 0; visual < 64; visual++)
        {
            int index = visual;
            var piece = new Image { Margin = new Thickness(3), IsHitTestVisible = false };
            var marker = new Ellipse
            {
                Width = 19, Height = 19, Fill = MoveMark,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            var rank = new TextBlock
            {
                Margin = new Thickness(4, 2, 0, 0), VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left, FontSize = 13, FontWeight = FontWeights.Bold
            };
            var file = new TextBlock
            {
                Margin = new Thickness(0, 0, 5, 2), VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Right, FontSize = 13, FontWeight = FontWeights.Bold
            };
            var face = new Grid { IsHitTestVisible = false };
            face.Children.Add(piece);
            face.Children.Add(marker);
            face.Children.Add(rank);
            face.Children.Add(file);
            var button = new Button { Style = style, Content = face };
            button.Click += (_, _) => SelectSquare(SquareAt(index));
            cells[index] = new Cell(button, piece, marker, rank, file);
            Board.Children.Add(button);
        }
    }

    private int SquareAt(int visual)
    {
        int row = visual / 8;
        int column = visual % 8;
        return flipped ? row * 8 + 7 - column : (7 - row) * 8 + column;
    }

    private int? BoardSquareAt(Point point)
    {
        if (point.X < 0 || point.Y < 0 || point.X >= Board.ActualWidth || point.Y >= Board.ActualHeight)
            return null;
        int column = (int)(point.X * 8 / Board.ActualWidth);
        int row = (int)(point.Y * 8 / Board.ActualHeight);
        return SquareAt(row * 8 + column);
    }

    private void BeginBoardDrag(object sender, MouseButtonEventArgs e)
    {
        Point point = e.GetPosition(Board);
        if (match.CanPlay && BoardSquareAt(point) is int square &&
            match.Position[square] is { IsEmpty: false } piece && piece.Side == match.Position.Turn)
        {
            dragOrigin = point;
            dragSquare = square;
        }
        else
        {
            dragOrigin = null;
        }
    }

    private void EndBoardDrag(object sender, MouseButtonEventArgs e)
    {
        Point point = e.GetPosition(Board);
        Point? origin = dragOrigin;
        dragOrigin = null;
        if (origin is null || (point - origin.Value).Length < 8 ||
            BoardSquareAt(point) is not int target || target == dragSquare || !match.CanPlay)
            return;

        e.Handled = true;
        if (Mouse.Captured is Button)
            Mouse.Capture(null);
        selectedSquare = dragSquare;
        selectedDrop = Kind.None;
        Move[] options = OptionsAt(target);
        if (options.Length == 0)
            RenderBoard();
        else
            ChooseMove(options);
    }

    private void SelectSquare(int square)
    {
        if (!match.CanPlay)
            return;
        Move[] options = OptionsAt(square);
        if (options.Length > 0)
        {
            ChooseMove(options);
            return;
        }

        Piece piece = match.Position[square];
        selectedSquare = !piece.IsEmpty && piece.Side == match.Position.Turn && selectedSquare != square
            ? square
            : null;
        selectedDrop = Kind.None;
        RenderSelection();
    }

    private void SelectDrop(Side player, Kind kind)
    {
        if (!match.CanPlay || match.Position.Turn != player || !match.Legal.Any(move => move.Drop == kind))
            return;
        selectedSquare = null;
        selectedDrop = selectedDrop == kind ? Kind.None : kind;
        RenderSelection();
    }

    private IEnumerable<Move> SelectedMoves()
    {
        if (!match.CanPlay)
            return [];
        if (selectedSquare is int from)
            return match.Legal.Where(m => m.From == from);
        if (selectedDrop != Kind.None)
            return match.Legal.Where(m => m.Drop == selectedDrop);
        return [];
    }

    private int Target(Move move) => move.IsCastle && match.Position.Variant == Variant.Chess960
        ? move.CastleRook
        : move.To;

    private Move[] OptionsAt(int square) => SelectedMoves().Where(move => Target(move) == square).ToArray();

    private void ChooseMove(Move[] options)
    {
        if (options.Length == 1)
        {
            Commit(options[0]);
            return;
        }

        PromotionChoices.Children.Clear();
        foreach (Move move in options)
        {
            var button = new Button
            {
                Style = (Style)FindResource("Action"),
                Content = new Image { Source = PieceArt.For(move.Promotion, match.Position.Turn), Width = 49, Height = 49 },
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = $"Promote to {move.Promotion}"
            };
            AutomationProperties.SetName(button, $"Promote to {move.Promotion}");
            button.Click += (_, _) =>
            {
                CloseDialog();
                Commit(move);
            };
            PromotionChoices.Children.Add(button);
        }
        ShowDialogPanel(PromotionPanel, (Control)PromotionChoices.Children[0]);
    }

    private void Commit(Move move)
    {
        if (match.Play(move))
        {
            AppendHistory();
            if (preferences.AutoFlipBoard)
                flipped = match.Position.Turn == Side.Black;
        }
        ClearSelection();
        Refresh();
    }

    private void AppendHistory()
    {
        int count = match.Notation.Count;
        int number = (count + 1) / 2;
        if (count % 2 == 1)
            history.Add(new MoveRow(number, match.Notation[^1], "", number % 2 == 0 ? AlternateRow : Brushes.Transparent));
        else
            history[^1] = history[^1] with { Black = match.Notation[^1] };
        MoveScroll.ScrollToEnd();
    }

    private void RenderSelection()
    {
        RenderBoard();
        Side bottom = flipped ? Side.Black : Side.White;
        TopPlayer.ShowPlayer(Position.Opposite(bottom), match, selectedDrop);
        BottomPlayer.ShowPlayer(bottom, match, selectedDrop);
    }

    private void RenderBoard()
    {
        var targets = preferences.ShowLegalMoves ? SelectedMoves().Select(Target).ToHashSet() : [];
        bool check = match.Position.IsInCheck(match.Position.Turn);
        int king = check ? match.Position.KingSquare(match.Position.Turn) : -1;
        for (int visual = 0; visual < cells.Length; visual++)
        {
            Cell cell = cells[visual];
            int square = SquareAt(visual);
            Piece piece = match.Position[square];
            bool light = (square / 8 + square % 8) % 2 == 1;
            bool last = preferences.HighlightLastMove && match.LastMove is { } move &&
                (move.From == square || move.To == square);

            cell.Button.Background = square == king ? InCheck : selectedSquare == square ? Selected :
                last ? light ? LightLast : DarkLast : light ? LightSquare : DarkSquare;
            cell.Piece.Source = piece.IsEmpty ? null : PieceArt.For(piece.Kind, piece.Side);
            cell.Marker.Visibility = targets.Contains(square) ? Visibility.Visible : Visibility.Collapsed;
            cell.Marker.Width = cell.Marker.Height = piece.IsEmpty ? 19 : 70;
            cell.Marker.Fill = piece.IsEmpty ? MoveMark : Brushes.Transparent;
            cell.Marker.Stroke = piece.IsEmpty ? null : MoveMark;
            cell.Marker.StrokeThickness = 6;
            cell.Rank.Text = preferences.ShowCoordinates && visual % 8 == 0 ? (square / 8 + 1).ToString() : "";
            cell.File.Text = preferences.ShowCoordinates && visual / 8 == 7 ? ((char)('a' + square % 8)).ToString() : "";
            cell.Rank.Foreground = cell.File.Foreground = light ? DarkSquare : LightSquare;
            string name = Position.SquareName(square);
            AutomationProperties.SetName(cell.Button, piece.IsEmpty ? $"{name}, empty" : $"{name}, {piece.Side} {piece.Kind}");
        }
    }

    private void Refresh()
    {
        RenderSelection();
        ModeLabel.Text = VariantName(match.Position.Variant);
        string timeText = match.Control is { } control ? $"{control.Minutes} min + {control.IncrementSeconds} sec" : "Untimed";
        TimeControlLabel.Text = match.Position.StartNumber is int number
            ? $"{timeText}  ·  Position {number}"
            : $"{timeText}  ·  Local two-player";
        if (match.Result is { } result)
        {
            StatusLabel.Text = result.Title;
            StatusDetail.Text = result.Reason;
        }
        else
        {
            StatusLabel.Text = match.Paused ? "Clock paused" : $"{match.Position.Turn} to move";
            StatusDetail.Text = match.Position.IsInCheck(match.Position.Turn) ? $"{match.Position.Turn} is in check." :
                match.Position.Variant switch
                {
                    Variant.Chess960 => "To castle, select the king and then its rook.",
                    Variant.Crazyhouse => "Select a reserve piece to drop it onto the board.",
                    _ => ""
                };
        }
        StatusDetail.Visibility = string.IsNullOrEmpty(StatusDetail.Text) ? Visibility.Collapsed : Visibility.Visible;
        EmptyMoves.Visibility = history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PauseButton.IsEnabled = match.Control is not null && match.Result is null;
        PauseButton.Content = match.Paused ? "Resume clock" : "Pause clock";
        DrawButton.IsEnabled = ResignButton.IsEnabled = match.Result is null;

        if (match.Control is not null && match.CanPlay)
            clock.Start();
        else
            clock.Stop();
    }

    private void ClockTick(object? sender, EventArgs e)
    {
        match.UpdateClock();
        if (match.Result is not null)
        {
            if (PromotionPanel.IsVisible)
                CloseDialog();
            ClearSelection();
            Refresh();
        }
        else
        {
            TopPlayer.ShowClock(match);
            BottomPlayer.ShowClock(match);
        }
    }

    private void OpenSetup(object sender, RoutedEventArgs e)
    {
        StandardMode.IsChecked = match.Position.Variant == Variant.Standard;
        RandomMode.IsChecked = match.Position.Variant == Variant.Chess960;
        CrazyMode.IsChecked = match.Position.Variant == Variant.Crazyhouse;
        TimedGame.IsChecked = match.Control is not null;
        if (match.Control is { } control)
        {
            MinutesField.Text = control.Minutes.ToString();
            IncrementField.Text = control.IncrementSeconds.ToString();
        }
        UpdateSetup(sender, e);
        ShowDialogPanel(SetupPanel, CrazyMode.IsChecked == true ? CrazyMode : RandomMode.IsChecked == true ? RandomMode : StandardMode);
    }

    private Variant SelectedVariant => CrazyMode.IsChecked == true ? Variant.Crazyhouse :
        RandomMode.IsChecked == true ? Variant.Chess960 : Variant.Standard;

    private void UpdateSetup(object sender, RoutedEventArgs e)
    {
        TimerFields.Visibility = TimedGame.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SetupError.Text = "";
        ModeDescription.Text = SelectedVariant switch
        {
            Variant.Chess960 => "Start from a random back rank with bishops on opposite colors and the king between its rooks.",
            Variant.Crazyhouse => "Captured pieces change sides. Drop one from your reserve instead of making a move.",
            _ => "Play from the classic starting position with standard chess rules."
        };
    }

    private void TimePreset(object sender, RoutedEventArgs e)
    {
        string[] preset = ((string)((Button)sender).Tag).Split(',');
        MinutesField.Text = preset[0];
        IncrementField.Text = preset[1];
    }

    private void ClearSetupError(object sender, TextChangedEventArgs e)
    {
        if (SetupError is not null)
            SetupError.Text = "";
    }

    private void StartGame(object sender, RoutedEventArgs e)
    {
        TimeControl? control = null;
        if (TimedGame.IsChecked == true)
        {
            if (!int.TryParse(MinutesField.Text, out int minutes) || minutes is < 1 or > 180 ||
                !int.TryParse(IncrementField.Text, out int increment) || increment is < 0 or > 120)
            {
                SetupError.Text = "Enter 1–180 minutes and a 0–120 second increment.";
                return;
            }
            control = new TimeControl(minutes, increment);
        }

        match = new Match(SelectedVariant, control);
        history.Clear();
        flipped = false;
        ClearSelection();
        CloseDialog();
        Refresh();
    }

    private void OpenBoardSettings(object sender, RoutedEventArgs e)
    {
        if (DialogShade.IsVisible)
            return;
        CoordinatesOption.IsChecked = preferences.ShowCoordinates;
        LegalMovesOption.IsChecked = preferences.ShowLegalMoves;
        LastMoveOption.IsChecked = preferences.HighlightLastMove;
        AutoFlipOption.IsChecked = preferences.AutoFlipBoard;
        ShowDialogPanel(BoardSettingsPanel, CoordinatesOption);
    }

    private void SaveBoardSettings(object sender, RoutedEventArgs e)
    {
        preferences.ShowCoordinates = CoordinatesOption.IsChecked == true;
        preferences.ShowLegalMoves = LegalMovesOption.IsChecked == true;
        preferences.HighlightLastMove = LastMoveOption.IsChecked == true;
        preferences.AutoFlipBoard = AutoFlipOption.IsChecked == true;
        if (preferences.AutoFlipBoard)
            flipped = match.Position.Turn == Side.Black;
        bool saved = preferences.Save();
        CloseDialog();
        Refresh();
        if (!saved)
        {
            StatusDetail.Text = "Board settings could not be saved for next time.";
            StatusDetail.Visibility = Visibility.Visible;
        }
    }

    private void FlipBoard(object sender, RoutedEventArgs e)
    {
        flipped = !flipped;
        RenderSelection();
    }

    private void ToggleClock(object sender, RoutedEventArgs e)
    {
        match.TogglePause();
        ClearSelection();
        Refresh();
    }

    private void RequestDraw(object sender, RoutedEventArgs e) => RequestConfirmation(
        "End the game in a draw?", "Both players should agree before ending the match.", "Confirm draw", match.AgreeDraw);

    private void RequestResign(object sender, RoutedEventArgs e) => RequestConfirmation(
        $"{match.Position.Turn} resigns?", $"{Position.Opposite(match.Position.Turn)} will win this match.", "Resign", match.Resign);

    private void RequestConfirmation(string title, string description, string label, Action action)
    {
        confirmAction = action;
        ConfirmTitle.Text = title;
        ConfirmDescription.Text = description;
        ConfirmActionButton.Content = label;
        ShowDialogPanel(ConfirmPanel, ConfirmActionButton);
    }

    private void ConfirmAction(object sender, RoutedEventArgs e)
    {
        Action? action = confirmAction;
        CloseDialog();
        action?.Invoke();
        ClearSelection();
        Refresh();
    }

    private void ShowDialogPanel(FrameworkElement panel, Control focus)
    {
        previousFocus = Keyboard.FocusedElement;
        Workspace.IsEnabled = false;
        DialogShade.Visibility = panel.Visibility = Visibility.Visible;
        focus.Focus();
    }

    private void CloseDialog()
    {
        DialogShade.Visibility = SetupPanel.Visibility = BoardSettingsPanel.Visibility =
            PromotionPanel.Visibility = ConfirmPanel.Visibility = Visibility.Collapsed;
        Workspace.IsEnabled = true;
        confirmAction = null;
        if (previousFocus is not null)
            Keyboard.Focus(previousFocus);
        previousFocus = null;
    }

    private void CancelDialog(object sender, RoutedEventArgs e) => CloseDialog();

    private void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (DialogShade.IsVisible)
                CloseDialog();
            else
            {
                ClearSelection();
                RenderSelection();
            }
            e.Handled = true;
            return;
        }
        int index = Array.FindIndex(cells, cell => cell.Button.IsKeyboardFocused);
        if (index < 0)
            return;
        int target = e.Key switch
        {
            Key.Left when index % 8 > 0 => index - 1,
            Key.Right when index % 8 < 7 => index + 1,
            Key.Up when index >= 8 => index - 8,
            Key.Down when index < 56 => index + 8,
            _ => -1
        };
        if (target >= 0)
        {
            cells[target].Button.Focus();
            e.Handled = true;
        }
    }

    private void ClearSelection()
    {
        selectedSquare = null;
        selectedDrop = Kind.None;
        dragOrigin = null;
    }

    private static string VariantName(Variant variant) => variant switch
    {
        Variant.Chess960 => "Chess960",
        Variant.Crazyhouse => "Crazyhouse",
        _ => "Standard chess"
    };

    private static SolidColorBrush ColorBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private sealed record Cell(Button Button, Image Piece, Ellipse Marker, TextBlock Rank, TextBlock File);
    private sealed record MoveRow(int Number, string White, string Black, Brush Background);
}
