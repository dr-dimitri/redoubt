"""Gemeinsame Bereinigung und lokaler macOS-Export."""

import os
from pathlib import Path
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


def export_mac():
    editor = os.environ.get("GODOT", "godot")
    output = ROOT / "build/Redoubt.app"
    clean_game("ExportRelease")
    remove_output(ROOT / "Game/.godot/exported")
    remove_output(output)
    output.parent.mkdir(exist_ok=True)
    subprocess.run([editor, "--headless", "--path", ROOT / "Game",
                    "--export-release", "macOS", output], check=True)
    subprocess.run(["codesign", "--verify", "--deep", "--strict", output], check=True)


if __name__ == "__main__":
    if sys.argv[1:] == ["checks"]:
        build_checks()
    elif sys.argv[1:] == ["debug"]:
        build_debug()
    elif sys.argv[1:] == ["macos"] and sys.platform == "darwin":
        export_mac()
    else:
        sys.exit("Aufruf: python3 build.py checks | debug | macos")
