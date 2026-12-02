using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Daybreak.Lan;

namespace Daybreak.Golf;

public partial class GolfWindow : Window
{
    private const int Port = 46830;
    private static readonly Brush BluePower = new SolidColorBrush(Color.FromRgb(98, 175, 231));
    private static readonly Brush FullPower = new SolidColorBrush(Color.FromRgb(255, 164, 80));
    private readonly DispatcherTimer animationTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Queue<Playback> shots = new();
    private GolfRound round = new(Random.Shared.Next());
    private LanSession? lan;
    private string? connectionError;
    private bool computer;
    private CancellationTokenSource? thinking;
    private bool waitingForHost;
    private bool metering;
    private bool changingClub;
    private double power;
    private long started;
    private int club;
    private int heading;
    private Playback? active;
    private string lastShot = "";

    private int OwnPlayer => lan?.IsHost == false ? 1 : 0;
    private bool CanShoot => !round.Finished && active is null && !waitingForHost &&
        (lan is null || lan.Active && round.Turn == OwnPlayer) && (!computer || round.Turn == 0);
    private bool CanAim => CanShoot && !metering;

    public GolfWindow()
    {
        InitializeComponent();
        Emblem.Source = GolfBoard.Emblem;
        ClubList.ItemsSource = GolfCourse.Clubs;
        animationTimer.Tick += Animate;
        Loaded += (_, _) => Course.Focus();
        ResetAim();
        Refresh();
    }

    protected override void OnClosed(EventArgs e)
    {
        animationTimer.Stop();
        thinking?.Cancel();
        lan?.Dispose();
        base.OnClosed(e);
    }

    private void NewLocal(object sender, RoutedEventArgs e) => StartRound(Random.Shared.Next());
    private void NewComputer(object sender, RoutedEventArgs e) => StartRound(Random.Shared.Next(), againstComputer: true);
    private void Host(object sender, RoutedEventArgs e) => OpenLobby(new GolfInvite(Random.Shared.Next()));
    private void Join(object sender, RoutedEventArgs e) => OpenLobby(null);

    private void StartRound(int seed, bool againstComputer = false, LanSession? session = null)
    {
        thinking?.Cancel();
        thinking = null;
        lan?.Dispose();
        lan = session;
        connectionError = null;
        computer = againstComputer;
        waitingForHost = false;
        metering = false;
        power = 0;
        lastShot = "";
        shots.Clear();
        active = null;
        animationTimer.Stop();
        round = new GolfRound(seed);
        ResetAim();
        Refresh();
        Course.Focus();
    }

    private void GameKey(object sender, KeyEventArgs e)
    {
        if (!CanShoot)
            return;
        if (e.Key == Key.Enter && !e.IsRepeat && e.OriginalSource is not Button)
        {
            AdvanceShot();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && metering)
        {
            metering = false;
            power = 0;
            animationTimer.Stop();
            Refresh();
            e.Handled = true;
            return;
        }
        if (!CanAim)
            return;
        switch (e.Key)
        {
            case Key.Up:
            case Key.W:
                SetClub((club + GolfCourse.Clubs.Count - 1) % GolfCourse.Clubs.Count);
                break;
            case Key.Down:
            case Key.S:
                SetClub((club + 1) % GolfCourse.Clubs.Count);
                break;
            case Key.Left:
            case Key.A:
                heading = Yard.Normalize(heading - AimStep());
                break;
            case Key.Right:
            case Key.D:
                heading = Yard.Normalize(heading + AimStep());
                break;
            default:
                return;
        }
        Refresh();
        e.Handled = true;
    }

