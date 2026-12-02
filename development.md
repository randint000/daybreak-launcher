# Daybreak development notes

## Working copy

- Workspace on the original machine is `C:\Games\Launcher`.
- `src/Daybreak.csproj` is the Windows WPF app, targeting .NET 10. Run it with `dotnet run --project .\src\Daybreak.csproj`.
- The working copy keeps a runnable `Daybreak.exe` at its root. Rebuild with the publish command in the README, then copy only `publish\Daybreak.exe` to the root. Close the preceding build before replacing the executable.
- The Start menu shortcut targets that root executable. Its implementation is `src/StartMenuShortcut.cs`. Add or refresh it through launcher Settings after moving the executable. Preferences live in `%LOCALAPPDATA%\Daybreak\settings.json`.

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
- `ChessWindow.Opponents.cs` handles the LAN and computer lifetimes. `EngineOpponent.cs` downloads pinned engine binaries, verifies SHA-256 hashes, and speaks UCI on redirected streams. `Position.EngineNotation.cs` generates the UCI move and position strings, including Chess960 rook-file castling rights and Crazyhouse reserves. The engine cache is `%LOCALAPPDATA%\Daybreak\engines`.
- `PieceArt.cs` contains the original vector drawings. `ChessPlayer.xaml` displays each side's clock and reserve.
- Standard and Chess960 draw automatically at threefold repetition and the fifty-move limit. Crazyhouse uses repetition and stalemate and continues through the standard material and fifty-move thresholds.
- Matches last for the lifetime of their game window. Board preferences persist across sessions.

## Checkers and LAN

- `src/Checkers/CheckersMatch.cs` handles English checkers rules. During a multiple jump, its `ContinueFrom` keeps the active player and piece fixed. Crowning ends that turn. Each accepted step increments the network sequence.
- Both games use `src/Lan/LanLobby.xaml` to host or join. `LanPeer.cs` pairs using the game name, protocol version, and six-digit code. Messages are bounded UTF-8 JSON frames over TCP. An idle heartbeat detects a lost connection even when neither player makes a move. Chess uses port 46828 and Checkers uses 46829 by default.
- Guests send moves as requests. The host checks the sequence, turn, and legal moves, then sends the committed move back. For timed chess it also sends both clock values and the result. The guest runs a display countdown and accepts timeouts from the host. Closing an active game disposes its socket.

## Verify

Run the rules regression checks.

```powershell
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release
```

The checks cover the standard opening move tree, checkmate, stalemate, repetition, en passant, every Chess960 start and castling reference positions, Crazyhouse drops, checkers capture chains and crowning, clock behavior, and LAN pairing and framing. Add `-- --engines` to test the downloaded engines against legal moves from all three chess modes. [Stockfish Chess960 reference suite](https://github.com/official-stockfish/Stockfish/blob/sf_19/tests/perft.sh)

Before packaging a new build, launch both games from the library. Verify chess promotion, victory feedback for both sides, chess clocks, and a computer move. Test LAN moves and disconnects in both games using two app instances or two PCs. Loopback testing uses `127.0.0.1`. Inspect both the default and minimum window sizes. Update the README previews when the layout changes, and verify the Start shortcut after replacing the executable.
