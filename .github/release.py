"""Build and smoke-test one native release on a fresh GitHub runner."""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile


MAC = sys.platform == "darwin"
if MAC:
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    from build import finish_mac, verify_mac

WORK = Path("build/release").resolve()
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


def check_runtime(paths):
    # Check what actually shipped, including both halves of a universal app.
    metadata = subprocess.check_output(["curl", "--fail", "--silent", "--show-error", "--retry", "3",
        "https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json"])
    current = json.loads(metadata)["latest-runtime"]
    for path in paths:
        frameworks = json.loads(path.read_text(encoding="utf-8"))["runtimeOptions"]["includedFrameworks"]
        runtime = next(f["version"] for f in frameworks if f["name"] == "Microsoft.NETCore.App")
        if runtime != current:
            raise RuntimeError(f"{path} enthält .NET {runtime}, erwartet {current}")
        print(f"{path.parent.name} · .NET {runtime}")


def test_mac(app, test, success, *args):
    # The sandbox cannot write a log in the runner's checkout. Read stdout.
    result = subprocess.run([app / "Contents/MacOS/Redoubt", "--headless", "--", test, *args],
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=120)
    report = result.stdout.decode("utf-8", errors="replace")
    print(report)
    if result.returncode or success not in report or "ERROR:" in report:
        raise RuntimeError(f"macOS-Prüfung fehlgeschlagen · {test}")


def migration_test():
    # Only seed a fresh, disposable runner. Never replace existing settings.
    if os.getenv("RUNNER_ENVIRONMENT") != "github-hosted":
        return []
    previous = Path.home() / "Library/Application Support/Godot/app_userdata/Redoubt"
    previous.mkdir(parents=True, exist_ok=True)
    with (previous / "ton.cfg").open("x", encoding="utf-8") as settings:
        settings.write("[Master]\npegel=23\n")
    (previous / "nicht-uebernehmen.txt").touch(exist_ok=False)
    return ["--migrationstest"]


def export(editor):
    run("dotnet", "build", "Game/Redoubt.csproj")
    run(editor, "--headless", "--path", "Game", "--import")
    platform = "macOS" if MAC else "Windows"
    output = WORK / ("Redoubt.app" if MAC else "Redoubt/Redoubt.exe")
    output.parent.mkdir(exist_ok=True)
    if MAC:
        with tempfile.TemporaryDirectory(dir=WORK) as tmp:
            debug = Path(tmp) / "Redoubt.app"
            run(editor, "--headless", "--path", "Game", "--export-debug", platform, debug)
            finish_mac(debug)
            verify_mac(debug)
            test_mac(debug, "--netzwerktest", "NETZWERK OK", *migration_test())
    run(editor, "--headless", "--path", "Game", "--export-release", platform, output)
    unpacked = WORK / "unpacked"
    if MAC:
        finish_mac(output)
        archive = WORK / "Redoubt-macOS-Universal.zip"
        run("ditto", "-c", "-k", "--norsrc", "--keepParent", output, archive)
        run("ditto", "-x", "-k", archive, unpacked)
        app = unpacked / "Redoubt.app"
        verify_mac(app)
        check_runtime([app / f"Contents/Resources/data_Redoubt_macos_{arch}/Redoubt.runtimeconfig.json"
                       for arch in ("arm64", "x86_64")])
        test_mac(app, "--pakettest", "PAKETTEST OK")
    else:
        archive = WORK / "Redoubt-Windows-x64.zip"
        shutil.make_archive(str(archive.with_suffix("")), "zip", WORK, "Redoubt")
        shutil.unpack_archive(archive, unpacked)
        game = unpacked / "Redoubt/Redoubt.exe"
        if list(unpacked.rglob("*.dylib")):
            raise RuntimeError("Mac-Bibliothek im Windows-Paket")
        config, = unpacked.rglob("Redoubt.runtimeconfig.json")
        check_runtime([config])
        log = WORK / "pakettest.log"
        run(game, "--headless", "--log-file", log, "--", "--pakettest", cwd=unpacked, timeout=120)
        report = log.read_text(encoding="utf-8")
        if "PAKETTEST OK" not in report or "ERROR:" in report:
            raise RuntimeError(report)
        print(report)

    print(f"{archive.name} · {archive.stat().st_size:,} Bytes", flush=True)


if __name__ == "__main__":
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
    WORK.mkdir(parents=True)
    export(install_godot())
