# Daybreak

Daybreak is a native Windows game launcher with a searchable library of **51 games and a bonus piano**. It brings together independently published board games, cards, sports, arcade games, and puzzles. You can also add any installed Windows game by its executable path.

Download **Daybreak.exe** for 64-bit Windows and open it. [Latest release](../../releases/latest)

![The Daybreak game library with Chess selected](docs/library.jpg)

## Play from the library

Search by name or provider, or filter by category. **Play online** opens the game in your default browser. Each provider controls its own accounts, play modes, and matchmaking. Entries marked **Similar game** use an independent take on the same game or a close alternative.

- **Chess** opens PyChess for Standard, Chess960, and Crazyhouse. Choose **Play with a friend** or **Play with AI** in the lobby. **Desktop download** opens the official Windows PyChess release for offline play after installation. [PyChess online](https://www.pychess.org/) · [PyChess desktop](https://github.com/pychess/pychess/releases/tag/1.2.0)
- **Checkers** opens CardGames.io for English checkers against the computer or at an online table. **Same-screen play** opens Playpager for two people at one computer. **Desktop download** points to CheckerBoard with KingsRow for offline play after installation. [CardGames.io](https://cardgames.io/checkers/) · [Playpager](https://playpager.com/checkers-online/) · [CheckerBoard and KingsRow](https://edgilbert.org/EnglishCheckers/KingsRowEnglish.htm)
- **Super Video Golf** downloads fallahn's free Windows release on first play, then launches the installed copy. CPU opponents, local multiplayer, and LAN are in the game's menus. [Creator's Windows release](https://github.com/fallahn/crogine/releases/tag/golf-v1.9.1)

The [game list and provider credits](docs/game-library.md) show every entry. Daybreak uses Nintendo's collection as a checklist and links directly to independent providers. The launcher download contains Daybreak artwork and code. Super Video Golf downloads from fallahn with all upstream credits and license files intact. [Nintendo's checklist](https://www.nintendo.com/ph/switch/as7t/index.html) · [Super Video Golf credits](https://fallahn.itch.io/super-video-golf)

## Add installed games

Select **+ Add game**, then browse to an `.exe` or paste its full path. You can give it a display name. Find added games using the **Installed** filter. **Remove shortcut** deletes the library entry and keeps the game files.

Under **Settings**, you can add Daybreak to the Windows Start menu and set the library to hide while a Windows game is open.

## Build from source

Build on Windows with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project .\src\Daybreak.csproj
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release
```

Publish a single Windows x64 executable with its runtime bundled.

```powershell
dotnet publish .\src\Daybreak.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o .\publish
```

See [development.md](development.md) for how to update and verify the catalog.
