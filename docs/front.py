"""Repeat Redoubt's macOS front benchmark with a per-process deadline."""

import argparse
import csv
import json
import math
import re
import subprocess
import sys
from pathlib import Path


WINDOW = (2880, 1800)
# Objective and simulation tick after the 55-frame warmup.
SCENES = {"Beaumont-Hamel": ("A", 582), "Pozières": ("C", 569)}
EFFECTS = ("nichts", "vegetation", "boden", "schatten", "ssao", "aa")
TIMES = ("fps", "median", "p95", "p99", "step95", "cpu", "renderCpu", "gpu")
FIELD = ("fieldX", "fieldY", "fieldWidth", "fieldHeight", "fieldGpu", "fieldCpu")
CANVAS = ("normal", "neu", "statisch", "leer")
COUNTERS = ("callbacks", "mainCpu", "drawCpu", "canvasCalls", "worldCalls")
BATCHES = ("recordUs", "renderUs", "first", "clip", "material", "light", "polygon",
           "command", "texture", "blend", "other", "adjacent")


def canvas_profile(lines, images, empty):
    """Sum all passes per measured frame, excluding menu, warmup and shutdown."""
    starts = [int(line.split()[1]) for line in lines if line.startswith("CANVAS_START ")]
    if len(starts) != 1:
        raise ValueError("Keine eindeutige Startmarke für Canvas")
    frames = set()
    totals = [0] * len(BATCHES)
    for line in lines:
        if not line.startswith("CANVAS_RD "):
            continue
        frame, *values = map(int, line.split()[1:])
        if starts[0] < frame <= starts[0] + images:
            if len(values) != len(totals) or min(values) < 0:
                raise ValueError("Ungültige Canvas-Zähler im Renderer")
            frames.add(frame)
            totals = [a + b for a, b in zip(totals, values)]
    if len(frames) != (0 if empty else images):
        raise ValueError("Unvollständige Canvas-Messung im Renderer")
    return {key: value / images for key, value in zip(BATCHES, totals)}


