"""Gemeinsame Bereinigung und lokaler macOS-Export."""

import os
from pathlib import Path
import plistlib
import shutil
import subprocess
import sys


ROOT = Path(__file__).resolve().parent


def remove_output(path):
    # Auch ein verlinkter übergeordneter Ordner darf das Löschziel nicht umlenken.
    if path.resolve() != path:
        raise ValueError(f"Verlinktes Build-Ziel: {path}")
    if path.is_dir():
        shutil.rmtree(path)
    else:
        path.unlink(missing_ok=True)


def clean_game(configuration):
    for project in (ROOT / "Core", ROOT / "Inference", ROOT / "Game/.godot/mono/temp"):
        for folder in ("bin", "obj"):
            remove_output(project / folder / configuration)
    remove_output(ROOT / "Inference/obj/native" / configuration)


def build_checks():
    for project in ("Checks", "Core"):
        for folder in ("bin", "obj"):
            remove_output(ROOT / project / folder / "Release")
    subprocess.run(["dotnet", "build", "-c", "Release", "Checks"], cwd=ROOT, check=True)


def build_debug():
    clean_game("Debug")
    subprocess.run(["dotnet", "build", "Game/Redoubt.csproj"], cwd=ROOT, check=True)


def finish_mac(app):
    # macOS handles the one-time transfer at container creation. Do not grant
    # the game access to the old directory or migrate logs and test files.
    manifest = app / "Contents/Resources/container-migration.plist"
    files = ("somme", "uebungsheft", "zugvorlagen", "ton", "ki")
    manifest.write_bytes(plistlib.dumps({"Move": [
        "${ApplicationSupport}/Godot/app_userdata/Redoubt/" + name + ".cfg" for name in files
    ]}))
    subprocess.run(["codesign", "--force", "--sign", "-", "--options", "runtime",
                    "--entitlements", ROOT / "Game/Redoubt.entitlements.plist", app], check=True)


def verify_mac(app):
    subprocess.run(["codesign", "--verify", "--all-architectures", "--deep", "--strict", app], check=True)
    expected = {"com.apple.security." + key: True for key in (
        "app-sandbox", "network.client", "network.server", "cs.allow-jit", "cs.disable-library-validation"
    )}
    for arch in ("arm64", "x86_64"):
        data = app / f"Contents/Resources/data_Redoubt_macos_{arch}"
        result = subprocess.run(["codesign", "--display", "--arch", arch, "--verbose=2",
                                 "--entitlements", "-", "--xml", app], check=True, capture_output=True)
        if plistlib.loads(result.stdout) != expected or b"runtime)" not in result.stderr:
            raise RuntimeError(f"Unerwartete Rechte oder fehlende Hardened Runtime auf {arch}")
        if (data / "createdump").exists():
            raise RuntimeError("Nicht benötigtes Diagnoseprogramm im Export")
        for binary in (app / "Contents/MacOS/Redoubt", data / "libRedoubtMetal.dylib", data / "libcoreclr.dylib"):
            subprocess.run(["lipo", binary, "-verify_arch", arch], check=True)


def export_mac():
    editor = os.environ.get("GODOT", "godot")
    output = ROOT / "build/Redoubt.app"
    clean_game("ExportRelease")
    remove_output(ROOT / "Game/.godot/exported")
    remove_output(output)
    output.parent.mkdir(exist_ok=True)
    subprocess.run([editor, "--headless", "--path", ROOT / "Game",
                    "--export-release", "macOS", output], check=True)
    finish_mac(output)
    verify_mac(output)


if __name__ == "__main__":
    if sys.argv[1:] == ["checks"]:
        build_checks()
    elif sys.argv[1:] == ["debug"]:
        build_debug()
    elif sys.argv[1:] == ["macos"] and sys.platform == "darwin":
        export_mac()
    else:
        sys.exit("Aufruf: python3 build.py checks | debug | macos")
