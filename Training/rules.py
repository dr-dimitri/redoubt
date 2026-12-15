"""Reproduce the paired comparison of classical planners from --regelvergleich."""
import argparse
from collections import defaultdict
import csv
from itertools import product
import json
from pathlib import Path

from evaluate import PROFILES, interval, measures, samples


def paired(rows, start):
    """Keep the original ordering and reject missing, duplicate or swapped fixtures."""
    seeds = [start + n//2*20 + n%2 for n in range(100)]
    flags = (False, True)
    schedule = product(seeds, flags, ("Beaumont-Hamel", "Pozières"), PROFILES, ("Blue", "Gold"), flags, flags)
    fields = ("Seed", "TrenchVictory", "Name", "Profile", "Side", "Delegated", "Revised")
    for row, expected in zip(rows, schedule, strict=True):
        if (tuple(row[k] for k in fields) != expected or
                row["Outcome"] not in ("Sieg", "Niederlage", "Unentschieden")):
            raise ValueError(f"Abweichende Partie für {expected}")
        if not row["Revised"]:
            previous = row
        else:
            if row["Delegated"] and not row["TrenchVictory"] and row != dict(previous, Revised=True):
                raise ValueError("Eigene Trupps im HQ-Gefecht haben ihren Verlauf geändert.")
            yield previous, row


def report(path, start, output):
    groups = defaultdict(list)
    with path.open() as stream:
        for a, b in paired(map(json.loads, stream), start):
            role = "Stufe 4" if a["Delegated"] else "Gegner"
            mode = "Graben" if a["TrenchVictory"] else "HQ"
            name, profile, side = a["Name"], a["Profile"], a["Side"]
            both = tuple(dict(r, Job={"Seed": r["Seed"]}) for r in (a, b))
            for key in [("Alle", "Alle", "Alle", "Alle"), ("Alle", mode, "Alle", "Alle"),
                        ("Alle", "Alle", profile, "Alle"), (name, "Alle", "Alle", "Alle"),
                        ("Alle", "Alle", "Alle", side), (name, "Alle", "Alle", side),
                        (name, mode, profile, side)]:
                groups[role, *key].append(both)

    weights = samples()
    with output.open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow("Rolle Ort Modus Profil Seite N Siege_alt Siege_neu Remis_alt Remis_neu "
                        "Siegquote_alt Siegquote_neu Differenz_PP P025_PP P975_PP Wechsel_alt Wechsel_neu "
                        "Vermeidbar_alt Vermeidbar_neu Leerlauf_alt Leerlauf_neu Ankünfte_alt Ankünfte_neu".split())
        for key, pairs in sorted(groups.items()):
            runs = list(zip(*pairs))
            old, new = (measures(run, weights) for run in runs)
            row = [*key, len(pairs)]
            row.extend(sum(r["Outcome"] == value for r in run)
                       for value in ("Sieg", "Unentschieden") for run in runs)
            row.extend([old["Sieg"][0], new["Sieg"][0], *interval(new["Sieg"] - old["Sieg"])])
            row.extend([old["Wechsel"][0], new["Wechsel"][0]])
            row.extend(1000*sum(r["Feedback"]["Avoidable"] for r in run) /
                       sum(r["Behaviour"]["FreeTicks"] for r in run) for run in runs)
            row.extend(m[k][0] for k in ("Leerlauf", "Ankünfte") for m in (old, new))
            writer.writerow(f"{v:.5f}" if isinstance(v, float) else v for v in row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Vergleich der klassischen Zielwahl mit 100 Startwerten")
    parser.add_argument("games", type=Path)
    parser.add_argument("start", type=int)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    report(args.games, args.start, args.output)