def measure(app, name, size, windowed, omit, limit, capped=False, pan=False,
            canvas=None, native=False, options=(), full_frame=False, rate=None):
    command = [str(app), "--fullscreen"]
    if capped or rate:
        command.extend(["--max-fps", str(rate or 60)])
    command.extend(["--", "--benchmark", "--front", "--vergleich"])
    if rate:
        command.append("--spielrate")
    if pan:
        command.append("--kamerafahrt")
    if full_frame:
        command.append("--vollbild-3d")
    if windowed:
        command.extend(["--macbook", "--kompakt"])
    if name == "Pozières":
        command.append("--pozieres")
    if omit != "nichts":
        command.append(f"--ohne={omit}")
    if canvas:
        command.append(f"--canvas={canvas}")
    if native:
        command.append("--canvas-profile")
    command.extend(options)
    try:
        run = subprocess.run(command, capture_output=True, text=True, timeout=limit)
    except subprocess.TimeoutExpired as error:
        # Also covers a stalled Metal startup before the first C# callback.
        raise ValueError(f"Keine vollständige Bildausgabe nach {limit} s, "
                         "Testprozess beendet.") from error
    # A timeout during the final capture can leave earlier measurements
    # in the buffered output. Reject these regardless of the exit status.
    output = run.stderr + "\n" + run.stdout
    if run.returncode or "ERROR:" in output or "Fronttest nach " in output:
        raise ValueError(f"Export meldet Fehler (Exitcode {run.returncode})\n{output}")
    lines = run.stdout.splitlines()
    for line in lines:
        if line.startswith("ANZEIGE WIEDERHOLUNG "):
            print(line, file=sys.stderr, flush=True)
    front = [line for line in lines if line.startswith("FRONT ")]
    data = [line for line in lines if line.startswith("FRONTDATEN ")]
    if len(front) != 1 or len(data) != 1:
        raise ValueError("Keine eindeutige FRONT-Messung")
    row = json.loads(data[0].split(" ", 1)[1])
    if (row["width"], row["height"]) != size or not front[0].startswith(f"FRONT {name} {size},"):
        raise ValueError(f"Falsche Bildgröße, erwartet {size}. Erhalten {front[0]}")
    if (row["map"] != name or (row["zone"], row["start"]) != SCENES[name] or row["force"] != 46
            or row["zoom"] != 10 or row["images"] != 8*(rate or 60) or row["fixedClock"] is not True
            or row["tick"] - row["start"] != 32 or row["omit"] != omit
            or row.get("pan", False) is not pan or not 0 < row["visible"] <= row["force"]):
        raise ValueError(f"Abweichende Testszene in {front[0]}")
    if (not all(math.isfinite(row[key]) and row[key] > 0 for key in TIMES)
            or not row["median"] <= row["p95"] <= row["p99"]):
        raise ValueError(f"Unvollständige Zeitmessung in {front[0]}")
    if rate and abs(row["fps"]-rate) > .02*rate:
        raise ValueError(f"Ziel {rate} FPS verfehlt. Erhalten {front[0]}")
    # Earlier official exports had only the window and no field counters.
    if any(key in row for key in FIELD):
        x, y, w, h, gpu, cpu = (row[key] for key in FIELD)
        if full_frame or canvas or options:
            if any(row[key] for key in FIELD):
                raise ValueError("Unerwarteter 3D-Ausschnitt im Vollbildvergleich")
        elif not (0 <= x and 0 <= y and 0 < w <= size[0]-x and 0 < h <= size[1]-y
                  and (w, h) != size and 0 < gpu < row["gpu"] and 0 < cpu < row["renderCpu"]):
            raise ValueError("Unvollständige Messung von Spielfeld und Fenster")
    if canvas:
        data = row.get("canvas") or {}
        if (data.get("mode") != canvas or any(not math.isfinite(data[k]) or data[k] < 0 for k in COUNTERS)
                or data["mainCpu"] <= 0 or data["worldCalls"] <= 0
                or (data["canvasCalls"] == 0) != (canvas == "leer")
                or (data["callbacks"] == 0) != (canvas in ("statisch", "leer"))):
            raise ValueError("Abweichende Canvas-Messung")
        row.update(data)
        if native:
            row.update(canvas_profile(lines, row["images"], canvas == "leer"))
    elif row.get("canvas"):
        raise ValueError("Unerwartete Canvas-Diagnose im Fronttest")
    if set(options) != set(row.get("options", [])):
        raise ValueError("Renderer-Optionen weichen ab")
    row["cpuMsPerSec"] = row["cpu"] * row["fps"]
    row["gpuMsPerSec"] = row["gpu"] * row["fps"]
    print(front[0], file=sys.stderr, flush=True)
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="Pfad zu Redoubt.app")
    parser.add_argument("--nativ", default="3456x2168", help="Erwartete Vollbildgröße")
    parser.add_argument("--laeufe", type=int, default=3, help="Durchläufe pro Kombination")
    parser.add_argument("--zeitlimit", type=int, default=70, help="Sekunden pro Start")
    parser.add_argument("--profil", action="store_true", help="Effekte einzeln im Vollbild messen")
    rates = parser.add_mutually_exclusive_group()
    rates.add_argument("--60fps", dest="capped", action="store_true", help="Referenz mit 60 FPS")
    rates.add_argument("--spielrate", type=int, choices=(30, 40, 60), help="Acht Spielsekunden mit dieser Bildrate")
    parser.add_argument("--kamerafahrt", action="store_true", help="Zweimal um zwei Felder nach links und rechts schwenken")
    parser.add_argument("--vollbild-3d", action="store_true", help="Das gesamte Fenster als 3D-Referenz rendern")
    parser.add_argument("--canvas", choices=CANVAS, help="Erstellung und Wiederverwendung der Zeichenlisten vergleichen")
    parser.add_argument("--canvas-profile", action="store_true", help="Zusätzliche Canvas-Zähler aus dem Godot-Fork")
    parser.add_argument("--scissor", action="store_true", help="Verdeckte Bereiche im opaken Durchgang aussparen")
    parser.add_argument("--kompakt-ao", action="store_true", help="SSAO Low vor der linearen Filterung mitteln")
    parser.add_argument("--join-outlines", action="store_true", help="Die drei Streifen geglätteter Linien verbinden")
    args = parser.parse_args()
    if args.canvas_profile and not args.canvas:
        parser.error("--canvas-profile benötigt --canvas")
    options = [flag for flag, enabled in (("--scissor", args.scissor), ("--kompakt-ao", args.kompakt_ao),
                                         ("--join-outlines", args.join_outlines)) if enabled]
    if args.laeufe < 1 or args.zeitlimit < 1 or not re.fullmatch(r"[1-9]\d*x[1-9]\d*", args.nativ):
        parser.error("Positive Werte und eine Größe wie 3456x2168 angeben")
    native = tuple(map(int, args.nativ.split("x")))
    app = args.app / "Contents" / "MacOS" / "Redoubt"
    columns = ["run", "map", "width", "height", "zone", "force", "visible", "zoom",
               "start", "tick", "images", "fixedClock", "omit", *TIMES, "capped", "pan", "bytes", "rssMiB", *FIELD,
               "cpuMsPerSec", "gpuMsPerSec", "mInstructionsPerSec", "mCyclesPerSec", "energyMjPerSec"]
    if options:
        columns.append("options")
    if args.canvas:
        columns.extend(("mode", *COUNTERS))
    if args.canvas_profile:
        columns.extend(BATCHES)
    csv_out = csv.DictWriter(sys.stdout, fieldnames=columns,
                             extrasaction="ignore", lineterminator="\n")
    csv_out.writeheader()
    reference = {}
    for number in range(1, args.laeufe + 1):
        for windowed in ([False] if args.profil else [True, False]):
            size = WINDOW if windowed else native
            for omit in (EFFECTS if args.profil else ["nichts"]):
                for name in SCENES:
                    variant = "vollständig" if omit == "nichts" else f"ohne {omit}"
                    print(f"Lauf {number}, {name} {size}, {variant}", file=sys.stderr, flush=True)
                    row = measure(app, name, size, windowed, omit, args.zeitlimit,
                                  args.capped, args.kamerafahrt, args.canvas, args.canvas_profile, options,
                                  args.vollbild_3d, args.spielrate)
                    scene = (row["start"], row["tick"], row["visible"])
                    if reference.setdefault((name, size), scene) != scene:
                        raise ValueError("Start, Ende oder Truppzahl im Bild weichen ab")
                    csv_out.writerow(dict(row, run=number, capped=args.capped or bool(args.spielrate), pan=args.kamerafahrt,
                                          options=" ".join(options)))
                    sys.stdout.flush()


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, TypeError, KeyError) as error:
        sys.exit(f"Fronttest abgebrochen. {error}")
