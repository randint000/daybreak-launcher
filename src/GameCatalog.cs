using System;
using System.Collections.Generic;
using System.IO;

namespace Daybreak;

internal enum GameCategory { Board, Cards, Sports, Arcade, Puzzles, Installed }
internal enum GameKind { Executable, LocalPage, CardService }

internal sealed record CatalogGame(string Title, GameCategory Category, string Publisher, string Description,
    string Package, string Entry, GameKind Kind = GameKind.LocalPage, string Route = "");

internal static class GameCatalog
{
    internal static IReadOnlyList<CatalogGame> Games { get; } =
    [
        new("Chess", GameCategory.Board, "JFXChess", "Play classic chess on one computer or challenge Stockfish.",
            "jfxchess", "jfxchess.exe", GameKind.Executable),
        Board("Checkers", "checkers", "Play a friend on one screen or play against the computer."),
        new("Super Video Golf", GameCategory.Sports, "fallahn", "Play retro 3D golf with computer opponents, local multiplayer, or LAN.",
            "super-video-golf", "golf.exe", GameKind.Executable),

        Board("Mancala", "mancala", "Sow, capture, and collect seeds in the Kalah ruleset."),
        Board("Dots and Boxes", "dots-and-boxes", "Connect dots to complete more boxes than your opponent."),
        Board("Four-in-a-Row", "connect-four", "Drop discs into the grid and connect four."),
        Board("Nine Men's Morris", "morris", "Build mills and remove your opponent’s pieces."),
        Board("Hex", "hex", "Connect your two edges of the board."),
        Board("Gomoku", "gomoku", "Be the first to connect five stones in a row."),
        Board("Reversi", "reversi", "Surround opposing pieces to flip them to your colour."),
        Board("Battleships", "battleships", "Locate the other fleet before your opponent finds yours."),
        new("Backgammon", GameCategory.Board, "TrainGames", "Race to bear off, with a doubling cube and local or computer opponents.",
            "train", "games/racehome/index.html"),
        new("Five Dice", GameCategory.Board, "TrainGames", "Roll, keep dice, and choose the best category on your scorecard.",
            "train", "games/five-dice/v2/index.html"),

        Card("Blackjack", "", "Play classic twenty-one using virtual chips."),
        Card("Texas Hold’em", "holdem", "Play a Texas Hold’em table with computer opponents."),
        Card("Crazy Eights", "crazyeights", "Match suits or ranks and use eights to change the suit."),
        Card("President", "daifugo", "Play the Japanese Daifugō version of the classic shedding game."),
        Card("Sevens", "sevens", "Open each suit with a seven and build the rows outward."),
        Card("Speed", "speed", "Race the computer to get rid of your cards."),
        Card("War", "war", "Play the classic game where the highest card wins each battle."),
        Card("Pig’s Tail", "pigtail", "Turn over cards from the circle and try to avoid claiming the pile."),
        Card("Hearts", "hearts", "Pass cards, avoid hearts, or try to shoot the moon."),
        Card("Spades", "spades", "Bid on tricks and follow through with spades as trump."),
        Card("Gin Rummy", "ginrummy", "Build sets and runs while keeping your deadwood low."),
        Card("Go Fish", "gofish", "Ask the other players for ranks to complete books."),
        new("Hanafuda", GameCategory.Cards, "C-W-Z", "Play Koi-Koi against the computer with Japanese flower cards.",
            "hanafuda", "index.html"),

        Puzzle("Hit and Blow", "code-breaker", "Deduce the hidden code using matches and position clues."),
        Puzzle("Matching", "memory", "Find matching pairs among the face-down cards."),
        Puzzle("Sliding Puzzle", "slide-15", "Slide numbered tiles into order."),
        Puzzle("Klondike Solitaire", "klondike", "Build all four foundations from ace to king."),
        Puzzle("Spider Solitaire", "spider", "Build complete runs and clear the tableau."),
        Puzzle("FreeCell", "freecell", "Solve the deal using four temporary spaces."),
        new("Mahjong Solitaire", GameCategory.Puzzles, "tcottrill", "Clear the board by matching exposed tiles in four layouts.",
            "mymahjong", "index.html"),

        Arcade("Bowling", GameCategory.Sports, "bowling", "Aim, add spin, and bowl ten full frames."),
        Arcade("Air Hockey", GameCategory.Sports, "air-hockey", "Defend your half of the table and shoot past the computer."),
        Arcade("Penalty Shootout", GameCategory.Sports, "penalty-kick", "Take shots and save penalties in a five-round shootout."),
        Arcade("Paddle Duel", GameCategory.Arcade, "paddle-duel", "Play a quick paddle match against a friend or the computer."),
        Arcade("Breakout", GameCategory.Arcade, "breakout", "Bounce the ball off your paddle to clear the bricks."),
        Arcade("Block Drop", GameCategory.Arcade, "block-drop", "Rotate falling blocks and fill lines before the stack reaches the top."),
    ];

    internal static string PackageDirectory(CatalogGame game) =>
        Path.Combine(AppContext.BaseDirectory, "Games", game.Package);

    internal static string EntryPath(CatalogGame game) => Path.Combine(PackageDirectory(game), game.Entry);

    private static CatalogGame Board(string title, string folder, string description) =>
        new(title, GameCategory.Board, "wavde", description, "wavde", $"{folder}/index.html");

    private static CatalogGame Puzzle(string title, string folder, string description) =>
        new(title, GameCategory.Puzzles, "wavde", description, "wavde", $"{folder}/index.html");

    private static CatalogGame Card(string title, string route, string description) =>
        new(title, GameCategory.Cards, "Yuta Yoshinaga", description, "trumpcards", "trumpcards.exe",
            GameKind.CardService, route);

    private static CatalogGame Arcade(string title, GameCategory category, string folder, string description) =>
        new(title, category, "mashukui", description, "arcade", $"{folder}/index.html");
}
