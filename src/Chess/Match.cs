using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Daybreak.Chess;

internal readonly record struct TimeControl(int Minutes, int IncrementSeconds);
internal readonly record struct ClockState(long WhiteTicks, long BlackTicks);
internal readonly record struct GameResult(Side? Winner, string Reason)
{
    public string Title => Winner is Side side ? $"{side} wins" : "Draw";
}

internal sealed class Match
{
    private readonly Dictionary<string, int> repetitions = new();
    private readonly TimeProvider time;
    private readonly TimeSpan[] remaining = new TimeSpan[2];
    private readonly List<string> notation = [];
    private readonly List<string> engineMoves = [];
    private readonly string initialFen;
    private readonly bool clockAuthority;
    private long timestamp;

    public Match(Variant variant, TimeControl? control = null, TimeProvider? time = null, int? startNumber = null,
        bool clockAuthority = true)
    {
        if (control is { } timed && (timed.Minutes <= 0 || timed.IncrementSeconds < 0))
            throw new ArgumentOutOfRangeException(nameof(control));

        this.time = time ?? TimeProvider.System;
        this.clockAuthority = clockAuthority;
        Control = control;
        Position = Position.Start(variant, startNumber);
        initialFen = Position.ToFen(0);
        Legal = Position.LegalMoves();
        repetitions[Position.RepetitionKey(Legal)] = 1;
        remaining[0] = remaining[1] = TimeSpan.FromMinutes(control?.Minutes ?? 0);
        timestamp = this.time.GetTimestamp();
    }

    public Position Position { get; private set; }
    public IReadOnlyList<Move> Legal { get; private set; }
    public IReadOnlyList<string> Notation => notation;
    public TimeControl? Control { get; }
    public GameResult? Result { get; private set; }
    public Move? LastMove { get; private set; }
    public bool Paused { get; private set; }
    public bool CanPlay => !Paused && Result is null;
    public TimeSpan Remaining(Side side) => remaining[(int)side];
    public string EnginePosition() => engineMoves.Count == 0 ? $"position fen {initialFen}" :
        $"position fen {initialFen} moves {string.Join(' ', engineMoves)}";
    public ClockState Snapshot() => new(remaining[0].Ticks, remaining[1].Ticks);

    public void UpdateClock()
    {
        if (Control is null || !CanPlay)
            return;

        long now = time.GetTimestamp();
        Side turn = Position.Turn;
        int active = (int)turn;
        remaining[active] -= time.GetElapsedTime(timestamp, now);
        timestamp = now;
        if (remaining[active] <= TimeSpan.Zero)
        {
            remaining[active] = TimeSpan.Zero;
            if (clockAuthority)
            {
                Side opponent = Position.Opposite(turn);
                Result = Position.CanMate(opponent)
                    ? new GameResult(opponent, $"{turn} ran out of time")
                    : new GameResult(null, "Timeout with insufficient mating material");
            }
        }
    }

    public void Synchronize(ClockState clocks, GameResult? result)
    {
        remaining[0] = TimeSpan.FromTicks(clocks.WhiteTicks);
        remaining[1] = TimeSpan.FromTicks(clocks.BlackTicks);
        timestamp = time.GetTimestamp();
        Result = result;
    }

    public void TogglePause()
    {
        UpdateClock();
        if (Control is null || Result is not null)
            return;
        Paused = !Paused;
        timestamp = time.GetTimestamp();
    }

    public bool Play(Move move)
    {
        UpdateClock();
        if (!CanPlay || !Legal.Contains(move))
            return false;

        Position previous = Position;
        string label = FormatMove(move);
        engineMoves.Add(previous.ToUci(move));
        Position = previous.After(move);
        Legal = Position.LegalMoves();
        bool check = Position.IsInCheck(Position.Turn);
        bool mate = check && Legal.Count == 0;
        notation.Add(label + (mate ? "#" : check ? "+" : ""));
        LastMove = move;

        if (Control is { } control)
            remaining[(int)previous.Turn] += TimeSpan.FromSeconds(control.IncrementSeconds);
        timestamp = time.GetTimestamp();

        string key = Position.RepetitionKey(Legal);
        int repeat = repetitions.GetValueOrDefault(key) + 1;
        repetitions[key] = repeat;
        if (Legal.Count == 0)
        {
            Result = mate
                ? new GameResult(previous.Turn, "Checkmate")
                : new GameResult(null, "Stalemate");
        }
        else if (!Position.CanMate(Side.White) && !Position.CanMate(Side.Black))
        {
            Result = new GameResult(null, "Insufficient mating material");
        }
        else if (repeat >= 3)
        {
            Result = new GameResult(null, "Threefold repetition");
        }
        else if (Position.Variant != Variant.Crazyhouse && Position.QuietPlies >= 100)
        {
            Result = new GameResult(null, "Fifty-move rule");
        }
        return true;
    }

    public void Freeze()
    {
        UpdateClock();
        Paused = true;
    }

    public void Resign(Side? player = null)
    {
        UpdateClock();
        Side resigning = player ?? Position.Turn;
        Result ??= new GameResult(Position.Opposite(resigning), $"{resigning} resigned");
    }

    public void AgreeDraw()
    {
        UpdateClock();
        Result ??= new GameResult(null, "Draw by agreement");
    }

    private string FormatMove(Move move)
    {
        if (move.IsCastle)
            return move.To % 8 == 6 ? "O-O" : "O-O-O";
        if (move.Drop != Kind.None)
            return $"{Position.PieceLetter(move.Drop)}@{Position.SquareName(move.To)}";

        Kind kind = Position[move.From].Kind;
        bool capture = Position.IsCapture(move);
        string from = Position.SquareName(move.From);
        var label = new StringBuilder();
        if (kind == Kind.Pawn)
        {
            if (capture)
                label.Append(from[0]);
        }
        else
        {
            label.Append(Position.PieceLetter(kind));
            Move[] others = Legal.Where(m => m.From >= 0 && m.From != move.From && !m.IsCastle &&
                                              m.To == move.To && Position[m.From].Kind == kind).ToArray();
            if (others.Length > 0)
            {
                if (others.All(m => m.From % 8 != move.From % 8))
                    label.Append(from[0]);
                else if (others.All(m => m.From / 8 != move.From / 8))
                    label.Append(from[1]);
                else
                    label.Append(from);
            }
        }
        if (capture)
            label.Append('x');
        label.Append(Position.SquareName(move.To));
        if (move.Promotion != Kind.None)
            label.Append('=').Append(Position.PieceLetter(move.Promotion));
        return label.ToString();
    }
}
