"""Compare held-out runs only when fixtures and the opposing policy agree."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path


def results(path):
    if not (path / "summary.json").exists():
        raise ValueError(f"{path} ist unvollständig.")
    for block in sorted(path.glob("block-*/result.json")):
        data = json.loads(block.read_text())
        for game in data["Games"]:
            row = game["Result"]
            job = row["Job"]
            if job["Explore"] or job["Set"] not in ("Validation", "Test") or job["Rival"] != "classic":
                raise ValueError("Nur zurückgehaltene Vergleiche gegen die klassische KI verwenden.")
            yield row


def compare(reference, candidate, detail):
    source = json.loads((reference / "config.json").read_text())["source"]
    other = json.loads((candidate / "config.json").read_text())["source"]
    if any(source[name] != other[name] for name in ("Checks.dll", "Core.dll")):
        raise ValueError("Unterschiedliche Simulationsversionen.")
    groups = defaultdict(Counter)
    for base, row in zip(results(reference), results(candidate), strict=True):
        job = row["Job"]
        if base["Job"]["Model"] != "classic" or base["Job"] != dict(job, Model="classic"):
            raise ValueError("Unterschiedliche Partien oder fehlende klassische Referenz.")
        key = "Stufe 4" if job["Delegated"] else "Gegner"
        if detail:
            key += "/" + "/".join([job["Lesson"] or row["Name"], "Graben" if row["TrenchVictory"] else "HQ",
                                   job["Profile"], job["Side"]])
        counts = groups[key]
        counts["Partien"] += 1
        counts["Siege"] += row["Outcome"] == "Sieg"
        counts["Gelöst"] += row["Exercise"] == "Solved"
        counts["Andere Verläufe"] += base["Trajectory"] != row["Trajectory"]
        counts["Warten"] += row["Waits"]
        counts["Modellaufrufe"] += row["ModelDecisions"]
        for field in ("Changes", "IdleTicks", "FreeTicks", "Reached"):
            counts[field] += row["Behaviour"][field]
    for key, counts in sorted(groups.items()):
        idle = 100*counts["IdleTicks"]/max(1, counts["FreeTicks"])
        print(f"{candidate.name}\t{key}\t{counts['Partien']}\t{counts['Siege']}\t{counts['Gelöst']}\t"
              f"{counts['Changes']}\t{idle:.2f}%\t{counts['Reached']}\t{counts['Warten']}\t"
              f"{counts['Modellaufrufe']}\t{counts['Andere Verläufe']}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Gepaarter Vergleich mit identischer klassischer Gegenseite")
    parser.add_argument("reference", type=Path)
    parser.add_argument("candidates", type=Path, nargs="+")
    parser.add_argument("--detail", action="store_true")
    args = parser.parse_args()
    print("Lauf\tRolle\tPartien\tSiege\tGelöst\tWechsel\tLeerlauf\tAnkünfte\tWarten\tModellaufrufe\tAndere Verläufe")
    for folder in [args.reference, *args.candidates]:
        compare(args.reference, folder, args.detail)
