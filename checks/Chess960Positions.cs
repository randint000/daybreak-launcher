using System;

namespace Daybreak.Chess;

internal sealed partial class Position
{
    internal static Position TestChess960Position(string fen)
    {
        string[] fields = fen.Split(' ');
        var position = new Position(Variant.Chess960) { Turn = fields[1] == "w" ? Side.White : Side.Black };
        string[] ranks = fields[0].Split('/');
        for (int row = 0; row < 8; row++)
        {
            int file = 0;
            foreach (char symbol in ranks[row])
            {
                if (char.IsAsciiDigit(symbol))
                    file += symbol - '0';
                else
                    position.board[(7 - row) * 8 + file++] = new Piece((Kind)" PNBRQK".IndexOf(char.ToUpperInvariant(symbol)),
                        char.IsAsciiLetterUpper(symbol) ? Side.White : Side.Black);
            }
        }
        foreach (char right in fields[2])
        {
            if (right == '-')
                continue;
            Side side = char.IsAsciiLetterUpper(right) ? Side.White : Side.Black;
            int file = char.ToLowerInvariant(right) - 'a';
            int wing = file < position.KingSquare(side) % 8 ? 0 : 1;
            position.castleRooks[(int)side * 2 + wing] = file + (side == Side.White ? 0 : 56);
        }
        if (fields[3] != "-")
            position.enPassant = (fields[3][1] - '1') * 8 + fields[3][0] - 'a';
        position.QuietPlies = int.Parse(fields[4]);
        return position;
    }
}
