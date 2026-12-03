#!/usr/bin/env python3
"""Build the Daybreak .app ZIP on macOS or Linux with rcodesign."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import plistlib
import shutil
import stat
import struct
import subprocess
import sys
import tarfile
import tempfile
from zipfile import ZIP_DEFLATED, ZIP_STORED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parent.parent
ELECTRON = "45.6.1"
RELEASE_INPUTS = {
    "arm64": {
        "electron": (f"electron-v{ELECTRON}-darwin-arm64.zip", "dc75a922132e76691ab5fbbbd35c57faf0f584752ceb047cdb1cd207b3711eec"),
        "java": ("OpenJDK21U-jre_aarch64_mac_hotspot_21.0.13.1_2.tar.gz", "848feb1906c7de79de4f8391636042193fbd46eff86e26299506c4656f62c260"),
        "stockfish": ("stockfish-macos-m1-apple-silicon.tar", "4d77c4aa3ad9bd1ea8111f2ac5a4620fe7ebf998d6893bf828d49ccd579c8cb0"),
    },
    "x64": {
        "electron": (f"electron-v{ELECTRON}-darwin-x64.zip", "038b5d278513e9044f99d6848cb6fbe1fdf86665fc6ac620e4f08e8956130352"),
        "java": ("OpenJDK21U-jre_x64_mac_hotspot_21.0.13.1_2.tar.gz", "10cee6ba4cd83fd4613a3f0bb3ef9dddd68c68d5f3ccfcc7e456707c9e1eafe0"),
        "stockfish": ("stockfish-macos-x86-64.tar", "e7d7a2bca13915419d41ac6cb8cedb123dd2ba1c39a22c574df7a2aa3f526592"),
    },
}
JAVA_CLASS = "org/asdfjkl/jfxchess/gui/Model_JFXChess"


def verified(path, digest):
    with path.open("rb") as source:
        if hashlib.file_digest(source, "sha256").hexdigest() != digest:
            raise ValueError(f"{path.name} failed SHA-256 verification")
    return path


def unpack_electron(archive_path, folder):
    with ZipFile(archive_path) as archive:
        for member in archive.infolist():
            source = PurePosixPath(member.filename)
            if source.is_absolute() or ".." in source.parts:
                raise ValueError(f"Unexpected archive member {member.filename}")
            destination = folder.joinpath(*source.parts)
            mode = member.external_attr >> 16
            if member.is_dir():
                destination.mkdir(parents=True, exist_ok=True)
            else:
                destination.parent.mkdir(parents=True, exist_ok=True)
                if stat.S_ISLNK(mode):
                    destination.symlink_to(archive.read(member).decode())
                else:
                    with archive.open(member) as reader, destination.open("wb") as writer:
                        shutil.copyfileobj(reader, writer)
                    destination.chmod(mode & 0o777 or 0o644)


def patch_chess(jar_path, java_sources, javac, destination, scratch):
    source = (java_sources / "src/main/java" / f"{JAVA_CLASS}.java").read_text(encoding="utf-8")
    # Upstream searches for bundled engines on Windows and Linux. Accept the launcher-supplied
    # native engine on macOS before making those platform-specific checks.
    for method in ("getStockfishPath", "getBotEnginePath"):
        marker = f"private String {method}() {{"
        if source.count(marker) != 1:
            raise ValueError(f"Could not find the pinned JFXChess method {method}")
        source = source.replace(marker, marker + """
        String enginePath = System.getProperty("daybreak.stockfish");
        if (enginePath != null) return enginePath;""")
    java_file = scratch / "Model_JFXChess.java"
    java_file.write_text(source, encoding="utf-8")
    with ZipFile(jar_path) as original:
        major = int.from_bytes(original.read(f"{JAVA_CLASS}.class")[6:8], "big")
        classes = scratch / "classes"
        subprocess.run([javac, "--release", str(major - 44), "-encoding", "UTF-8", "-classpath", jar_path,
                        "-d", classes, java_file], check=True)
        replacements = {file.relative_to(classes).as_posix(): file for file in classes.rglob("*.class")}
        with ZipFile(destination / "jfxchess.jar", "w", ZIP_DEFLATED, compresslevel=1) as patched:
            for member in original.infolist():
                if member.filename not in replacements:
                    with original.open(member) as reader, patched.open(member.filename, "w") as writer:
                        shutil.copyfileobj(reader, writer)
            for name, file in replacements.items():
                patched.write(file, name)
    shutil.copy2(java_file, destination / "Model_JFXChess.java")


def pack_bundle(bundle, output):
    with ZipFile(output, "x", ZIP_DEFLATED, compresslevel=1) as archive:
        def add(item):
            name = item.relative_to(bundle.parent).as_posix()
            if item.is_symlink():
                member = ZipInfo(name)
                member.create_system = 3
                member.external_attr = (stat.S_IFLNK | 0o777) << 16
                archive.writestr(member, os.readlink(item), ZIP_STORED)
            elif item.is_dir():
                for child in sorted(item.iterdir()):
                    add(child)
            else:
                archive.write(item, name)
        add(bundle)
        archive.write(ROOT / "docs/macos.md", "Read me.md")
        archive.write(ROOT / "docs/game-library.md", "Game Credits.md")


def build(args):
    downloads = {kind: verified(args.inputs / name, digest)
                 for kind, (name, digest) in RELEASE_INPUTS[args.arch].items()}
    version = json.loads((ROOT / "macos/package.json").read_text())["version"]
    with tempfile.TemporaryDirectory(prefix="daybreak-macos-") as initial:
        scratch = Path(initial)
        unpack_electron(downloads["electron"], scratch)
        bundle = scratch / "Daybreak.app"
        (scratch / "Electron.app").rename(bundle)
        contents = bundle / "Contents"
        info_file = contents / "Info.plist"
        info = plistlib.loads(info_file.read_bytes())
        info.update(CFBundleName="Daybreak", CFBundleDisplayName="Daybreak",
                    CFBundleIdentifier="app.daybreak.launcher", CFBundleShortVersionString=version,
                    CFBundleVersion=version, LSApplicationCategoryType="public.app-category.games")
        resources = contents / "Resources"
        artwork = (ROOT / "src/Assets/Daybreak.ico").read_bytes()
        _, _, count = struct.unpack_from("<HHH", artwork)
        for index in range(count):
            width, height, _, _, _, _, size, offset = struct.unpack_from("<BBBBHHII", artwork, 6 + index * 16)
            png = artwork[offset:offset + size]
            if width == height == 0 and png.startswith(b"\x89PNG"):
                (resources / "daybreak.icns").write_bytes(
                    struct.pack(">4sI4sI", b"icns", size + 16, b"ic08", size + 8) + png)
                info["CFBundleIconFile"] = "daybreak.icns"
                break
        info_file.write_bytes(plistlib.dumps(info))
        for helper in (contents / "Frameworks").glob("Electron Helper*.app"):
            metadata = helper / "Contents/Info.plist"
            helper_info = plistlib.loads(metadata.read_bytes())
            executable, = (helper / "Contents/MacOS").iterdir()
            variant = helper.stem.removeprefix("Electron Helper").strip(" ()").lower()
            helper_info["CFBundleExecutable"] = executable.name
            helper_info["CFBundleIdentifier"] = "app.daybreak.launcher.helper" + (f".{variant}" if variant else "")
            metadata.write_bytes(plistlib.dumps(helper_info))
        (resources / "default_app.asar").unlink(missing_ok=True)
        app = resources / "app"
        shutil.copytree(ROOT / "macos", app)
        shutil.copytree(ROOT / "shared/calculator", app / "calculator")
        notices = app / "notices"
        notices.mkdir()
        for name in ("LICENSE", "LICENSES.chromium.html"):
            if (scratch / name).is_file():
                shutil.copy2(scratch / name, notices / name)

        games = app / "games"
        shutil.copytree(args.games / "wavde", games / "checkers")
        shutil.copytree(args.games / "blackjack", games / "blackjack")
        mini = games / "mini-golf"
        shutil.copytree(args.little_skies / "bin/web", mini)
        shutil.copy2(args.little_skies / "LICENSE", mini / "LICENSE")
        shutil.copytree(args.games / "little-skies/notices", mini / "notices")

        chess = games / "chess"
        chess.mkdir()
        patch_chess(args.games / "jfxchess/app/jfxchess-jar-with-dependencies.jar", args.chess_source, args.javac, chess, scratch)
        shutil.copy2(args.games / "jfxchess/LICENSE.TXT", chess / "LICENSE.TXT")
        java_folder = scratch / "java"
        with tarfile.open(downloads["java"]) as archive:
            archive.extractall(java_folder, filter="data")
        (next(java_folder.glob("*/Contents/Home"))).rename(chess / "runtime")
        engine_folder = chess / "engine"
        engine_folder.mkdir()
        with tarfile.open(downloads["stockfish"]) as archive:
            binary, = (member for member in archive.getmembers() if member.isfile() and
                       PurePosixPath(member.name).name.startswith("stockfish-macos-"))
            copying, = (member for member in archive.getmembers() if PurePosixPath(member.name).name == "Copying.txt")
            for member, name in ((binary, "stockfish"), (copying, "Copying.txt")):
                with archive.extractfile(member) as source, (engine_folder / name).open("wb") as target:
                    shutil.copyfileobj(source, target)
            (engine_folder / "stockfish").chmod(0o755)

        if sys.platform == "darwin":
            subprocess.run(["codesign", "--force", "--deep", "--sign", "-", bundle], check=True)
            subprocess.run(["codesign", "--verify", "--deep", "--strict", bundle], check=True)
        else:
            subprocess.run([args.rcodesign, "sign", bundle], check=True)
        args.output.mkdir(parents=True, exist_ok=True)
        output = args.output / f"Daybreak-{version}-macOS-{args.arch}.zip"
        pack_bundle(bundle, output)
        with ZipFile(output) as archive:
            damaged = archive.testzip()
            if damaged:
                raise ValueError(f"Corrupt output entry: {damaged}")
        print(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arch", required=True, choices=RELEASE_INPUTS)
    for name in ("inputs", "games", "little-skies", "chess-source", "output"):
        parser.add_argument("--" + name, required=True, type=Path)
    parser.add_argument("--javac", default="javac")
    parser.add_argument("--rcodesign", default="rcodesign")
    build(parser.parse_args())
