# Daybreak

Daybreak is a native Windows game launcher with a small library and offline games. Its first game is local two-player chess. Both players share one board and take turns on the same computer.

Download `Daybreak.exe` for 64-bit Windows from the [latest release](../../releases/latest).

![Daybreak game library with Chess selected](docs/library.jpg)

## Play

1. Open `Daybreak.exe` and select **Chess → Play**. An untimed Standard game opens with White to move.
2. Select a piece and its destination, or drag the piece to the destination. The move list and board update after each legal move.
3. Choose **New game** to change the mode or turn on a chess clock. Set the minutes per side and the seconds added after each move. White's clock starts when the game begins, and the active clock switches automatically after each completed move.

![Daybreak Chess during a timed local game](docs/chess.png)

### Game modes

| Mode | How it plays |
| --- | --- |
| **Standard** | Classic setup with legal move enforcement, castling, en passant, promotion, checkmate, and draws. |
| **Chess960** | Starts from a random position among the 960 valid setups. To castle, select the king and then the rook you want to castle with. The game shows the starting position number. |
| **Crazyhouse** | Captured pieces change sides and go into your reserve. On your turn, select a reserve piece and drop it on a legal empty square. A captured promoted piece returns to the reserve as a pawn. |

Read more about [Chess960](https://www.chess.com/terms/chess960) and [Crazyhouse](https://support.chess.com/en/articles/8614995-what-is-crazyhouse).

### Settings

- **In Chess**, show or hide coordinates, legal move markers, and last-move highlighting. Flip the board yourself or have it turn toward the next player after each move. Timed games can be paused and resumed.
- **In the launcher**, choose whether to hide the library while a game is open. Select **Settings → Add shortcut** to add Daybreak to your Windows Start menu. Refresh the shortcut after moving the executable.

The board uses the classic green-and-cream palette with original piece drawings. Games run locally. Preferences are saved in `%LOCALAPPDATA%\Daybreak\settings.json`.

## Build from source

Build on Windows with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project .\src\Daybreak.csproj
```

Publish a single Windows x64 executable with its runtime bundled.

```powershell
dotnet publish .\src\Daybreak.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o .\publish
```

Project layout, extension points, and verification steps are in [development.md](development.md).
