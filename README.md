# Daybreak

Daybreak is a native Windows game launcher with **Chess**, **Checkers**, and **Super Video Golf**. Play against the computer, share a computer with a friend, or connect computers over LAN. You can also add installed Windows games by executable path.

Download **Daybreak-Offline-win-x64.zip** for 64-bit Windows and extract it to play with both chess engines offline. Keep the `engines` folder beside `Daybreak.exe`. The standalone `Daybreak.exe` is also available and downloads a missing engine on first use. [Latest release](../../releases/latest)

![Daybreak game library with Super Video Golf selected](docs/library.jpg)

## Chess

1. Open `Daybreak.exe` and select **Chess → Play**. An untimed Standard game opens with White to move.
2. Select a piece and its destination, or drag the piece to the destination. The move list and board update after each legal move.
3. Choose **New game** to change the mode, opponent, or clock. Set the minutes per side and the seconds added after each move. White's clock starts when the game begins, and the active clock switches automatically after each completed move.

![Daybreak Chess during a timed LAN game](docs/chess.png)

### Game modes

| Mode | How it plays |
| --- | --- |
| **Standard** | Classic setup with legal move enforcement, castling, en passant, promotion, checkmate, and draws. |
| **Chess960** | Starts from a random position among the 960 valid setups. Select the king and then the rook to castle, or choose the king's final square when it has no ordinary move there. The game shows the starting position number. |
| **Crazyhouse** | Captured pieces change sides and go into your reserve. On your turn, select a reserve piece and drop it on a legal empty square. A captured promoted piece returns to the reserve as a pawn. |

Read more about [Chess960](https://www.chess.com/terms/chess960) and [Crazyhouse](https://support.chess.com/en/articles/8614995-what-is-crazyhouse).

### Computer opponent

In **New game**, choose **Stockfish**, pick a side, and set the rating from **100 to 3000** in steps of 100. **3000** runs the engine at full strength with a longer search. Standard and Chess960 use official Stockfish 19. Crazyhouse uses Fairy-Stockfish 14. The low and variant ratings are approximate. [Stockfish 19](https://github.com/official-stockfish/Stockfish/releases/tag/sf_19) · [Fairy-Stockfish 14](https://github.com/fairy-stockfish/Fairy-Stockfish/releases/tag/fairy_sf_14)

Pieces slide to their new squares. A win shows the winner and the reason, with white or black confetti for the winning side. Motion follows Windows animation preferences.

## Checkers

Select **Checkers → Play** for English checkers with red and ivory pieces. Red moves first. Captures are mandatory, and a piece must keep jumping as long as it can. A piece is crowned when it reaches the far row. The player who runs out of legal moves loses. [World Checkers/Draughts Federation rules](https://wcdf.net/rules/rules_of_checkers_english.pdf)

To play alone, choose **Easy**, **Normal**, or **Hard**, then select **Play computer**. You play Red.

![Daybreak Checkers in a match against the computer](docs/checkers.png)

## Super Video Golf

Select **Super Video Golf → Play**. On first play, Daybreak downloads fallahn’s free Windows 1.9.1 release directly from its official GitHub page. After setup, Daybreak launches the local copy. Use the game's own menus for CPU opponents, hot-seat play, and LAN. [Official Windows release](https://github.com/fallahn/crogine/releases/tag/golf-v1.9.1) · [Creator’s release announcement](https://fallahn.itch.io/super-video-golf/devlog/436438/super-video-golf-is-coming-to-steam)

Super Video Golf is made by **fallahn**. Its code uses the zlib license. The original installation keeps `assets/license.md` and all upstream credits. Most artwork and audio use CC BY-NC-SA 4.0, with exceptions marked by their own notices. Daybreak distributes the launcher integration and fetches the game from the creator. [Game credits and code license](https://fallahn.itch.io/super-video-golf) · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)

## Add installed games

Select **+ Add game** in the library, then **Browse** to an `.exe` or paste its full path. Optionally enter a display name. Select the new entry and click **Play**. **Remove shortcut** removes the library entry and keeps the installed game files.

## Chess and Checkers over LAN

1. Connect both computers to the same local network and open the same game in Daybreak.
2. In Chess, choose **New game → Host LAN**, configure the variant and clock, and select **Host game**. In Checkers, choose **Host LAN**. Select **Start hosting** and share the host IPv4 address, port, and six-digit code.
3. On the other computer, choose **Join LAN**, enter those details, and connect. The host plays White in Chess and Red in Checkers.

The default ports are **46828** for Chess and **46829** for Checkers. If Windows Firewall prompts on the host, allow Daybreak on the private network you are using.

### Settings

- **In Chess**, show or hide coordinates, legal move markers, and last-move highlighting. Flip the board yourself or have it turn toward the next player after each move. Timed games can be paused and resumed.
- **In the launcher**, choose whether to hide the library while a game is open. Select **Settings → Add shortcut** to add Daybreak to your Windows Start menu. Refresh the shortcut after moving the executable.

Chess uses the classic green-and-cream palette with original piece drawings. Preferences are saved in `%LOCALAPPDATA%\Daybreak\settings.json`.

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
