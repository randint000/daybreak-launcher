using System;
using System.Linq;
using Daybreak;

string[] expected = """
    Mancala|Dots and Boxes|Yacht Dice|Four-in-a-Row|Hit and Blow|Nine Men's Morris|Hex|Checkers|
    Hare and Hounds|Gomoku|Dominoes|Chinese Checkers|Ludo|Backgammon|Renegade|Chess|Shogi|Mini Shogi|
    Hanafuda|Riichi Mahjong|Last Card|Blackjack|Texas Hold'em|President|Sevens|Speed|Matching|War|
    Takoyaki|Pig's Tail|Golf|Billiards|Bowling|Darts|Carrom|Toy Tennis|Toy Soccer|Toy Curling|Toy Boxing|
    Toy Baseball|Air Hockey|Slot Cars|Fishing|Battle Tanks|Team Tanks|Shooting Gallery|6-Ball Puzzle|
    Sliding Puzzle|Mahjong Solitaire|Klondike Solitaire|Spider Solitaire|Piano
    """.ReplaceLineEndings("").Split('|');

var games = GameCatalog.Games;
Assert(games.Select(game => game.Title).Order().SequenceEqual(expected.Order()),
    "Cover every title from the Nintendo checklist once, including the bonus piano.");
Assert(games.Single(game => game.Category == GameCategory.Bonus).Title == "Piano", "Classify the bonus piano.");
Assert(games.All(game => game.Category != GameCategory.Installed && !string.IsNullOrWhiteSpace(game.Publisher) &&
    !string.IsNullOrWhiteSpace(game.Description)), "Include a category, provider and description for each entry.");
Assert(games.All(game => IsHttps(game.Website) && IsOptionalHttps(game.DesktopPage) && IsOptionalHttps(game.LocalPlayPage)),
    "Use HTTPS for every provider URL.");
Assert(games.Single(game => game.Title == "Chess") is { DesktopPage: not null, Website: "https://www.pychess.org/" },
    "Keep both browser chess and the official desktop release available.");
Assert(games.Single(game => game.Title == "Checkers") is { DesktopPage: not null, LocalPlayPage: not null },
    "Keep desktop and same-screen checkers options available.");
Assert(games.Single(game => game.Title == "Last Card").SameRules == false &&
    games.Single(game => game.Title == "6-Ball Puzzle").SameRules == false, "Label ruleset substitutions.");

Console.WriteLine($"Verified {games.Count - 1} game entries and the bonus piano.");

static bool IsHttps(string url) =>
    Uri.TryCreate(url, UriKind.Absolute, out Uri? address) && address.Scheme == Uri.UriSchemeHttps;

static bool IsOptionalHttps(string? url) => url is null || IsHttps(url);

static void Assert(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException(description);
}
