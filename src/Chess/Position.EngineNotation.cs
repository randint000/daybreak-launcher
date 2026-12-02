using System.Text;

namespace Daybreak.Chess;

internal sealed partial class Position
{
    public string ToFen(int ply)
    {
        var fen = new StringBuilder(120);
        for (int rank = 7; rank >= 0; rank--)
        {
            int empty = 0;
            for (int file = 0; file < 8; file++)
            {
                Piece piece = board[rank * 8 + file];
                if (piece.IsEmpty)
                {
                    empty++;
                    continue;
                }
                if (empty > 0)
                {
                    fen.Append(empty);
                    empty = 0;
                }
                fen.Append(FenLetter(piece.Kind, piece.Side));
                if (piece.Promoted)
                    fen.Append('~');
            }
            if (empty > 0)
                fen.Append(empty);
            if (rank > 0)
                fen.Append('/');
        }
        if (Variant == Variant.Crazyhouse)
        {
            fen.Append('[');
            foreach (Side side in new[] { Side.White, Side.Black })
            {
                foreach (Kind kind in PocketKinds)
                    fen.Append(FenLetter(kind, side), PocketCount(side, kind));
            }
            fen.Append(']');
        }
        fen.Append(Turn == Side.White ? " w " : " b ");

        int rightsStart = fen.Length;
        for (int side = 0; side < 2; side++)
        {
            for (int wing = 1; wing >= 0; wing--)
            {
                int rook = castleRooks[side * 2 + wing];
                if (rook < 0)
                    continue;
                char right = Variant == Variant.Chess960 ? (char)('A' + rook % 8) : wing == 1 ? 'K' : 'Q';
                fen.Append(side == 0 ? right : char.ToLowerInvariant(right));
            }
        }
        if (fen.Length == rightsStart)
            fen.Append('-');
        fen.Append(' ').Append(enPassant >= 0 ? SquareName(enPassant) : "-");
        fen.Append(' ').Append(QuietPlies).Append(' ').Append(ply / 2 + 1);
        return fen.ToString();
    }

    public string ToUci(Move move)
    {
        if (move.Drop != Kind.None)
            return $"{PieceLetter(move.Drop)}@{SquareName(move.To)}";
        int target = move.IsCastle && Variant == Variant.Chess960 ? move.CastleRook : move.To;
        string uci = SquareName(move.From) + SquareName(target);
        return move.Promotion == Kind.None ? uci : uci + char.ToLowerInvariant(PieceLetter(move.Promotion));
    }

    private static char FenLetter(Kind kind, Side side) =>
        side == Side.White ? PieceLetter(kind) : char.ToLowerInvariant(PieceLetter(kind));
}
