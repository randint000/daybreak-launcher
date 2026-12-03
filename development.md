# Daybreak development notes

Daybreak is a Windows WPF launcher targeting .NET 10. The portable Windows 11 x64 release includes `Daybreak.exe`, `Games`, `WebView2Runtime`, and the upstream license notices. Launcher preferences and user-added executable shortcuts live in `%LOCALAPPDATA%\Daybreak`.

## Game launch

- `src/GameCatalog.cs` is the five-game catalog. Chess, Super Video Golf, and Little Skies launch their packaged executables with the game directory as the working directory.
- `src/OfflineGameWindow.cs` loads Checkers and Blackjack inside Daybreak using a per-game virtual host backed by local files. The game window blocks external requests and navigation.
- `src/ExternalGames.cs` validates and saves the user's own Windows shortcuts. The launcher can create or refresh a Start menu shortcut from Settings.

## Friends overlay and LAN chat

The Friends overlay is a separate topmost WPF window. Its Windows keyboard hook runs on its own message loop and handles the configured chord only while Daybreak, a launched game, or its child window has focus. The same chord or **Esc** returns focus to play. Test a native game such as Little Skies and a game whose window runs in a child process, such as JFXChess, with **Hide the library while a game is open** enabled. Check a WebView game and confirm that Shift+Tab still works in another app.

LAN chat uses IPv4 UDP discovery on port 40957 and a TCP room on a port assigned by Windows. A host can share the displayed address for direct joins. Test discover, join, chat, save a friend, and host disconnect from two devices on the same network. Use Private network access if Windows asks for firewall permission. Saved friends and the local nickname live in `settings.json`. Room chat stays in memory for the session and is intended for trusted local networks.

## Calculator and Mac edition

`shared/calculator/` contains the offline keypad, expression parser, and local history. Windows uses its bundled WebView2 runtime and the Mac edition uses Electron. Run `node --test checks/calculator.test.mjs` before packaging. Open **Tools** in the launcher and check that the calculator opens and remembers its history after reopening.

The [macOS build notes](docs/macos.md) list the required inputs and the Mac features. Mac launcher files live in `macos/`.

## Build the offline download

Prepare an input folder with the files below. See [the game credits](docs/game-library.md) for upstream links and licensing.

| Input | Contents |
| --- | --- |
| `wavde` | wavde/games source checkout at the commit pinned in `scripts/Build-Offline.ps1`. The script packages only Checkers and its shared assets. |
| `jfx-source` and `jfxchess_windows.zip` | JFXChess v26.12.0 source and Windows ZIP. |
| `svg-1.9.1-win64.zip` | fallahn’s Windows Super Video Golf 1.9.1 ZIP. |
| `The-Green-Room-v0.1.4.zip` | The Green Room v0.1.4 release. The script checks its published SHA-256. |
| `mini-golf-build/dist` | Build the pinned Little Skies source using `scripts/Build-MiniGolf.ps1` with Node.js 24 or newer. The script uses the upstream Windows build target. |
| `fixed/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64` | Extract the official Microsoft x64 CAB with `expand.exe`. |

```powershell
.\scripts\Build-MiniGolf.ps1 -Source C:\build\daybreak-inputs\little-skies -Output C:\build\daybreak-inputs\mini-golf-build
.\scripts\Build-Offline.ps1 -Inputs C:\build\daybreak-inputs -Output .\offline-build
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release -- .\offline-build
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release -- --lan
```

Launch all five games on a Windows 11 x64 machine. Try a round of Blackjack and start a Mini Golf course with network access blocked. Verify the Start menu shortcut and user-added EXE shortcuts. Zip the complete output directory and attach the corresponding source archive to the GitHub release.
