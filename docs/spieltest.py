"""Export local playtests as CSV, keeping automated games separate."""

import argparse
import csv
import json
import sys
from pathlib import Path


def summarize(report):
    rate = report["TicksPerSecond"]
    player = report["Player"]
    captures = report["Captures"]
    points = {}
    if rate <= 0 or player not in {"Blue", "Gold"} or len(report["Points"]) != 3:
        raise ValueError("Ungültige Spielparameter")
    if any(c["Trench"] not in {"A", "B", "C"} or c["Owner"] not in {"Blue", "Gold"}
           or c["Owner"] == c["Previous"] for c in captures):
        raise ValueError("Ungültiger Besitzwechsel")
    first_own = next((c["Tick"] for c in captures if c["Owner"] == player), None)
    if report["FirstCapture"] != (captures[0]["Tick"] if captures else None) or (
        report["FirstOwnCapture"] != first_own
        or report["Takeovers"] != sum(c["Previous"] is not None for c in captures)
    ):
        raise ValueError("Zeit oder Zahl der Eroberungen stimmt nicht")

    # A capture on a whole second already counts for the new owner.
    for zone in report["Points"]:
        name = zone["Trench"]
        owner = None
        previous = 0
        scores = [0, 0]
        for change in captures:
            if change["Trench"] != name:
                continue
            tick = change["Tick"]
            if owner != change["Previous"] or not previous < tick <= report["Tick"]:
                raise ValueError(f"Widersprüchliche Besitzfolge in {name}")
            if owner is not None:
                scores[owner != player] += (tick - 1) // rate - (previous - 1) // rate
            previous, owner = tick, change["Owner"]
        if owner is not None:
            scores[owner != player] += report["Tick"] // rate - (previous - 1) // rate
        if scores != [zone["Own"], zone["Rival"]]:
            raise ValueError(f"Punktestand in {name} weicht von der Besitzfolge ab")
        points[name] = f"{scores[0]} zu {scores[1]}"
    if set(points) != {"A", "B", "C"}:
        raise ValueError("Unvollständige Grabenwertung")

    def seconds(tick):
        return "" if tick is None else tick / rate

    actions = [item["Action"] for item in report["Inputs"]]
    return [
        report["Map"], report["Player"], report["Difficulty"], report["Seed"],
        report["InitialLevel"], report["FinalLevel"], report["Result"],
        seconds(report["Tick"]), seconds(report["FirstCapture"]), seconds(first_own),
        report["Takeovers"], points["A"], points["B"], points["C"],
        len(actions) - actions.count("F2"), actions.count("F2"), actions.count("0"),
        actions.count("J"),
    ]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ordner", type=Path)
    parser.add_argument("--abnahme", action="store_true", help="Nur automatisierte Partien")
    args = parser.parse_args()
    writer = csv.writer(sys.stdout)
    writer.writerow([
        "Datei", "Quelle", "Ort", "Seite", "Gegner", "Startwert", "Vorgabe Start",
        "Vorgabe Ende", "Ergebnis", "Dauer s", "Erste Einnahme s", "Erste eigene s",
        "Besitzwechsel", "A", "B", "C", "Eingriffe", "F2", "0", "J",
    ])
    count = 0
    for path in sorted(args.ordner.glob("Graben-*.json")):
        try:
            report = json.loads(path.read_text(encoding="utf-8"))
            if report["Scripted"] != args.abnahme:
                continue
            source = "Abnahme" if args.abnahme else "Interaktiv"
            writer.writerow([path.name, source, *summarize(report)])
            count += 1
        except (ValueError, KeyError, TypeError, OSError) as exc:
            parser.error(f"{path.name} – {exc}")
    if not count:
        parser.error("Keine passenden Protokolle im Ordner")


if __name__ == "__main__":
    main()
