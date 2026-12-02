using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Daybreak.Checkers;
using Daybreak.Chess;

namespace Daybreak;

internal sealed record GameEntry(string Title, string Category, string Description, ImageSource Artwork,
    Func<Window> OpenWindow);

internal static class GameLibrary
{
    public static IReadOnlyList<GameEntry> Entries { get; } =
    [
        new("Chess", "Local · LAN · Computer", "Play Standard, Chess960, or Crazyhouse with a friend or a chess engine.",
            PieceArt.For(Kind.Knight, Side.White), () => new ChessWindow()),
        new("Checkers", "Local · LAN", "Jump, capture, and crown your pieces in classic checkers for two players.",
            CheckerArt.For(Checker.RedKing), () => new CheckersWindow())
    ];
}
