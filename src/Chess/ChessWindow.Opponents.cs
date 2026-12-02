using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Daybreak.Lan;

namespace Daybreak.Chess;

public partial class ChessWindow
{
    private const int LanPort = 46828;
    private LanSession? lan;
    private bool lanWaiting;
    private string? lanProblem;
    private ComputerOpponent? computer;
    private CancellationTokenSource? preparingEngine;
    private CancellationTokenSource? computerTurn;
    private string? engineProblem;

    private Side LanSide => lan?.IsHost == true ? Side.White : Side.Black;
    private bool CanChoose => match.CanPlay && !lanWaiting &&
        (lan is null || lan.Active && match.Position.Turn == LanSide) &&
        (computer is null || match.Position.Turn == computer.Human);

    private void StartMatch(Match next, ComputerOpponent? opponent = null, LanSession? session = null)
    {
        CloseOpponents();
        EndEffects();
        shownResult = false;
        lan = session;
        computer = opponent;
        match = next;
        history.Clear();
        flipped = session is { IsHost: false } || opponent?.Human == Side.Black;
        ClearSelection();
        Refresh();
        QueueComputer();
    }

    private void CloseOpponents()
    {
        preparingEngine?.Cancel();
        computerTurn?.Cancel();
        computerTurn = null;
        computer = null;
        engineProblem = null;
        lan?.Dispose();
        lan = null;
        lanWaiting = false;
        lanProblem = null;
    }

