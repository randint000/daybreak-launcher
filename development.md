# Daybreak development notes

## Working copy

- Workspace on the original machine is `C:\Games\Launcher`.
- `src/Daybreak.csproj` is the Windows WPF app, targeting .NET 10. Run it with `dotnet run --project .\src\Daybreak.csproj`.
- The working copy keeps a runnable `Daybreak.exe` at its root. Rebuild with the publish command in the README, then copy only `publish\Daybreak.exe` to the root. Close the preceding build before replacing the executable.
- The Start menu shortcut targets that root executable. Its implementation is `src/StartMenuShortcut.cs`. Add or refresh it through launcher Settings after moving the executable. Preferences live in `%LOCALAPPDATA%\Daybreak\settings.json`.
- User-added executables are stored in `%LOCALAPPDATA%\Daybreak\games.json`. `ExternalGames.cs` validates and saves executable paths. `MainWindow.xaml.cs` starts the executable from its own directory.

## Adding a game

1. Create a WPF `Window` for the game under its own folder in `src/`. Give it an independent game model so rules can be verified without opening the UI.
2. Add a `GameEntry` to `GameLibrary.Entries` in `src/GameLibrary.cs`. Supply the title, category, description, artwork, and the window factory.
3. The library displays the new entry automatically. The launcher opens one running window per entry and activates that window on subsequent clicks. The launcher's hide preference applies across the library.
4. Add the game to the README and test launching it from the library.

Shared button, panel, and field styles are in `src/Theme.xaml`. Both windows use `src/WindowControls.xaml` for the caption buttons. The launcher hero image lives in `src/Assets/Daybreak.png`.

## Chess

- `Position.cs` represents the board, castling rights, en passant, and Crazyhouse reserves. Squares run from `a1 = 0` to `h8 = 63`. Each legal move produces a new position. Keep Chess960 castling's king destination and rook origin together because the two pieces can swap squares or one can stay in place.
- `Match.cs` owns the active position, result, notation, repetition counts, and the optional clock. It uses monotonic elapsed time. The mover's time is charged before a move can commit, the increment goes to that mover, and the next side's clock starts as part of the same turn transition.
- `ChessWindow.xaml.cs` maps visual squares to the rules model, manages selection and promotion, and redraws the board. The friendly rook always identifies a Chess960 castle. The UI also marks the king destination when it is unambiguous. A Crazyhouse drop has no board origin. Only the model decides whether a move is legal.
- `ChessWindow.Effects.cs` animates committed moves and shows terminal results. Castling animates the moving king and rook independently. Result confetti uses the winner's color and respects Windows reduced motion.
- `ChessWindow.Opponents.cs` handles the LAN and computer lifetimes. `EngineOpponent.cs` checks the portable `engines` directory, then the local engine cache, and downloads a missing binary if needed. It verifies SHA-256 hashes and sends the starting position and move history to the engine over UCI. At 3000 it disables strength limiting, sets Skill Level 20, and uses a longer search. The local cache is `%LOCALAPPDATA%\Daybreak\engines`.
- The offline release puts the upstream `stockfish-19.exe` and `fairy-stockfish-14.exe` next to the app under `engines/`, along with their notices and licenses. Publish the matching engine source archive with the offline bundle.
- `PieceArt.cs` contains the original vector drawings. `ChessPlayer.xaml` displays each side's clock and reserve.
- Standard and Chess960 draw automatically at threefold repetition and the fifty-move limit. Crazyhouse uses repetition and stalemate and continues through the standard material and fifty-move thresholds.
- Matches last for the lifetime of their game window. Board preferences persist across sessions.

## Checkers and LAN

- `src/Checkers/CheckersMatch.cs` handles English checkers rules. During a multiple jump, its `ContinueFrom` keeps the active player and piece fixed. Crowning ends that turn. Each accepted step increments the network sequence.
- `CheckersComputer.cs` chooses a random legal move at Easy and uses progressively deeper time-bounded searches at Normal and Hard. Search uses a copy of the match and follows capture chains without changing the active player prematurely.
- The games use `src/Lan/LanLobby.xaml` to host or join. `LanPeer.cs` pairs using the game name, protocol version, and six-digit code. Messages are bounded UTF-8 JSON frames over TCP. An idle heartbeat detects a lost connection even when neither player makes a move. Chess uses port 46828 and Checkers uses 46829 by default.
- Guests send moves as requests. The host checks the sequence, turn, and legal moves, then sends the committed move back. For timed chess it also sends both clock values and the result. The guest runs a display countdown and accepts timeouts from the host. Closing an active game disposes its socket.

## Super Video Golf

- `src/Golf/SuperVideoGolf.cs` pins fallahn’s **free Windows 1.9.1** ZIP by URL, size, and SHA-256. It extracts to a temporary location, then moves the complete original release under `%LOCALAPPDATA%\Daybreak\Games\SuperVideoGolf`. The launcher runs `golf.exe` from its own game directory.
- Keep the official URL, the original credits and license files, and the hash together when updating the integration. Daybreak package builds download golf on demand from the author. Gameplay and networking use the original Super Video Golf executable. [Author’s release](https://github.com/fallahn/crogine/releases/tag/golf-v1.9.1)

## Verify

Run the rules regression checks.

```powershell
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release
```

The checks cover standard move trees, Chess960 castling, Crazyhouse drops, checkers AI and capture chains, clocks, and LAN pairing and framing. Add `-- --engines` to test the real engines, including a forced mate using full-strength Stockfish and move history. [Stockfish Chess960 reference suite](https://github.com/official-stockfish/Stockfish/blob/sf_19/tests/perft.sh)

Before packaging a build, launch all games from the library and verify an executable shortcut using a known local test program. Check chess promotion, victory feedback, clocks, a computer move, and Checkers AI. Check that Super Video Golf installs with the upstream license and launches in Windows. Verify Daybreak LAN host, guest, and disconnect flows using two app instances or PCs. Loopback testing uses `127.0.0.1`. Inspect the default and minimum window sizes and verify the Start shortcut after replacing the executable.
