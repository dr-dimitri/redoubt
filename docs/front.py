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
SCENES = {"Beaumont-Hamel": ("B", 582), "Pozières": ("C", 569)}
EFFECTS = ("nichts", "vegetation", "boden", "schatten", "ssao", "aa")
TIMES = ("fps", "median", "p95", "p99", "step95", "cpu", "renderCpu", "gpu")


def measure(app, name, size, windowed, omit, limit, capped=False, pan=False):
    command = [str(app), "--fullscreen"]
    if capped:
        command.extend(["--max-fps", "60"])
    command.extend(["--", "--benchmark", "--front", "--vergleich"])
    if pan:
        command.append("--kamerafahrt")
    if windowed:
        command.extend(["--macbook", "--kompakt"])
    if name == "Pozières":
        command.append("--pozieres")
    if omit != "nichts":
        command.append(f"--ohne={omit}")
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
        raise ValueError("Keine eindeutige FRONT-Messung mit 480 Bildern")
    row = json.loads(data[0].split(" ", 1)[1])
    if (row["width"], row["height"]) != size or not front[0].startswith(f"FRONT {name} {size},"):
        raise ValueError(f"Falsche Bildgröße, erwartet {size}. Erhalten {front[0]}")
    if (row["map"] != name or (row["zone"], row["start"]) != SCENES[name] or row["force"] != 46
            or row["zoom"] != 10 or row["images"] != 480 or row["fixedClock"] is not True
            or row["tick"] - row["start"] != 32 or row["omit"] != omit
            or row.get("pan", False) is not pan or not 0 < row["visible"] <= row["force"]):
        raise ValueError(f"Abweichende Testszene in {front[0]}")
    if (not all(math.isfinite(row[key]) and row[key] > 0 for key in TIMES)
            or not row["median"] <= row["p95"] <= row["p99"]):
        raise ValueError(f"Unvollständige Zeitmessung in {front[0]}")
    print(front[0], file=sys.stderr, flush=True)
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path, help="Pfad zu Redoubt.app")
    parser.add_argument("--nativ", default="3456x2168", help="Erwartete Vollbildgröße")
    parser.add_argument("--laeufe", type=int, default=3, help="Durchläufe pro Kombination")
    parser.add_argument("--zeitlimit", type=int, default=70, help="Sekunden pro Start")
    parser.add_argument("--profil", action="store_true", help="Effekte einzeln im Vollbild messen")
    parser.add_argument("--60fps", dest="capped", action="store_true", help="Wie im aktiven Spiel auf 60 FPS begrenzen")
    parser.add_argument("--kamerafahrt", action="store_true", help="Zweimal um zwei Felder nach links und rechts schwenken")
    args = parser.parse_args()
    if args.laeufe < 1 or args.zeitlimit < 1 or not re.fullmatch(r"[1-9]\d*x[1-9]\d*", args.nativ):
        parser.error("Positive Werte und eine Größe wie 3456x2168 angeben")
    native = tuple(map(int, args.nativ.split("x")))
    app = args.app / "Contents" / "MacOS" / "Redoubt"
    columns = ["run", "map", "width", "height", "zone", "force", "visible", "zoom",
               "start", "tick", "images", "fixedClock", "omit", *TIMES, "capped", "pan", "bytes"]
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
                                  args.capped, args.kamerafahrt)
                    scene = (row["start"], row["tick"], row["visible"])
                    if reference.setdefault((name, size), scene) != scene:
                        raise ValueError("Start, Ende oder Truppzahl im Bild weichen ab")
                    csv_out.writerow(dict(row, run=number, capped=args.capped, pan=args.kamerafahrt))
                    sys.stdout.flush()


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, TypeError, KeyError) as error:
        sys.exit(f"Fronttest abgebrochen. {error}")
