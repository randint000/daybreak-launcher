using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Daybreak.Chess;

namespace Daybreak;

internal sealed record GameEntry(string Title, string Category, string Description, ImageSource Artwork,
    Func<Window> OpenWindow);

internal static class GameLibrary
{
    public static IReadOnlyList<GameEntry> Entries { get; } =
    [
        new("Chess", "Local multiplayer", "Play Standard, Chess960, or Crazyhouse with a friend on the same board.",
            PieceArt.For(Kind.Knight, Side.White), () => new ChessWindow())
    ];
}
