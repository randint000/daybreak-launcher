using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Daybreak.Chess;

internal enum Variant { Standard, Chess960, Crazyhouse }
internal enum Side { White, Black }
internal enum Kind { None, Pawn, Knight, Bishop, Rook, Queen, King }

internal readonly record struct Piece(Kind Kind, Side Side, bool Promoted = false)
{
    public bool IsEmpty => Kind == Kind.None;
}

internal readonly record struct Move(int From, int To, Kind Promotion = Kind.None,
    Kind Drop = Kind.None, int CastleRook = -1, bool EnPassant = false)
{
    public bool IsCastle => CastleRook >= 0;
}

internal sealed partial class Position
{
    private static readonly (int X, int Y)[] Orthogonal = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    private static readonly (int X, int Y)[] Diagonal = [(1, 1), (-1, 1), (1, -1), (-1, -1)];
    private static readonly (int X, int Y)[] Adjacent = [.. Orthogonal, .. Diagonal];
    private static readonly (int X, int Y)[] KnightSteps =
        [(1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2)];
    private static readonly Kind[] Promotions = [Kind.Queen, Kind.Rook, Kind.Bishop, Kind.Knight];
    public static readonly IReadOnlyList<Kind> PocketKinds =
        Array.AsReadOnly(new[] { Kind.Pawn, Kind.Knight, Kind.Bishop, Kind.Rook, Kind.Queen });

    private Piece[] board = new Piece[64];
    private int[] castleRooks = [-1, -1, -1, -1];
    private int[,] pockets = new int[2, 6];
    private int enPassant = -1;

    private Position(Variant variant) => Variant = variant;

    public Variant Variant { get; }
    public int? StartNumber { get; private set; }
    public Side Turn { get; private set; }
    public int QuietPlies { get; private set; }
    public Piece this[int square] => board[square];

    public static Position Start(Variant variant, int? startNumber = null)
    {
        var position = new Position(variant);
        Kind[] back = [Kind.Rook, Kind.Knight, Kind.Bishop, Kind.Queen, Kind.King, Kind.Bishop, Kind.Knight, Kind.Rook];
        if (variant == Variant.Chess960)
        {
            int number = startNumber ?? Random.Shared.Next(960);
            if (number is < 0 or > 959)
                throw new ArgumentOutOfRangeException(nameof(startNumber));
            back = BackRank960(number);
            position.StartNumber = number;
        }

        for (int file = 0; file < 8; file++)
        {
            position.board[file] = new Piece(back[file], Side.White);
            position.board[file + 8] = new Piece(Kind.Pawn, Side.White);
            position.board[file + 48] = new Piece(Kind.Pawn, Side.Black);
            position.board[file + 56] = new Piece(back[file], Side.Black);
        }

        int left = Array.IndexOf(back, Kind.Rook);
        int right = Array.LastIndexOf(back, Kind.Rook);
        position.castleRooks = [left, right, left + 56, right + 56];
        return position;
    }

    private static Kind[] BackRank960(int number)
    {
        var back = new Kind[8];
        back[number % 4 * 2 + 1] = Kind.Bishop;
        number /= 4;
        back[number % 4 * 2] = Kind.Bishop;
        number /= 4;
        int[] empty = EmptyFiles(back);
        back[empty[number % 6]] = Kind.Queen;
        number /= 6;

        // The ten lexicographically ordered pairs choose two of the five open files.
        (int First, int Second)[] pairs =
            [(0, 1), (0, 2), (0, 3), (0, 4), (1, 2), (1, 3), (1, 4), (2, 3), (2, 4), (3, 4)];
        empty = EmptyFiles(back);
        (int first, int second) = pairs[number];
        back[empty[first]] = back[empty[second]] = Kind.Knight;
        empty = EmptyFiles(back);
        back[empty[0]] = back[empty[2]] = Kind.Rook;
        back[empty[1]] = Kind.King;
        return back;
    }

    private static int[] EmptyFiles(Kind[] back) =>
        Enumerable.Range(0, 8).Where(file => back[file] == Kind.None).ToArray();

    public int PocketCount(Side side, Kind kind) => pockets[(int)side, (int)kind];
    public static Side Opposite(Side side) => side == Side.White ? Side.Black : Side.White;
    public static string SquareName(int square) => $"{(char)('a' + square % 8)}{square / 8 + 1}";
    public static char PieceLetter(Kind kind) => " PNBRQK"[(int)kind];
    public static int CastleRookDestination(Move move) => move.To / 8 * 8 + (move.To % 8 == 6 ? 5 : 3);
    public int KingSquare(Side side) => Array.FindIndex(board, p => p.Kind == Kind.King && p.Side == side);
    public bool IsInCheck(Side side) => IsAttacked(KingSquare(side), Opposite(side));
    public bool IsCapture(Move move) => !move.IsCastle && (move.EnPassant || !board[move.To].IsEmpty);

    public Move[] LegalMoves() => PseudoMoves()
        .Where(move => !After(move).IsInCheck(Turn))
        .ToArray();

