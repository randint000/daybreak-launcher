using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Daybreak.Checkers;

internal enum Team { Red, Ivory }
internal enum Checker { Empty, RedMan, RedKing, IvoryMan, IvoryKing }
internal readonly record struct CheckersMove(int From, int To)
{
    public bool IsJump => Math.Abs(From / 8 - To / 8) == 2;
}
internal readonly record struct CheckersResult(Team? Winner, string Reason);

internal sealed class CheckersMatch
{
    private Checker[] board;
    private Dictionary<string, int> repetitions = new();
    private int quietTurns;

    public CheckersMatch() : this(OpeningBoard(), Team.Red) { }

    internal CheckersMatch(Checker[] start, Team turn)
    {
        board = (Checker[])start.Clone();
        Turn = turn;
        Legal = MovesForTurn();
        repetitions[BoardKey()] = 1;
    }

    public Team Turn { get; private set; }
    public int? ContinueFrom { get; private set; }
    public int Step { get; private set; }
    public CheckersMove? LastMove { get; private set; }
    public IReadOnlyList<CheckersMove> Legal { get; private set; }
    public CheckersResult? Result { get; private set; }
    public Checker this[int square] => board[square];

    internal CheckersMatch Fork()
    {
        var copy = (CheckersMatch)MemberwiseClone();
        copy.board = (Checker[])board.Clone();
        copy.repetitions = new Dictionary<string, int>(repetitions);
        return copy;
    }
    public int Count(Team team) => board.Count(checker => checker != Checker.Empty && ColorOf(checker) == team);
    public static Team Opposite(Team team) => team == Team.Red ? Team.Ivory : Team.Red;
    public static Team ColorOf(Checker checker) => checker is Checker.RedMan or Checker.RedKing ? Team.Red : Team.Ivory;
    public static bool IsKing(Checker checker) => checker is Checker.RedKing or Checker.IvoryKing;
    public static bool IsPlayable(int square) => (square % 8 + square / 8) % 2 == 0;

    private static Checker[] OpeningBoard()
    {
        var squares = new Checker[64];
        for (int square = 0; square < 64; square++)
        {
            if (IsPlayable(square))
                squares[square] = square / 8 < 3 ? Checker.RedMan : square / 8 >= 5 ? Checker.IvoryMan : Checker.Empty;
        }
        return squares;
    }

    private CheckersMove[] MovesForTurn()
    {
        var steps = new List<CheckersMove>();
        var jumps = new List<CheckersMove>();
        for (int square = 0; square < 64; square++)
        {
            if (board[square] != Checker.Empty && ColorOf(board[square]) == Turn)
            {
                jumps.AddRange(MovesFrom(square, capture: true));
                steps.AddRange(MovesFrom(square, capture: false));
            }
        }
        return (jumps.Count != 0 ? jumps : steps).ToArray();
    }

    private IEnumerable<CheckersMove> MovesFrom(int from, bool capture)
    {
        Checker piece = board[from];
        int forward = ColorOf(piece) == Team.Red ? 1 : -1;
        for (int y = -1; y <= 1; y += 2)
        {
            if (y != forward && !IsKing(piece))
                continue;
            for (int x = -1; x <= 1; x += 2)
            {
                int distance = capture ? 2 : 1;
                int file = from % 8 + x * distance;
                int rank = from / 8 + y * distance;
                if ((uint)file >= 8 || (uint)rank >= 8 || board[rank * 8 + file] != Checker.Empty)
                    continue;
                int to = rank * 8 + file;
                if (capture)
                {
                    Checker over = board[(from + to) / 2];
                    if (over == Checker.Empty || ColorOf(over) == Turn)
                        continue;
                }
                yield return new CheckersMove(from, to);
            }
        }
    }

    public bool Play(CheckersMove move)
    {
        if (Result is not null || !Legal.Contains(move))
            return false;

        Checker piece = board[move.From];
        board[move.From] = Checker.Empty;
        bool crowned = !IsKing(piece) && move.To / 8 == (Turn == Team.Red ? 7 : 0);
        board[move.To] = crowned ? Turn == Team.Red ? Checker.RedKing : Checker.IvoryKing : piece;
        if (move.IsJump)
            board[(move.From + move.To) / 2] = Checker.Empty;
        LastMove = move;
        Step++;
        quietTurns = move.IsJump || !IsKing(piece) ? 0 : quietTurns + 1;

        if (move.IsJump && !crowned)
        {
            CheckersMove[] continued = MovesFrom(move.To, capture: true).ToArray();
            if (continued.Length > 0)
            {
                ContinueFrom = move.To;
                Legal = continued;
                return true;
            }
        }

        ContinueFrom = null;
        Turn = Opposite(Turn);
        Legal = MovesForTurn();
        string key = BoardKey();
        int occurrence = repetitions.GetValueOrDefault(key) + 1;
        repetitions[key] = occurrence;
        if (Legal.Count == 0)
            Result = new CheckersResult(Opposite(Turn), $"{Turn} has no legal moves.");
        else if (occurrence == 3 || quietTurns >= 80)
            Result = new CheckersResult(null, occurrence == 3 ? "Threefold repetition." : "Forty quiet turns per side.");
        return true;
    }

    private string BoardKey()
    {
        var key = new StringBuilder(65).Append((char)Turn);
        foreach (Checker checker in board)
            key.Append((char)checker);
        return key.ToString();
    }
}
