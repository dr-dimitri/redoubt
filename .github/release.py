"""Build and smoke-test one native release on a fresh GitHub runner."""

import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile

from build import ROOT, build_debug, clean_export, remove_output


MAC = sys.platform == "darwin"
WORK = ROOT / "build/release"
GODOT_URL = "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_"


def run(*args, **kwargs):
    subprocess.run(args, check=True, **kwargs)


def download(name, expected):
    path = WORK / name
    run("curl", "--fail", "--location", "--silent", "--show-error", "--retry", "3",
        "--output", path, GODOT_URL + name)
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    if digest.hexdigest() != expected:
        raise RuntimeError(f"SHA-256 stimmt nicht für {name}")
    return path


def install_godot():
    if MAC:
        archive = download("macos.x86_64.zip", "f3f4ef15a630ca09ab8fb10d33aa962e157e7a0db3b4ee4ed3131322905ea635")
        run("ditto", "-x", "-k", archive, WORK)
        editor = WORK / "Godot_mono.app/Contents/MacOS/Godot"
        data = Path.home() / "Library/Application Support"
        template = "macos.zip"
    else:
        archive = download("win64.zip", "b541d52f0da14d4e568d1bea2a60f3d3d35fd3598d9ccf18c831ba5b276dadf6")
        with zipfile.ZipFile(archive) as package:
            package.extractall(WORK)
        editor, = WORK.glob("Godot*/*_console.exe")
        data = Path(os.environ["APPDATA"])
        template = "windows_release_x86_64.exe"

    templates = download("export_templates.tpz", "f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd")
    target = data / "Godot/export_templates/4.8.stable.mono"
    target.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(templates) as package:
        with package.open("templates/" + template) as source, (target / template).open("wb") as dest:
            shutil.copyfileobj(source, dest)
    return editor


def export(editor):
    platform = "macOS" if MAC else "Windows"
    bundle = WORK / ("Redoubt.app" if MAC else "Redoubt")
    archive = WORK / ("Redoubt-macOS-Universal.zip" if MAC else "Redoubt-Windows-x64.zip")
    unpacked = WORK / "unpacked"
    log = WORK / "pakettest.log"
    build_debug()
    clean_export()
    for path in (bundle, archive, unpacked / bundle.name, log):
        remove_output(path)

    run(editor, "--headless", "--path", "Game", "--import")
    output = bundle if MAC else bundle / "Redoubt.exe"
    output.parent.mkdir(exist_ok=True)
    run(editor, "--headless", "--path", "Game", "--export-release", platform, output)
    if MAC:
        run("ditto", "-c", "-k", "--norsrc", "--keepParent", output, archive)
        run("ditto", "-x", "-k", archive, unpacked)
        app = unpacked / "Redoubt.app"
        run("codesign", "--verify", "--deep", "--strict", app)
        game = app / "Contents/MacOS/Redoubt"
        for arch in ("arm64", "x86_64"):
            data = app / f"Contents/Resources/data_Redoubt_macos_{arch}"
            for binary in (game, data / "libRedoubtMetal.dylib", data / "libcoreclr.dylib"):
                run("lipo", binary, "-verify_arch", arch)
    else:
        shutil.make_archive(str(archive.with_suffix("")), "zip", WORK, "Redoubt")
        shutil.unpack_archive(archive, unpacked)
        game = unpacked / "Redoubt/Redoubt.exe"
        if list((unpacked / bundle.name).rglob("*.dylib")):
            raise RuntimeError("Mac-Bibliothek im Windows-Paket")

    print(f"{archive.name} · {archive.stat().st_size:,} Bytes", flush=True)
    run(game, "--headless", "--log-file", log, "--", "--pakettest", cwd=unpacked, timeout=120)
    report = log.read_text(encoding="utf-8")
    if "PAKETTEST OK" not in report or "ERROR:" in report:
        raise RuntimeError(report)
    if not MAC:
        # The Windows GUI executable doesn't write to the runner's console.
        print(report)


if __name__ == "__main__":
    os.chdir(ROOT)
    if sys.platform not in ("darwin", "win32"):
        sys.exit("Der Export benötigt macOS oder Windows.")
    if os.getenv("GITHUB_REF_TYPE") == "tag":
        tag = os.environ["GITHUB_REF_NAME"]
        presets = Path("Game/export_presets.cfg").read_text(encoding="utf-8")
        version = tag.removeprefix("v")
        for key in ("short_version", "version", "file_version", "product_version"):
            expected = version + (".0" if key in ("file_version", "product_version") else "")
            if f'application/{key}="{expected}"' not in presets:
                sys.exit(f"Tag {tag} passt nicht zu application/{key}.")
    WORK.mkdir(parents=True, exist_ok=True)
    export(install_godot())
