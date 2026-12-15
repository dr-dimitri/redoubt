"""Verify CPU training runs against a JSON run that records both decision hashes."""
import argparse
import json
from pathlib import Path
import statistics

from series import digest


def verify(reference, trial):
    """Compare old gzip checksums and new binary runs via the same diagnostic run."""
    durations = []
    for path in sorted(reference.glob("block-*/result.json")):
        other = trial / path.parent.name / path.name
        left, right = json.loads(path.read_text()), json.loads(other.read_text())
        if (left["Models"] != right["Models"] or left["Skipped"] != right["Skipped"]
                or left["Training"]["After"] != right["Training"]["After"]
                or digest(path.parent / "weights.json") != digest(other.parent / "weights.json")):
            raise ValueError(f"{other} · Andere Paarungen oder Modellgewichte")
        for i, (a, b) in enumerate(zip(left["Games"], right["Games"], strict=True)):
            if a["Binary"] or not a["DecisionSHA256"]:
                raise ValueError("Eine neue JSON-Serie als Referenz angeben.")
            if a["File"] and digest(path.parent / a["File"]) != a["SHA256"]:
                raise ValueError(f"{path} · Geändertes Protokoll {i}")
            key = "DecisionSHA256" if b.get("Binary") else "SHA256"
            if a["Result"] != b["Result"] or a[key] != b[key]:
                raise ValueError(f"{other} · Abweichende Partie {i}")
            if not b["Result"]["Job"]["Lesson"]:
                durations.append(b["TotalMs"])
    totals = json.loads((trial / "summary.json").read_text())["Totals"]
    if (not durations or len(durations) != totals["Full"]
            or digest(reference / "candidate.onnx") != digest(trial / "candidate.onnx")):
        raise ValueError(f"{trial} · Abweichender Umfang oder Export")
    p95 = statistics.quantiles(durations, n=20, method="inclusive")[-1] if len(durations) > 1 else durations[0]
    return len(durations)/totals["Seconds"], statistics.median(durations), p95


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Entscheidungen, Verläufe und Gewichte der CPU-Läufe prüfen")
    parser.add_argument("reference", type=Path, help="neuer Trainingslauf mit --keep")
    parser.add_argument("trials", type=Path, nargs="+")
    args = parser.parse_args()
    print("Lauf\tPartien/s\tMedian ms\tP95 ms")
    for folder in args.trials:
        rate, median, p95 = verify(args.reference, folder)
        print(f"{folder.name}\t{rate:.2f}\t{median:.1f}\t{p95:.1f}")
