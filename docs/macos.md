# Daybreak for macOS

Use Daybreak 0.10.1 or newer on macOS 13 or later. The arm64 ZIP is for Apple Silicon and the x64 ZIP is for Intel. Extract the ZIP in Finder and move **Daybreak.app** into Applications. Replace the 0.10.0 app if its icon bounced in the Dock without opening a window. The bundled games and calculator run offline with the included runtimes.

- **Library** includes Chess with Stockfish 18, Checkers, Mini Golf, and Blackjack. Use **+ Add application** to add a macOS `.app` you already have.
- **Tools** opens the scientific calculator in its own window. **SHIFT** selects the function printed above a key. **S↔D** switches between exact fractions and decimals. **DEG/RAD** changes angle units.
- This preview uses ad hoc signing. If macOS cannot verify the developer, you can approve the GitHub download in **System Settings → Privacy & Security → Open Anyway** after trying to open it. [Apple’s guide to opening apps](https://support.apple.com/en-us/102445)
- Super Video Golf and the Friends LAN chat and in-game overlay are currently available in the Windows edition.

## Build from source

Build on macOS or Linux with Python 3.12 or newer and JDK 21. On Linux, provide [apple-codesign](https://github.com/indygreg/apple-platform-rs) as `rcodesign`. Signing is ad hoc by default.

1. Prepare the five Windows game payload directories with `scripts/Build-Offline.ps1`. The Mac build reuses the Checkers and Blackjack files, the JFXChess JAR, and the Little Skies license notices.
2. Prepare the pinned [Little Skies source](https://github.com/helder/little-skies/tree/c140ae87c0f16982b1de8d9043a699f2c705fed5). Run `npm ci` and `npx helder build --target web` in it.
3. Prepare the [JFXChess 26.12.0 source](https://github.com/asdfjkl/jfxchess/tree/v26.12.0). The packager compiles its engine lookup class with a bundled-engine path for macOS. It keeps a copy of the modified source next to the JAR.
4. Put the architecture’s [Electron 45.6.1 ZIP](https://github.com/electron/electron/releases/tag/v45.6.1), [Temurin 21.0.13.1+2 macOS JRE](https://github.com/adoptium/temurin21-binaries/releases/tag/jdk-21.0.13.1%2B2), and [Stockfish 18 macOS tarball](https://github.com/official-stockfish/Stockfish/releases/tag/sf_18) into one input directory. The filenames and expected SHA-256 values are in the build script.

```sh
python3 scripts/Build-MacOS.py --arch arm64 \
  --inputs /build/downloads --games /build/windows/Games \
  --little-skies /build/little-skies --chess-source /build/jfxchess \
  --output /build/releases
```

Repeat with `--arch x64` for Intel. On a Mac, smoke-test launching each bundled game, switching between the Library and Tools, and adding a local `.app` shortcut. Verify the release with networking disabled.
