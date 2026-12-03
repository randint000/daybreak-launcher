using System;
using System.IO;
using System.Linq;
using Daybreak;

var games = GameCatalog.Games;
Require(games.Count >= 30, "The offline collection contains at least 30 titles.");
Require(games.Select(game => game.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count() == games.Count,
    "Each title appears once.");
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
    Require(File.Exists(Path.Combine(args[0], "Games", "trumpcards", "public", "index.html")),
        "Package contains the built card game interface.");
    Require(File.Exists(Path.Combine(args[0], "WebView2Runtime", "msedgewebview2.exe")), "Package contains the offline game runtime.");
}
Console.WriteLine($"Verified {games.Count} offline game entries.");

static void Require(bool result, string message)
{
    if (!result)
        throw new InvalidOperationException(message);
}
