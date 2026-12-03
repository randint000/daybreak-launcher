# Daybreak development notes

Daybreak is a Windows WPF app targeting .NET 10. The offline release is one ZIP with `Daybreak.exe`, `Games`, `WebView2Runtime`, and the upstream notices. The user-added executable list and preferences live in `%LOCALAPPDATA%\Daybreak`.

## Catalog and launch paths

- `src/GameCatalog.cs` maps each title to a path under `Games`. Catalog entries open a packaged EXE, an embedded local game page, or an existing local card game server.
- `src/OfflineGameWindow.cs` maps local game files to a per-package origin. Card games start the original `trumpcards.exe` server on a dynamically assigned loopback port, open in English, and stop the server when the game window closes. The embedded game window blocks external navigation and requests.
- `src/ExternalGames.cs` validates and saves user-added Windows shortcuts. Its separate process launch preserves the executable's working directory. Settings can add or refresh a Windows Start menu shortcut.

## Build the offline download

Prepare an input folder with the Git repositories at the pinned revisions in `scripts/Build-Offline.ps1`. Clone under the names below. The links and licenses are in [the game credits](docs/game-library.md).

| Input | Contents |
| --- | --- |
| `wavde`, `arcade`, `board`, `hanafuda`, `mymahjong` | wavde/games, mashukui/web-games, davidlifschitz/online-board-games, C-W-Z/hanafuda, and tcottrill/myMahjong respectively |
| `jfx-source` and `jfxchess_windows.zip` | JFXChess v26.12.0 source and Windows ZIP |
| `svg-1.9.1-win64.zip` | fallahn’s Windows Super Video Golf 1.9.1 ZIP |
| `trumpcards_3.80.0_windows_amd64.zip` and `trumpcards-release-source` | go_trumpcards release and the matching source checkout. In its `frontend` folder, run `bun install --frozen-lockfile` then `bun x vite build` to create `public/index.html` and the assets. |
| `fixed/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64` | Extract the official Microsoft x64 CAB with `expand.exe`. |

```powershell
.\scripts\Build-Offline.ps1 -Inputs C:\build\daybreak-inputs -Output .\offline-build
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release -- .\offline-build
```

Check the packaged launcher on a Windows 11 x64 machine. Launch from the ZIP’s extracted folder and exercise native, local-page and loopback games. Test the embedded game window’s external request block and verify that closing a card game closes its process. Check the EXE import and Start menu shortcut from the packaged build. Zip the complete output directory. Preserve upstream credits and make the matching source for redistributed copyleft components available with the release.
