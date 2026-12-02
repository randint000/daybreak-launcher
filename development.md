# Daybreak development notes

## Working copy

- The original Windows workspace is `C:\Games\Launcher`. The WPF launcher targets .NET 10 in `src/Daybreak.csproj`. Run it with `dotnet run --project .\src\Daybreak.csproj`.
- The working copy keeps a runnable `Daybreak.exe` at its root. Publish using the command in the README, close the current launcher, then copy `publish\Daybreak.exe` to the root. The Windows Start menu shortcut targets that executable. Add or refresh it through Settings after moving the executable.
- Preferences are in `%LOCALAPPDATA%\Daybreak\settings.json`. Installed-game shortcuts are in `%LOCALAPPDATA%\Daybreak\games.json`. `ExternalGames.cs` validates executable paths and saves them. `MainWindow.xaml.cs` launches each local executable from its own directory.

## Catalog

- `src/GameCatalog.cs` holds the game title, category, provider, direct HTTPS URL, and description. The checklist is [Nintendo's collection](https://www.nintendo.com/ph/switch/as7t/index.html). `docs/game-library.md` lists the current destinations and their providers.
- Check that each URL reaches a playable game or that publisher's launcher. Record alternate rules as `SameRules: false` so players see **Similar game**. Record any steps needed to reach the correct variant. Keep games on the provider's own site, store, or release page.
- `src/GameLibrary.cs` connects catalog and installed entries to the WPF interface. Category icons are Daybreak artwork. `MainWindow.xaml.cs` owns filtering and starts browser games using Windows' default HTTPS handler. Chess and Checkers offer official desktop downloads as an additional choice. The browser providers own their engines, save data, and online play.
- Super Video Golf is the managed download. `src/Golf/SuperVideoGolf.cs` pins fallahn's free Windows ZIP by size and SHA-256. It installs to `%LOCALAPPDATA%\Daybreak\Games\SuperVideoGolf` and requires the original license file. Update the URL, size, and SHA-256 together when moving to another upstream release. [Creator's release](https://github.com/fallahn/crogine/releases/tag/golf-v1.9.1)

## Verify and publish

```powershell
dotnet run --project .\checks\Daybreak.Checks.csproj -c Release
```

The checks cover the complete roster, provider metadata, HTTPS URLs, bonus classification, and Chess and Checkers options. Before release, follow the catalog URLs, smoke test browser handoff, and launch the native golf executable. Verify combined search and filters, the empty state, an installed shortcut, and the Start menu shortcut. Use the Windows x64 single-file publish command in the README to produce the release executable.