    private IEnumerable<Move> PseudoMoves()
    {
        for (int from = 0; from < 64; from++)
        {
            Piece piece = board[from];
            if (piece.IsEmpty || piece.Side != Turn)
                continue;

            IEnumerable<Move> moves = piece.Kind switch
            {
                Kind.Pawn => PawnMoves(from),
                Kind.Knight => Walk(from, KnightSteps, false),
                Kind.Bishop => Walk(from, Diagonal, true),
                Kind.Rook => Walk(from, Orthogonal, true),
                Kind.Queen => Walk(from, Adjacent, true),
                Kind.King => Walk(from, Adjacent, false).Concat(Castles(from)),
                _ => []
            };
            foreach (Move move in moves)
                yield return move;
        }

        if (Variant != Variant.Crazyhouse)
            yield break;

        foreach (Kind kind in PocketKinds)
        {
            if (PocketCount(Turn, kind) == 0)
                continue;
            for (int to = 0; to < 64; to++)
            {
                if (board[to].IsEmpty && (kind != Kind.Pawn || to / 8 is not (0 or 7)))
                    yield return new Move(-1, to, Drop: kind);
            }
        }
    }

    private IEnumerable<Move> Walk(int from, (int X, int Y)[] directions, bool slide)
    {
        foreach ((int dx, int dy) in directions)
        {
            int x = from % 8 + dx;
            int y = from / 8 + dy;
            while ((uint)x < 8 && (uint)y < 8)
            {
                int to = y * 8 + x;
                Piece target = board[to];
                if (target.IsEmpty || target.Side != Turn && target.Kind != Kind.King)
                    yield return new Move(from, to);
                if (!slide || !target.IsEmpty)
                    break;
                x += dx;
                y += dy;
            }
        }
    }

    private IEnumerable<Move> PawnMoves(int from)
    {
        int direction = Turn == Side.White ? 1 : -1;
        int rank = from / 8;
        int nextRank = rank + direction;
        int file = from % 8;
        if ((uint)nextRank >= 8)
            yield break;

        int forward = from + 8 * direction;
        if (board[forward].IsEmpty)
        {
            foreach (Move move in PawnArrival(from, forward))
                yield return move;

            int doubleStep = forward + 8 * direction;
            if (rank == (Turn == Side.White ? 1 : 6) && board[doubleStep].IsEmpty)
                yield return new Move(from, doubleStep);
        }

        for (int delta = -1; delta <= 1; delta += 2)
        {
            if ((uint)(file + delta) >= 8)
                continue;
            int target = forward + delta;
            if (target == enPassant)
                yield return new Move(from, target, EnPassant: true);
            else if (!board[target].IsEmpty && board[target].Side != Turn && board[target].Kind != Kind.King)
            {
                foreach (Move move in PawnArrival(from, target))
                    yield return move;
            }
        }
    }

    private static IEnumerable<Move> PawnArrival(int from, int to)
    {
        if (to / 8 is 0 or 7)
        {
            foreach (Kind kind in Promotions)
                yield return new Move(from, to, Promotion: kind);
        }
        else
        {
            yield return new Move(from, to);
        }
    }

    private IEnumerable<Move> Castles(int king)
    {
        Side opponent = Opposite(Turn);
        if (IsAttacked(king, opponent))
            yield break;

        int rankStart = Turn == Side.White ? 0 : 56;
        for (int wing = 0; wing < 2; wing++)
        {
            int rook = castleRooks[(int)Turn * 2 + wing];
            if (rook < 0)
                continue;

            int kingTo = rankStart + (wing == 0 ? 2 : 6);
            int rookTo = rankStart + (wing == 0 ? 3 : 5);
            if (!CastlePathIsClear(king, kingTo, king, rook) || !CastlePathIsClear(rook, rookTo, king, rook))
                continue;

            // The rook stays on its original square while checking the king's transit squares.
            // LegalMoves checks the destination again with both pieces in their final positions.
            bool safe = true;
            for (int square = Math.Min(king, kingTo) + 1; square < Math.Max(king, kingTo); square++)
            {
                if (IsAttacked(square, opponent, king))
                {
                    safe = false;
                    break;
                }
            }
            if (safe)
                yield return new Move(king, kingTo, CastleRook: rook);
        }
    }

    private bool CastlePathIsClear(int start, int end, int king, int rook)
    {
        for (int square = Math.Min(start, end); square <= Math.Max(start, end); square++)
        {
            if (square != king && square != rook && !board[square].IsEmpty)
                return false;
        }
        return true;
    }

