# Daybreak development notes

Daybreak is a Windows WPF launcher targeting .NET 10. The portable Windows 11 x64 release includes `Daybreak.exe`, `Games`, `WebView2Runtime`, and the upstream license notices. Launcher preferences and user-added executable shortcuts live in `%LOCALAPPDATA%\Daybreak`.

## Game launch

- `src/GameCatalog.cs` is the five-game catalog. Chess and Super Video Golf launch their packaged executables with the game directory as the working directory.
- `src/OfflineGameWindow.cs` loads Checkers, Blackjack, and Mini Golf inside Daybreak using a per-game virtual host backed by local files. The game window blocks external requests and navigation.
- `src/ExternalGames.cs` validates and saves the user's own Windows shortcuts. The launcher can create or refresh a Start menu shortcut from Settings.

## Build the offline download

Prepare an input folder with the files below. See [the game credits](docs/game-library.md) for upstream links and licensing.

| Input | Contents |
| --- | --- |
| `wavde` | wavde/games source checkout at the commit pinned in `scripts/Build-Offline.ps1`. The script packages only Checkers and its shared assets. |
| `jfx-source` and `jfxchess_windows.zip` | JFXChess v26.12.0 source and Windows ZIP. |
| `svg-1.9.1-win64.zip` | fallahn’s Windows Super Video Golf 1.9.1 ZIP. |
| `The-Green-Room-v0.1.4.zip` | The Green Room v0.1.4 release. The script checks its published SHA-256. |
| `mini-golf-build/dist` | Build the pinned Mini Golf Mania campaign using `scripts/Build-MiniGolf.ps1` with Node.js and Bun installed. The entry loads the upstream gameplay route directly. |
| `fixed/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64` | Extract the official Microsoft x64 CAB with `expand.exe`. |

```powershell
.\scripts\Build-MiniGolf.ps1 -Source C:\build\daybreak-inputs\mini-golf-mania -Output C:\build\daybreak-inputs\mini-golf-build
.\scripts\Build-Offline.ps1 -Inputs C:\build\daybreak-inputs -Output .\offline-build
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release -- .\offline-build
```

Launch all five games on a Windows 11 x64 machine. Try a round of Blackjack and start a Mini Golf course with network access blocked. Verify the Start menu shortcut and user-added EXE shortcuts. Zip the complete output directory and attach the corresponding source archive to the GitHub release.
