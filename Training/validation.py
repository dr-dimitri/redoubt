"""Select the opponent's fallback groups using two independent validation cohorts."""
import argparse
from collections import defaultdict
import fcntl
from pathlib import Path

import numpy as np

from evaluate import interval
from series import digest
from study import Study, collect, commit, fixtures, group, metrics, rank, read, source

LIMIT = 14400


def require(ok, path):
    if not ok:
        raise ValueError(f"{path} · Prüfstand, Modell oder Umfang stimmt nicht.")


class Guarded(Study):
    def pairing(self, args, index, generation, extra=None):
        for job in super().pairing(args, index, generation, extra):
            if job["Explore"] or job["Lesson"] or job["Delegated"]:
                raise ValueError("Rückfall nur bei der Prüfung des Computergegners.")
            if group(job) in self.weak:
                job["Model"] = "classic"
            yield job


def simulate_guarded(args, weak, classic, pure):
    """Actually play the combined policy. Check every trajectory against its control."""
    folder = args.output
    if not (folder/"summary.json").exists():
        Guarded("opponent", weak=weak).execute(args)
    config = read(folder/"config.json")
    require(config["design"]["Weak"] == sorted(weak) and config["design"]["Source"] == source()
            and config["design"]["Role"] == "opponent" and config["subset"] == args.subset
            and config["model"] == digest(args.model) and config["max_ticks"] == LIMIT
            and config["rival_model"] == (digest(args.rival_model) if args.rival_model else None), folder)
    nets = {k: read(p)["ID"] for k, p in (("current", args.model), ("previous", args.rival_model)) if p}
    rows = []
    for path in sorted(folder.glob("block-*/result.json")):
        data = read(path)
        require(not data["Skipped"] and data["Models"] == nets, path)
        for g in data["Games"]:
            if g["File"]:
                require(digest(path.parent/g["File"]) == g["SHA256"], path)
            rows.append(dict(g["Result"], Feedback=g["Feedback"]))
    for a, b, r in zip(classic, pure, rows, strict=True):
        require(dict(a["Job"], Model="current") == b["Job"], folder)
        require(r == (a if group(a["Job"]) in weak else b), folder)
    return rows


def by_group(rows):
    cells = defaultdict(list)
    for r in rows:
        cells[group(r["Job"])].append(r)
    return cells


def losses(classic, pure):
    cells = by_group(pure)
    indices = np.random.default_rng(426).integers(200, size=(10000, 200))
    intervals = {}
    for key, base in by_group(classic).items():
        delta = []
        for a, b in zip(base, cells[key], strict=True):
            require(dict(a["Job"], Model="current") == b["Job"], key)
            delta.append((b["Outcome"] == "Sieg") - (a["Outcome"] == "Sieg"))
        require(len(delta) == 200 and len({r["Job"]["Seed"] for r in base}) == 200, key)
        values = np.asarray(delta)*100
        intervals[key] = list(interval(np.r_[values.mean(), values[indices].mean(axis=1)]))
    require(len(intervals) == 24, "Vergleichsgruppen")
    return intervals


def statistics(rows):
    return dict(Total=metrics(rows), Cells={k: metrics(v) for k, v in by_group(rows).items()})


def validation_args(path, first, n, weights=None):
    a = fixtures(path, "opponent", "Validation", n, weights)
    a.seed, a.last_seed = first, first+(n//2-1)*20+1
    a.max_ticks = LIMIT
    return a


def comparison_games(args):
    rows = collect(args)
    require(read(args.output/"config.json")["max_ticks"] == LIMIT, args.output)
    return rows


def seal(path, report):
    if path.exists():
        require(read(path) == report, path)
    else:
        commit(path, report)


def compare(training, out):
    folder = training/"opponent"
    best = read(folder/"complete.json")
    weights = folder/best["Path"]/best["Checkpoint"]/"weights.json"
    require(best["Weights"] == digest(weights) and read(training/"study.json")["Source"] == source(), folder)
    seal(out/"model.json", dict(Model=best["Model"], Weights=best["Weights"], Source=source()))
    reference = comparison_games(validation_args(out/"screen-classic", 820016, 200))
    pure = comparison_games(validation_args(out/"screen-model", 820016, 200, weights))
    estimates = losses(reference, pure)
    weak = sorted(k for k, (_, _, hi) in estimates.items() if hi < 0)
    seal(out/"groups.json", dict(Intervals=estimates, Weak=weak))
    print("Teilgruppen für die Gegenprobe", weak, flush=True)

    reference = comparison_games(validation_args(out/"confirm-classic", 840016, 100))
    pure = comparison_games(validation_args(out/"confirm-model", 840016, 100, weights))
    combined = simulate_guarded(validation_args(out/"confirm-guard", 840016, 100, weights), weak, reference, pure)
    base, a, b = map(statistics, (reference, pure, combined))
    pure_score = rank("opponent", base, a)["Score"]
    combined_score = rank("opponent", base, b)["Score"]
    chosen = weak if combined_score > pure_score else []
    report = dict(Model=best["Model"], Weights=best["Weights"], Classic=base, Pure=a, Combined=b,
                  PureScore=pure_score, CombinedScore=combined_score, Groups=weak, Selected=chosen,
                  Games=9600+7200, Limit=LIMIT, GroupSHA256=digest(out/"groups.json"))
    seal(out/"selection.json", report)
    print("Validierung", a["Total"], b["Total"], "Auswahl", chosen, flush=True)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Klassischen Rückfall vor dem Abschlusstest validieren")
    parser.add_argument("training", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(exist_ok=True, parents=True)
    with (args.output/".lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        compare(args.training, args.output)
