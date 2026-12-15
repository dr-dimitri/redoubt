"""Run serially on macOS, rotating device order between repetitions."""
import json
from pathlib import Path
import subprocess
import sys

app, out = map(Path, sys.argv[1:])
out.mkdir(parents=True, exist_ok=True)
subprocess.run(["codesign", "--verify", "--deep", "--strict", app], check=True)
command = ["sandbox-exec", "-p", "(version 1)(allow default)(deny network*)",
           str(app / "Contents/MacOS/Redoubt"), "--", "--benchmark", "--macbook",
           "--kompakt", "--front", "--vergleich"]
devices = ["aus", "cpu", "gpu"]
for scene, flags, repeats in [
        ("Beaumont", ["--referenz"], 3), ("Pozieres", ["--pozieres", "--referenz"], 3),
        ("Serre", ["--serre", "--referenz"], 1), ("Serre-frei", ["--serre", "--frei"], 1),
        ("Beaumont-live", [], 1), ("Pozieres-live", ["--pozieres"], 1)]:
    baseline = None
    for run in range(repeats):
        for device in devices[run:] + devices[:run]:
            log = out / f"{scene}-{run+1}-{device}.log"
            if not log.exists() or "FRONTDATEN " not in log.read_text():
                with log.open("w") as f:
                    subprocess.run([*command, *flags, "--ki="+device], timeout=100, check=True,
                                   stdout=f, stderr=subprocess.STDOUT)
            row = json.loads(log.read_text().split("FRONTDATEN ")[1].splitlines()[0])
            assert row["Actual"] == {"aus": "Klassisch", "cpu": "CPU", "gpu": "GPU (Metal)"}[device]
            assert (row["width"], row["height"], row["zoom"], row["images"]) == (2880, 1800, 10, 480)
            assert bool(row["calls"]) == (device != "aus" and scene != "Serre")
            assert (row["dispatches"] == row["calls"] and row["metal"] > 0) if (
                device == "gpu" and scene != "Serre") else not row["dispatches"]
            if "--referenz" in flags:
                state = [row[k] for k in ("zone", "force", "active", "visible", "start", "tick")]
                if baseline is None:
                    baseline = state
                assert baseline == state
            print(log.stem, row["median"], row["p95"], row["p99"], row["calls"], flush=True)
