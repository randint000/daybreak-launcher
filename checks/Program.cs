using System;
using System.IO;
using System.Linq;
using Daybreak;

var games = GameCatalog.Games;
Require(games.Select(game => game.Title).SequenceEqual(["Chess", "Checkers", "Super Video Golf", "Blackjack"]),
    "The offline catalog contains Chess, Checkers, Super Video Golf, and Blackjack.");
Require(games.All(game => GameCatalog.EntryPath(game).StartsWith(
    Path.Combine(AppContext.BaseDirectory, "Games") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)),
    "Each entry resolves inside the included Games folder.");
Require(games.All(game => Path.GetExtension(game.Entry) ==
    (game.Kind == GameKind.LocalPage ? ".html" : ".exe")), "Launch types match packaged files.");
Require(games.Single(game => game.Title == "Super Video Golf").Kind == GameKind.Executable, "Golf runs from its local copy.");
Require(games.Single(game => game.Title == "Chess").Kind == GameKind.Executable, "Chess runs from its local copy.");

if (args.Length == 1)
{
    foreach (var game in games)
        Require(File.Exists(Path.Combine(args[0], "Games", game.Package, game.Entry)), $"Package contains {game.Title}.");
    var packaged = Directory.EnumerateDirectories(Path.Combine(args[0], "Games")).Select(Path.GetFileName);
    Require(packaged.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(games.Select(game => game.Package)),
        "The package contains exactly the four catalog games.");
    Require(!File.Exists(Path.Combine(args[0], "Games", "wavde", "index.html")),
        "Checkers is packaged without the upstream game collection.");
    Require(File.Exists(Path.Combine(args[0], "WebView2Runtime", "msedgewebview2.exe")), "Package contains the offline game runtime.");
}
Console.WriteLine($"Verified {games.Count} offline game entries.");

static void Require(bool result, string message)
{
    if (!result)
        throw new InvalidOperationException(message);
}
