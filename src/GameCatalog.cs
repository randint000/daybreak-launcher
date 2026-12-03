using System;
using System.Collections.Generic;
using System.IO;

namespace Daybreak;

internal enum GameCategory { Board, Cards, Sports, Installed }
internal enum GameKind { Executable, LocalPage }

internal sealed record CatalogGame(string Title, GameCategory Category, string Publisher, string Description,
    string Package, string Entry, GameKind Kind = GameKind.LocalPage);

internal static class GameCatalog
{
    internal static IReadOnlyList<CatalogGame> Games { get; } =
    [
        new("Chess", GameCategory.Board, "JFXChess", "Play classic chess on one computer or challenge Stockfish.",
            "jfxchess", "jfxchess.exe", GameKind.Executable),
        new("Checkers", GameCategory.Board, "wavde", "Play a friend on one screen or play against the computer.",
            "wavde", "checkers/index.html"),
        new("Super Video Golf", GameCategory.Sports, "fallahn", "Play retro 3D golf with computer opponents, local multiplayer, or LAN.",
            "super-video-golf", "golf.exe", GameKind.Executable),
        new("Blackjack", GameCategory.Cards, "The Green Room", "Play at a green-felt table with animated deals, chip stacks, and classic Blackjack rules.",
            "blackjack", "index.html"),
        new("Mini Golf", GameCategory.Sports, "Mini Golf Mania", "Drag and release to putt through nine colourful carnival holes with windmills, ramps, and boost pads.",
            "mini-golf-mania", "index.html"),
    ];

    internal static string PackageDirectory(CatalogGame game) =>
        Path.Combine(AppContext.BaseDirectory, "Games", game.Package);

    internal static string EntryPath(CatalogGame game) => Path.Combine(PackageDirectory(game), game.Entry);
}