    private bool IsAttacked(int square, Side by, int ignored = -1)
    {
        int x = square % 8;
        int y = square / 8;
        int pawnRank = y + (by == Side.White ? -1 : 1);
        if (At(x - 1, pawnRank, ignored) == new Piece(Kind.Pawn, by) ||
            At(x + 1, pawnRank, ignored) == new Piece(Kind.Pawn, by))
            return true;

        foreach ((int dx, int dy) in KnightSteps)
        {
            Piece piece = At(x + dx, y + dy, ignored);
            if (piece.Kind == Kind.Knight && piece.Side == by)
                return true;
        }

        foreach ((int dx, int dy) in Adjacent)
        {
            Kind slider = dx == 0 || dy == 0 ? Kind.Rook : Kind.Bishop;
            for (int step = 1; (uint)(x + dx * step) < 8 && (uint)(y + dy * step) < 8; step++)
            {
                Piece piece = At(x + dx * step, y + dy * step, ignored);
                if (piece.IsEmpty)
                    continue;
                if (piece.Side == by && (piece.Kind == slider || piece.Kind == Kind.Queen ||
                                         piece.Kind == Kind.King && step == 1))
                    return true;
                break;
            }
        }
        return false;
    }

    private Piece At(int x, int y, int ignored)
    {
        int square = y * 8 + x;
        return (uint)x < 8 && (uint)y < 8 && square != ignored ? board[square] : default;
    }

    // Moves passed here come from this position's move generator.
    public Position After(Move move)
    {
        var next = (Position)MemberwiseClone();
        next.board = (Piece[])board.Clone();
        next.castleRooks = (int[])castleRooks.Clone();
        if (Variant == Variant.Crazyhouse)
            next.pockets = (int[,])pockets.Clone();
        next.enPassant = -1;
        next.Turn = Opposite(Turn);
        next.QuietPlies++;

        if (move.Drop != Kind.None)
        {
            next.pockets[(int)Turn, (int)move.Drop]--;
            next.board[move.To] = new Piece(move.Drop, Turn);
            next.QuietPlies = 0;
            return next;
        }

        Piece moving = board[move.From];
        next.board[move.From] = default;
        if (moving.Kind == Kind.King)
        {
            int index = (int)Turn * 2;
            next.castleRooks[index] = next.castleRooks[index + 1] = -1;
        }

        if (move.IsCastle)
        {
            int rookDestination = CastleRookDestination(move);
            next.board[move.CastleRook] = default;
            next.board[rookDestination] = board[move.CastleRook];
            next.board[move.To] = moving;
            return next;
        }

        int capturedSquare = move.EnPassant ? move.To + (Turn == Side.White ? -8 : 8) : move.To;
        Piece captured = board[capturedSquare];
        next.board[capturedSquare] = default;
        next.board[move.To] = move.Promotion == Kind.None ? moving :
            new Piece(move.Promotion, Turn, Promoted: Variant == Variant.Crazyhouse);
        if (!captured.IsEmpty || moving.Kind == Kind.Pawn)
            next.QuietPlies = 0;
        if (!captured.IsEmpty && Variant == Variant.Crazyhouse)
            next.pockets[(int)Turn, (int)(captured.Promoted ? Kind.Pawn : captured.Kind)]++;
        if (moving.Kind == Kind.Pawn && Math.Abs(move.To - move.From) == 16)
            next.enPassant = (move.From + move.To) / 2;

        for (int index = 0; index < next.castleRooks.Length; index++)
        {
            if (next.castleRooks[index] == move.From || next.castleRooks[index] == capturedSquare)
                next.castleRooks[index] = -1;
        }
        return next;
    }

    public string RepetitionKey(IReadOnlyList<Move> legal)
    {
        var key = new StringBuilder(112);
        foreach (Piece piece in board)
        {
            char letter = PieceLetter(piece.Kind);
            key.Append(piece.Side == Side.White ? letter : char.ToLowerInvariant(letter));
            if (piece.Promoted)
                key.Append('~');
        }
        key.Append('|').Append((int)Turn);
        foreach (int rook in castleRooks)
            key.Append('|').Append(rook);
        if (legal.Any(m => m.EnPassant))
            key.Append('|').Append(enPassant);
        if (Variant == Variant.Crazyhouse)
        {
            key.Append('|');
            foreach (int count in pockets)
                key.Append(count).Append(',');
        }
        return key.ToString();
    }

    public bool CanMate(Side side)
    {
        if (Variant == Variant.Crazyhouse)
            return true;

        var own = new List<Kind>();
        var enemy = new List<Kind>();
        var bishopColors = new HashSet<int>();
        for (int square = 0; square < 64; square++)
        {
            Piece piece = board[square];
            if (piece.Kind is Kind.None or Kind.King)
                continue;
            (piece.Side == side ? own : enemy).Add(piece.Kind);
            if (piece.Kind == Kind.Bishop)
                bishopColors.Add((square / 8 + square % 8) % 2);
        }

        if (own.Any(kind => kind is Kind.Pawn or Kind.Rook or Kind.Queen))
            return true;
        if (own.Contains(Kind.Bishop))
            return bishopColors.Count == 2 || own.Contains(Kind.Knight) || enemy.Any(kind => kind != Kind.Bishop);
        return own.Count >= 2 || own.Count == 1 && enemy.Any(kind => kind != Kind.Queen);
    }
}