    private static int AimStep() => (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 5 : 20;

    private void AimOnCourse(object sender, MouseButtonEventArgs e)
    {
        Course.Focus();
        if (!CanAim)
            return;
        Point position = e.GetPosition(Course);
        heading = Yard.Heading(new Yard(position.X, position.Y) - round.Ball(round.Turn));
        Refresh();
        e.Handled = true;
    }

    private void ResetAim()
    {
        Yard ball = round.Ball(round.Turn);
        heading = Yard.Heading(round.Hole.Pin - ball);
        double yards = (round.Hole.Pin - ball).Length;
        int suggested = yards <= 30 && round.Hole.Surface(ball) == Lie.Green ? GolfCourse.Clubs.Count - 1 :
            Enumerable.Range(0, GolfCourse.Clubs.Count - 1).MinBy(i =>
                Math.Abs(GolfRound.Reach(new GolfRound.InLie(round.Hole.Surface(ball), GolfCourse.Clubs[i])) - yards));
        SetClub(suggested);
    }

    private void SetClub(int selection)
    {
        club = selection;
        changingClub = true;
        ClubList.SelectedIndex = selection;
        ClubList.ScrollIntoView(ClubList.SelectedItem);
        changingClub = false;
    }

    private void SelectClub(object sender, RoutedEventArgs e)
    {
        if (changingClub || ClubList.SelectedIndex < 0 || !CanAim)
            return;
        club = ClubList.SelectedIndex;
        Course.Focus();
        Refresh();
    }

    private void ShotButton(object sender, RoutedEventArgs e)
    {
        Course.Focus();
        AdvanceShot();
    }

    private void AdvanceShot()
    {
        if (!CanShoot)
            return;
        if (!metering)
        {
            metering = true;
            power = 0;
            started = Stopwatch.GetTimestamp();
            animationTimer.Start();
            Refresh();
        }
        else
        {
            power = GolfRound.Meter(Stopwatch.GetElapsedTime(started).TotalSeconds);
            var shot = new GolfShot(club, heading, Math.Max(1, (int)(power * 1000)));
            metering = false;
            animationTimer.Stop();
            Submit(shot);
        }
    }

    private void Submit(GolfShot shot)
    {
        if (lan is { IsHost: false })
        {
            waitingForHost = true;
            _ = lan.SendAsync("shot", new GolfNetworkShot(round.Sequence + 1, shot));
            Refresh();
        }
        else
        {
            Apply(shot);
            if (lan is not null)
                _ = lan.SendAsync("applied", new GolfNetworkShot(round.Sequence, shot));
        }
    }

    private void Apply(GolfShot shot)
    {
        Yard first = round.Ball(0);
        Yard second = round.Ball(1);
        if (round.Play(shot) is not ShotResult result)
            throw new InvalidDataException("Invalid golf shot.");
        waitingForHost = metering = false;
        power = shot.Power / 1000.0;
        shots.Enqueue(new Playback(result, first, second));
        if (active is null)
            NextAnimation();
    }

    private void NextAnimation()
    {
        active = shots.TryDequeue(out Playback? animation) ? animation : null;
        if (active is null)
        {
            animationTimer.Stop();
            power = 0;
            if (!round.Finished)
                ResetAim();
            QueueComputer();
        }
        else
        {
            started = Stopwatch.GetTimestamp();
            animationTimer.Start();
        }
        Refresh();
    }

    private void Animate(object? sender, EventArgs e)
    {
        double seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        if (active is { } sequence)
        {
            double duration = SystemParameters.ClientAreaAnimation ? 1.65 : 0.25;
            if (seconds >= duration)
            {
                ShotResult result = sequence.Result;
                string outcome = result.Landing.Holed ? "Holed!" :
                    result.Landing.Penalty ? $"{GolfCourse.NameOf(result.Landing.Surface)} · +1 penalty stroke." :
                    result.Strokes >= GolfRound.StrokeLimit ? "Stroke limit reached." : $"Landed on {GolfCourse.NameOf(result.Landing.Surface).ToLowerInvariant()}.";
                lastShot = $"{PlayerName(result.Player)} · {outcome}";
                NextAnimation();
                return;
            }
            BoardFrame(seconds / duration);
        }
        else if (metering)
        {
            power = GolfRound.Meter(seconds);
            ShowPower();
            BoardFrame(0);
        }
    }

    private void QueueComputer()
    {
        if (!computer || round.Turn == 0 || round.Finished || active is not null || thinking is not null)
            return;
        thinking = new CancellationTokenSource();
        _ = PlayComputerAsync(round, thinking);
    }

    private async Task PlayComputerAsync(GolfRound game, CancellationTokenSource move)
    {
        using (move)
        {
            try
            {
                await Task.Delay(600, move.Token);
                if (!ReferenceEquals(game, round) || move.IsCancellationRequested)
                    return;
                thinking = null;
                Apply(game.ComputerShot());
            }
            catch (OperationCanceledException) when (move.IsCancellationRequested) { }
        }
    }

    private void OpenLobby(GolfInvite? invite)
    {
        bool hosting = invite is not null;
        var lobby = new LanLobby(this, "golf", Port, hosting ? JsonSerializer.Serialize(invite) : null);
        if (lobby.ShowDialog() != true || lobby.Peer is not { } peer)
            return;
        GolfInvite shared;
        try
        {
            shared = new LanMessage("setup", lobby.Setup).Read<GolfInvite>();
            if (shared.Seed < 0)
                throw new InvalidDataException();
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            peer.Dispose();
            LastShotLabel.Text = "The host sent an invalid golf setup.";
            return;
        }
        var session = new LanSession(peer, hosting, Receive, reason =>
        {
            connectionError = reason;
            waitingForHost = metering = false;
            power = 0;
            if (active is null)
                animationTimer.Stop();
            Refresh();
        });
        StartRound(shared.Seed, session: session);
        _ = session.ReceiveLoopAsync();
    }

    private void Receive(LanMessage message)
    {
        bool hosting = lan?.IsHost == true;
        if (message.Kind != (hosting ? "shot" : "applied"))
            throw new InvalidDataException("Unexpected golf message.");
        GolfNetworkShot move = message.Read<GolfNetworkShot>();
        int expected = hosting || waitingForHost ? 1 : 0;
        if (move.Sequence != round.Sequence + 1 || round.Turn != expected)
            throw new InvalidDataException("Unexpected golf turn.");
        Apply(move.Shot);
        if (hosting)
            _ = lan!.SendAsync("applied", move);
    }

    private string PlayerName(int player) => computer ? player == 0 ? "You" : "Computer" :
        lan is not null ? player == OwnPlayer ? "You" : "Friend" : $"Player {player + 1}";

    private void Refresh()
    {
        int holeIndex = active?.Result.Hole ?? round.HoleIndex;
        GolfHole hole = GolfCourse.Holes[holeIndex];
        Wind wind = round.WindAt(holeIndex);
        HoleTitle.Text = hole.Name;
        HoleInfo.Text = $"Hole {holeIndex + 1} / {GolfCourse.Holes.Count}  ·  Par {hole.Par}  ·  {hole.Length} yd";
        WindLabel.Text = $"{wind.Mph} mph {wind.Direction}";
        WindArrow.Angle = wind.Heading / 10.0;
        MatchType.Text = lan is not null ? $"LAN · You are Player {OwnPlayer + 1}" : computer ? "Solo · vs computer" : "Local two-player";
        TurnLabel.Text = connectionError is not null ? "Connection lost" :
            active is { } playing ? $"{PlayerName(playing.Result.Player)} · shot in play" :
            round.Finished ? RoundResult() :
            waitingForHost ? "Sending shot…" :
            computer && round.Turn == 1 ? "Computer is aiming…" : $"{PlayerName(round.Turn)} to play";
        Yard ball = active?.Result.Start ?? round.Ball(round.Turn);
        string distance = $"{(hole.Pin - ball).Length:0} yd to pin";
        Lie terrain = hole.Surface(ball);
        int reach = (int)Math.Round(GolfRound.Reach(new GolfRound.InLie(terrain, GolfCourse.Clubs[club])));
        LieLabel.Text = $"{GolfCourse.NameOf(terrain)} · {distance} · {reach} yd reach";
        LastShotLabel.Text = connectionError ?? lastShot;
        FirstScore.Text = ScoreLine(0);
        SecondScore.Text = ScoreLine(1);
        ShotHint.Text = metering ? "Enter to swing · Orange is full power" :
            CanAim ? "↑/↓ or W/S club · ←/→ or A/D aim · Enter to set power" :
            "";
        ClubList.IsHitTestVisible = ClubList.Focusable = CanAim;
        SwingButton.IsEnabled = CanShoot;
        SwingButton.Content = metering ? "Swing" : "Set power";
        HostButton.IsEnabled = JoinButton.IsEnabled = ComputerButton.IsEnabled = lan is null;
        LocalButton.Content = lan is null ? "New local" : "Leave LAN";
        ShowPower();
        BoardFrame(0);
    }

    private string ScoreLine(int player)
    {
        string holes = string.Join("  ", Enumerable.Range(0, GolfCourse.Holes.Count)
            .Select(i => round.Score(i, player) == 0 ? "–" : round.Score(i, player).ToString()));
        return $"{PlayerName(player),-9} {holes}   | {round.Total(player)}";
    }

    private string RoundResult() => round.Total(0) == round.Total(1) ? "Round tied" :
        $"{PlayerName(round.Total(0) < round.Total(1) ? 0 : 1)} wins";

    private void ShowPower()
    {
        MeterFill.Width = Math.Max(0, MeterTrack.ActualWidth - 2) * power;
        MeterFill.Background = power == 1 ? FullPower : BluePower;
        PowerLabel.Text = metering || active is not null ? $"{(int)(power * 100)}%" : "";
    }

    private void BoardFrame(double progress)
    {
        if (active is { } motion)
        {
            Course.Display(new GolfScene(GolfCourse.Holes[motion.Result.Hole], motion.First, motion.Second,
                motion.Result.Player, null, null, motion.Result, progress));
            return;
        }
        Yard ball = round.Ball(round.Turn);
        Yard? reach = CanShoot ? GolfRound.Aim(round.Hole, round.Wind, ball, new GolfShot(club, heading, 1000)) : null;
        Yard? preview = metering ? GolfRound.Aim(round.Hole, round.Wind, ball,
            new GolfShot(club, heading, (int)Math.Round(power * 1000))) : null;
        Course.Display(new GolfScene(round.Hole, round.Ball(0), round.Ball(1), round.Turn, reach, preview, null, 0));
    }

    private sealed record Playback(ShotResult Result, Yard First, Yard Second);
    private sealed record GolfInvite(int Seed);
    private sealed record GolfNetworkShot(int Sequence, GolfShot Shot);
}
