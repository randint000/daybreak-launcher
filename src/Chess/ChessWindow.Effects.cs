using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Daybreak.Chess;

public partial class ChessWindow
{
    private readonly List<Cell> animating = [];
    private DispatcherTimer? confettiTimer;
    private bool shownResult;

    private int VisualAt(int square) => flipped
        ? square / 8 * 8 + 7 - square % 8
        : (7 - square / 8) * 8 + square % 8;

    private void AnimateMove(Move move)
    {
        if (!SystemParameters.ClientAreaAnimation || Board.ActualWidth <= 0)
            return;

        if (move.Drop != Kind.None)
        {
            Cell dropped = cells[VisualAt(move.To)];
            animating.Add(dropped);
            dropped.Piece.BeginAnimation(OpacityProperty, Ease(0.15, 1, 220));
        }
        else
        {
            Slide(move.From, move.To);
            if (move.IsCastle)
                Slide(move.CastleRook, Position.CastleRookDestination(move));
        }
    }

    private void Slide(int from, int to)
    {
        if (from == to)
            return;
        int start = VisualAt(from);
        int end = VisualAt(to);
        Cell cell = cells[end];
        var transform = new TranslateTransform();
        cell.Piece.RenderTransform = transform;
        Panel.SetZIndex(cell.Button, 1);
        animating.Add(cell);

        var x = Ease((start % 8 - end % 8) * Board.ActualWidth / 8, 0, 225);
        var y = Ease((start / 8 - end / 8) * Board.ActualHeight / 8, 0, 225);
        y.Completed += (_, _) =>
        {
            if (ReferenceEquals(cell.Piece.RenderTransform, transform))
                Panel.SetZIndex(cell.Button, 0);
        };
        transform.BeginAnimation(TranslateTransform.XProperty, x);
        transform.BeginAnimation(TranslateTransform.YProperty, y);
    }

    private static DoubleAnimation Ease(double start, double end, int milliseconds) =>
        new(start, end, TimeSpan.FromMilliseconds(milliseconds))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

    private void ClearMoveAnimations()
    {
        foreach (Cell cell in animating)
        {
            cell.Piece.BeginAnimation(OpacityProperty, null);
            cell.Piece.RenderTransform = Transform.Identity;
            Panel.SetZIndex(cell.Button, 0);
        }
        animating.Clear();
    }

    private void ShowResult()
    {
        if (shownResult || match.Result is not { } result || DialogShade.IsVisible)
            return;

        shownResult = true;
        WinnerTitle.Text = result.Title;
        WinnerReason.Text = result.Reason;
        WinnerBadge.Visibility = result.Winner is null ? Visibility.Collapsed : Visibility.Visible;
        PlayAgainButton.Content = lan is null ? "Play again" : "Leave LAN";
        if (result.Winner is Side side)
        {
            WinnerIcon.Source = PieceArt.For(Kind.King, side);
            WinnerBadge.Background = side == Side.White ? ColorBrush("#4B684F") : ColorBrush("#A0A69F");
        }
        ShowDialogPanel(ResultPanel, ViewBoardButton);
        if (result.Winner is Side winner && SystemParameters.ClientAreaAnimation)
            StartConfetti(winner);
    }

    private void PlayAgain(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        EndEffects();
        OpenSetup(sender, e);
    }

    private void StartConfetti(Side winner)
    {
        Confetti.Children.Clear();
        double width = Confetti.ActualWidth;
        double height = Confetti.ActualHeight;
        if (width <= 0 || height <= 0)
            return;

        Brush[] colors = winner == Side.White
            ? [ColorBrush("#FFFDF4"), ColorBrush("#EAE9DB"), ColorBrush("#D9DDD6")]
            : [ColorBrush("#18181B"), ColorBrush("#303033"), ColorBrush("#444448")];
        Brush edge = winner == Side.White ? ColorBrush("#FFFDF4") : ColorBrush("#A0A39D");
        var random = Random.Shared;
        for (int i = 0; i < 76; i++)
        {
            var piece = new Rectangle
            {
                Width = random.Next(5, 11), Height = random.Next(8, 17),
                Fill = colors[i % colors.Length], Stroke = edge,
                StrokeThickness = winner == Side.Black ? 0.9 : 0.25,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            double left = width * (0.05 + random.NextDouble() * 0.90);
            Canvas.SetLeft(piece, left);
            Canvas.SetTop(piece, 0);
            var spin = new RotateTransform();
            var drift = new TranslateTransform();
            var movement = new TransformGroup();
            movement.Children.Add(spin);
            movement.Children.Add(drift);
            piece.RenderTransform = movement;
            Confetti.Children.Add(piece);

            int duration = random.Next(1300, 1950);
            var delay = TimeSpan.FromMilliseconds(random.Next(0, 500));
            var fall = new DoubleAnimation(-25, height + 25, TimeSpan.FromMilliseconds(duration))
            {
                BeginTime = delay,
                AccelerationRatio = 0.20
            };
            drift.Y = -25;
            drift.BeginAnimation(TranslateTransform.YProperty, fall);
            drift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, random.Next(-120, 121),
                TimeSpan.FromMilliseconds(duration)) { BeginTime = delay });
            spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(random.Next(180), random.Next(300, 1080),
                TimeSpan.FromMilliseconds(duration)) { BeginTime = delay });
        }
        confettiTimer?.Stop();
        confettiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
        confettiTimer.Tick += (_, _) => ClearConfetti();
        confettiTimer.Start();
    }

    private void ClearConfetti()
    {
        confettiTimer?.Stop();
        confettiTimer = null;
        Confetti.Children.Clear();
    }

    private void EndEffects()
    {
        ClearMoveAnimations();
        ClearConfetti();
    }
}
