using System;
using System.IO;
using System.Linq;
using Daybreak;

var games = GameCatalog.Games;
Require(games.Select(game => game.Title).SequenceEqual(["Chess", "Checkers", "Super Video Golf", "Blackjack", "Mini Golf"]),
    "The offline catalog contains Chess, Checkers, Super Video Golf, Blackjack, and Mini Golf.");
Require(games.All(game => GameCatalog.EntryPath(game).StartsWith(
    Path.Combine(AppContext.BaseDirectory, "Games") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)),
    "Each entry resolves inside the included Games folder.");
Require(games.All(game => Path.GetExtension(game.Entry) ==
    (game.Kind == GameKind.LocalPage ? ".html" : ".exe")), "Launch types match packaged files.");
Require(games.Single(game => game.Title == "Super Video Golf").Kind == GameKind.Executable, "Golf runs from its local copy.");
Require(games.Single(game => game.Title == "Chess").Kind == GameKind.Executable, "Chess runs from its local copy.");
Require(games.Single(game => game.Title == "Mini Golf") is { Kind: GameKind.Executable, Package: "little-skies" },
    "Mini Golf launches the native Little Skies build.");

if (args.SingleOrDefault(arg => arg != "--lan") is { } package)
{
    foreach (var game in games)
        Require(File.Exists(Path.Combine(package, "Games", game.Package, game.Entry)), $"Package contains {game.Title}.");
    var packaged = Directory.EnumerateDirectories(Path.Combine(package, "Games")).Select(Path.GetFileName);
    Require(packaged.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(games.Select(game => game.Package)),
        "The package contains exactly the five catalog games.");
    Require(!File.Exists(Path.Combine(package, "Games", "wavde", "index.html")),
        "Checkers is packaged without the upstream game collection.");
    string miniGolf = Path.Combine(package, "Games", "little-skies");
    Require(File.Exists(Path.Combine(miniGolf, "LICENSE")) &&
        File.Exists(Path.Combine(miniGolf, "notices", "Fredoka-OFL.txt")) &&
        File.Exists(Path.Combine(miniGolf, "notices", "Nunito-OFL.txt")),
        "Little Skies includes the game license and both font notices.");
    Require(File.Exists(Path.Combine(package, "WebView2Runtime", "msedgewebview2.exe")), "Package contains the offline game runtime.");
    string calculator = Path.Combine(package, "Tools", "calculator");
    Require(new[] { "index.html", "style.css", "calculator.mjs", "engine.mjs" }
        .All(file => File.Exists(Path.Combine(calculator, file))), "Package contains the offline scientific calculator.");
}
Console.WriteLine($"Verified {games.Count} offline game entries.");

if (args.Contains("--lan"))
    await LanChecks.RunAsync();

static void Require(bool result, string message)
{
    if (!result)
        throw new InvalidOperationException(message);
}