    private async Task StartComputerAsync(Variant variant, TimeControl? control)
    {
        if (preparingEngine is not null)
            return;
        using var request = new CancellationTokenSource();
        preparingEngine = request;
        int rating = (int)Math.Round(RatingField.Value / 100) * 100;
        Side human = HumanBlack.IsChecked == true ? Side.Black : Side.White;
        SetupFields.IsEnabled = StartGameButton.IsEnabled = false;
        SetupError.Text = $"Preparing {EngineOpponent.Name(variant)}…";
        try
        {
            string engine = await EngineOpponent.PrepareAsync(variant, request.Token);
            if (!request.IsCancellationRequested)
            {
                preparingEngine = null;
                CloseDialog();
                StartMatch(new Match(variant, control), new ComputerOpponent(rating, human, engine));
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or HttpRequestException or OperationCanceledException or UnauthorizedAccessException)
        {
            if (!request.IsCancellationRequested)
                SetupError.Text = "Could not prepare the engine. Check your connection and try again.";
        }
        finally
        {
            preparingEngine = null;
            SetupFields.IsEnabled = StartGameButton.IsEnabled = true;
        }
    }

    private void QueueComputer()
    {
        if (computer is not { } opponent || computerTurn is not null || engineProblem is not null ||
            !match.CanPlay || match.Position.Turn == opponent.Human)
            return;
        var request = new CancellationTokenSource();
        computerTurn = request;
        _ = PlayComputerAsync(match, opponent, request);
    }

    private async Task PlayComputerAsync(Match current, ComputerOpponent opponent, CancellationTokenSource request)
    {
        using (request)
        {
            try
            {
                await Task.Delay(180, request.Token);
                int requested = opponent.Rating switch
                {
                    3000 => 3600,
                    >= 2600 => 2300,
                    >= 2000 => 1200,
                    _ => 700
                };
                int budget = current.Control is null ? requested :
                    (int)Math.Clamp(current.Remaining(current.Position.Turn).TotalMilliseconds / 6, 60, requested);
                Move move = await EngineOpponent.ChooseMoveAsync(opponent, current.Position, current.Legal,
                    current.Notation.Count, budget, request.Token, current.EnginePosition());
                if (ReferenceEquals(computerTurn, request))
                {
                    computerTurn = null;
                    if (current.CanPlay)
                        Commit(move);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or Win32Exception or InvalidOperationException or OperationCanceledException
                                       or UnauthorizedAccessException)
            {
                if (ReferenceEquals(computerTurn, request))
                {
                    computerTurn = null;
                    if (current.Result is null && !request.IsCancellationRequested)
                    {
                        engineProblem = "Retry the engine or start a new game.";
                        if (current.Control is not null && !current.Paused)
                            current.TogglePause();
                        Refresh();
                    }
                }
            }
        }
    }

    private void RetryEngine(object sender, RoutedEventArgs e)
    {
        engineProblem = null;
        if (match.Paused)
            match.TogglePause();
        Refresh();
        QueueComputer();
    }

    private void JoinLan(object sender, RoutedEventArgs e)
    {
        if (!DialogShade.IsVisible && lan is null)
            OpenLan(null);
    }

    private void OpenLan(ChessInvite? invite)
    {
        bool hosting = invite is not null;
        var lobby = new LanLobby(this, "chess", LanPort, hosting ? JsonSerializer.Serialize(invite) : null);
        if (lobby.ShowDialog() != true || lobby.Peer is not { } peer)
            return;

        ChessInvite config;
        try
        {
            config = new LanMessage("setup", lobby.Setup).Read<ChessInvite>();
            if (!Enum.IsDefined(config.Variant) ||
                config.Control is { } control && (control.Minutes is < 1 or > 180 || control.IncrementSeconds is < 0 or > 120) ||
                (config.Variant == Variant.Chess960 ? config.StartNumber is null or < 0 or > 959 : config.StartNumber is not null))
                throw new InvalidDataException("Invalid chess game setup.");
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            peer.Dispose();
            StatusDetail.Text = "The host sent an invalid chess game setup.";
            StatusDetail.Visibility = Visibility.Visible;
            return;
        }

        var session = new LanSession(peer, hosting, ReceiveChess, reason =>
        {
            lanProblem = reason;
            lanWaiting = false;
            match.Freeze();
            ClearSelection();
            if (PromotionPanel.IsVisible)
                CloseDialog();
            Refresh();
        });
        StartMatch(new Match(config.Variant, config.Control, startNumber: config.StartNumber, clockAuthority: hosting),
            session: session);
        _ = session.ReceiveLoopAsync();
    }

    private void Submit(Move move)
    {
        if (!CanChoose)
            return;
        if (lan is { IsHost: false })
        {
            lanWaiting = true;
            ClearSelection();
            _ = lan.SendAsync("move", new ChessRequest(match.Notation.Count + 1, move));
            Refresh();
            return;
        }
        if (Commit(move))
            PublishLanMove(move);
        else
            PublishLanResult();
    }

    private void ReceiveChess(LanMessage message)
    {
        if (lan is null)
            throw new InvalidDataException("No chess session.");

        if (lan.IsHost)
        {
            if (match.Result is not null)
                return;
            if (message.Kind == "resign")
            {
                Resign(Side.Black);
                return;
            }
            if (message.Kind != "move")
                throw new InvalidDataException("Unexpected move request.");
            ChessRequest request = message.Read<ChessRequest>();
            if (request.Ply != match.Notation.Count + 1 || match.Position.Turn != Side.Black || !match.Legal.Contains(request.Move))
                throw new InvalidDataException("Invalid chess move request.");
            if (Commit(request.Move))
                PublishLanMove(request.Move);
            else
                PublishLanResult();
            return;
        }

        if (message.Kind == "result")
        {
            ChessUpdate end = message.Read<ChessUpdate>();
            if (end.Ply != match.Notation.Count || end.Result is null)
                throw new InvalidDataException("Invalid chess result.");
            Validate(end);
            match.Synchronize(end.Clock, end.Result);
            lanWaiting = false;
            ClearSelection();
            if (PromotionPanel.IsVisible)
                CloseDialog();
            Refresh();
            return;
        }

        if (message.Kind != "applied")
            throw new InvalidDataException("Unexpected update from host.");
        ChessUpdate update = message.Read<ChessUpdate>();
        Validate(update);
        if (update.Ply != match.Notation.Count + 1 || update.Move is not { } move ||
            match.Position.Turn == Side.Black && !lanWaiting)
            throw new InvalidDataException("Invalid chess turn from host.");
        lanWaiting = false;
        if (!Commit(move, update.Clock, update.Result))
            throw new InvalidDataException("Host move is illegal.");
    }

    private static void Validate(ChessUpdate update)
    {
        long limit = TimeSpan.FromDays(30).Ticks;
        if (update.Clock.WhiteTicks < 0 || update.Clock.WhiteTicks > limit ||
            update.Clock.BlackTicks < 0 || update.Clock.BlackTicks > limit ||
            update.Result is { } result && (string.IsNullOrWhiteSpace(result.Reason) ||
                result.Winner is Side winner && !Enum.IsDefined(winner)))
            throw new InvalidDataException("Invalid chess game state.");
    }

    private void PublishLanMove(Move move)
    {
        if (lan is { IsHost: true })
            _ = lan.SendAsync("applied", new ChessUpdate(match.Notation.Count, move, match.Snapshot(), match.Result));
    }

    private void PublishLanResult()
    {
        if (lan is { IsHost: true } && match.Result is not null)
            _ = lan.SendAsync("result", new ChessUpdate(match.Notation.Count, null, match.Snapshot(), match.Result));
    }

    private void Resign(Side side)
    {
        if (lan is { IsHost: false })
        {
            lanWaiting = true;
            _ = lan.SendAsync("resign", side);
        }
        else
        {
            match.Resign(side);
            PublishLanResult();
        }
        Refresh();
    }

    private sealed record ChessInvite(Variant Variant, TimeControl? Control, int? StartNumber);
    private sealed record ChessRequest(int Ply, Move Move);
    private sealed record ChessUpdate(int Ply, Move? Move, ClockState Clock, GameResult? Result);
}
