"""Reproduce the paired evaluation from docs/KI-Training.md, without learning."""
import argparse
from collections import defaultdict
import csv
import gzip
import json
from pathlib import Path
import subprocess
import sys
from types import SimpleNamespace

import numpy as np

from series import digest, pair


LESSONS = {"umweg": "Longueval", "wettlauf": "Serre", "infanteriemassenangriff": "Serre"}
PROFILES = ("Leicht", "Normal", "Schwer")
RUNS = ("klassisch", "frueher", "kandidat", "direkt")


def read(path):
    return json.loads(path.read_text())


def schedule(training):
    """Freeze the two checkpoints before generating any fixtures."""
    earlier = training / "block-0001563/weights.json"
    candidate = training / "block-0003125/weights.json"
    manifest = read(training / "candidate.json")
    for path in (earlier, candidate):
        if read(path)["ID"] != read(path.parent / "result.json")["Training"]["After"]:
            raise ValueError(f"{path} · Unerwarteter Zwischenstand")
    if (manifest["Checkpoint"] != candidate.parent.name or manifest["Model"] != read(candidate)["ID"]
            or manifest["SHA256"] != digest(training / "candidate.onnx")
            or read(training / "summary.json")["Totals"]["Full"] != 100000):
        raise ValueError("Kandidat oder Trainingsumfang stimmt nicht.")
    for lesson in LESSONS:
        yield lesson + "-klassisch", lesson, None, None
        yield lesson + "-kandidat", lesson, candidate, None
    yield "klassisch", None, None, None
    yield "kandidat", None, candidate, None
    yield "frueher", None, earlier, None
    yield "direkt", None, candidate, earlier


def switches(folder):
    """Audit the switch_cost proxy separately from actual changes of assignment."""
    counts = defaultdict(int)
    for file in sorted(folder.glob("block-*/result.json")):
        block = read(file)
        same = block["Features"].index("same_zone")
        for game in block["Games"]:
            result = game["Result"]
            job = result["Job"]
            if not job["Delegated"]:
                continue
            if not game["File"]:
                raise ValueError(f"{file} · Für --decisions die Einzelprotokolle aufbewahren")
            log = file.parent / game["File"]
            if digest(log) != game["SHA256"]:
                raise ValueError(f"{log} · Abweichende Prüfsumme")
            with gzip.open(log) as stream:
                for line in stream:
                    row = json.loads(line)
                    if "Result" in row:
                        if row["Result"] != result:
                            raise ValueError(f"{log} · Abweichender Abschluss")
                        break
                    choice = row["Choice"]
                    if choice["Side"] != job["Side"]:
                        continue
                    options = choice["Options"]
                    selected = options[row["Selected"]]
                    if (selected["Zone"] >= 0 and not selected["Input"][same]
                            and any(o["Input"][same] for o in options)):
                        counts[result["Name"], job["Side"]] += 1
                else:
                    raise ValueError(f"{log} · Unvollständiges Protokoll")
    print(folder.name, "Wechsel bei verfügbarer bisheriger Zone", sum(counts.values()), dict(counts))


def collect(runner, folder, lesson, model, rival):
    args = [sys.executable, str(runner), "collect", str(folder), "--subset", "Test", "--workers", "8"]
    if lesson:
        args += ["--games", "8", "--block", "8", "--lesson", lesson, "--version", "1",
                 "--seed", "10036", "--last-seed", "10039"]
    else:
        args += ["--games", "4800", "--block", "192", "--profiles", *PROFILES,
                 "--seed", "20018", "--last-seed", "20999"]
    if model:
        args += ["--model", str(model)]
    if rival:
        args += ["--rival-model", str(rival)]
    subprocess.run(args, check=True)


def fixtures(lesson, model, rival):
    plan = SimpleNamespace(command="collect", lesson=lesson, version=1, no_opponent=False,
                           maps=["Beaumont", "Pozieres"], maps_catalog=["Beaumont", "Pozieres"],
                           modes=["HQ", "Graben"], roles=["opponent", "delegated"],
                           profiles=["Normal"] if lesson else PROFILES, rival_profile=None,
                           subset="Test", sides=["Blue", "Gold"], random_seed=426,
                           seed=10036 if lesson else 20018, last_seed=10039 if lesson else 20999,
                           model=model, rival_model=rival)
    for index in range(4 if lesson else 2400):
        yield from pair(plan, index, 0)


def load_run(folder, source, lesson, model, rival):
    config = read(folder / "config.json")
    totals = read(folder / "summary.json")["Totals"]
    expected = {"current": model, "previous": rival}
    ids = {key: read(path)["ID"] for key, path in expected.items() if path}
    if (config["source"] != source or config["command"] != "collect" or totals["Timeouts"]
            or config["model"] != (digest(model) if model else None)
            or config["rival_model"] != (digest(rival) if rival else None)
            or (totals["Full"], totals["Exercises"]) != ((0, 8) if lesson else (4800, 0))):
        raise ValueError(f"{folder} · Abweichende Version, Ersatzpaar oder falscher Umfang")
    results = []
    for file in sorted(folder.glob("block-*/result.json")):
        block = read(file)
        if block["Skipped"] or block["Models"] != ids:
            raise ValueError(f"{file} · Fehlende Paarung oder falsches Modell")
        for game in block["Games"]:
            results.append(game["Result"])
    for result, job in zip(results, fixtures(lesson, model, rival), strict=True):
        expected = LESSONS[lesson] if lesson else ("Beaumont-Hamel", "Pozières")[job["Map"]]
        if (result["Status"] != "done" or result["Job"] != job
                or result["Name"] != expected
                or result["Early"] != (job["Seed"] % 2 == 0)
                or result["TrenchVictory"] != job["Trenches"]
                or not lesson and result["Outcome"] not in ("Sieg", "Niederlage", "Unentschieden")
                or lesson and result["Exercise"] not in ("Solved", "Failed")):
            raise ValueError(f"{folder} · Unvollständige oder abweichende Partie {job}")
    return results


def samples():
    """Each column is one start value, including BOTH sides and all its fixtures."""
    indices = np.random.default_rng(426).integers(100, size=(10000, 100))
    weights = np.zeros((10001, 100))
    weights[0] = 1  # point estimate from the unmodified schedule
    np.add.at(weights[1:], (np.arange(10000)[:, None], indices), 1)
    return weights


def measures(rows, weights):
    # Sum first, then divide. A short game should not weigh as much as a
    # long game when the denominator is free squad ticks.
    by_seed = defaultdict(list)
    for r in rows:
        b = r["Behaviour"]
        by_seed[r["Job"]["Seed"]].append((r["Outcome"] == "Sieg", r["Outcome"] == "Niederlage",
                                          r["Tick"]/4, b["Changes"], b["FreeTicks"], b["IdleTicks"], b["Reached"]))
    data = np.array([by_seed[s] for s in sorted(by_seed)], dtype=float)
    wins, losses, seconds, changes, free, idle, reached = (weights @ data.sum(axis=1)).T
    n = len(rows)
    return dict(Sieg=100*wins/n, Bilanz=100*(wins-losses)/n, Sekunden=seconds/n,
                Wechsel=1000*changes/free, Leerlauf=100*idle/free, Ankünfte=reached/n)


def interval(delta):
    lo, hi = np.quantile(delta[1:], [.025, .975])
    return delta[0], lo, hi


def groups(results):
    grouped = defaultdict(list)
    for r in results:
        j = r["Job"]
        role = "Stufe 4" if j["Delegated"] else "Gegner"
        mode = "Graben" if j["Trenches"] else "HQ"
        grouped[role, "alle", "alle", "alle", "beide"].append(r)
        grouped[role, r["Name"], "alle", "alle", j["Side"]].append(r)
        grouped[role, r["Name"], mode, j["Profile"], j["Side"]].append(r)
    return grouped


def report(runs, output):
    weights = samples()
    series = {key: groups(runs[key]) for key in RUNS}
    fields = ("Sieg", "Wechsel", "Leerlauf", "Ankünfte", "Sekunden")
    header = ["Rolle", "Ort", "Modus", "Profil", "Seite", "Lauf", "N", "S", "U", "Niederlagen",
              "Sekunden", "SD_s", "Eigen", "SD_eigen", "Gegen", "SD_gegen",
              "Freie_Schritte", "Wechsel_1000", "Leerlauf_pct", "Ankünfte_pro_Spiel", "Modellaufrufe"]
    header += [f"{field}_{col}" for field in fields for col in ("Delta", "P025", "P975")]
    with output.open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(header)
        for key in sorted(series["klassisch"]):
            reference = measures(series["klassisch"][key], weights)
            for name in RUNS:
                rows = series[name][key]
                metric = reference if name == "klassisch" else measures(rows, weights)
                result = [*key, name, len(rows)]
                result.extend(sum(r["Outcome"] == value for r in rows)
                              for value in ("Sieg", "Unentschieden", "Niederlage"))
                for field in ("Tick", "Own", "Rival"):
                    if field != "Tick" and key[2] == "alle":
                        result.extend(["", ""])  # never combine HQ health with victory points
                    else:
                        values = np.array([r[field] for r in rows]) / (4 if field == "Tick" else 1)
                        result.extend([values.mean(), values.std(ddof=1)])
                result.append(sum(r["Behaviour"]["FreeTicks"] for r in rows))
                result.extend(metric[field][0] for field in ("Wechsel", "Leerlauf", "Ankünfte"))
                result.append(sum(r["ModelDecisions"] for r in rows))
                for field in fields:
                    if name in ("kandidat", "frueher"):
                        result.extend(interval(metric[field] - reference[field]))
                    elif name == "direkt" and field == "Sieg":
                        # The earlier network plays the other side in the same game.
                        result.extend(interval(metric["Bilanz"]))
                    else:
                        result.extend(["", "", ""])
                writer.writerow(f"{v:.5f}" if isinstance(v, float) else v for v in result)


def exercises(runs):
    for lesson in LESSONS:
        for side in ("Blue", "Gold"):
            base, candidate = ([row for row in runs[lesson+"-"+name] if row["Job"]["Side"] == side]
                               for name in ("klassisch", "kandidat"))
            for name, rows in [("klassisch", base), ("kandidat", candidate)]:
                free = sum(r["Behaviour"]["FreeTicks"] for r in rows)
                idle = sum(r["Behaviour"]["IdleTicks"] for r in rows)
                changes = sum(r["Behaviour"]["Changes"] for r in rows)
                solved = [r["Job"]["Seed"] for r in rows if r["Exercise"] == "Solved"]
                print(lesson, side, name, solved, f"{sum(r['Tick'] for r in rows)/16:.2f} s",
                      f"{100*idle/free:.2f} % Leerlauf", changes, "Wechsel")
            both = [(a["Tick"], b["Tick"]) for a, b in zip(base, candidate, strict=True)
                    if a["Exercise"] == b["Exercise"] == "Solved"]
            if both:
                print("Gemeinsam gelöst", len(both), "· Sekunden", np.mean(both, axis=0)/4)
            else:
                print("Keine gemeinsame Lösung")


def main():
    parser = argparse.ArgumentParser(description="Gepaarte Abschlussprüfung für #30")
    parser.add_argument("training", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--collect", type=Path, metavar="RUN.PY", help="zuerst mit diesem Serienwerkzeug simulieren")
    parser.add_argument("--decisions", action="store_true", help="zusätzlich die Einzelprotokolle der Stufe 4 lesen")
    args = parser.parse_args()
    runs = {}
    source = None
    for name, lesson, model, rival in schedule(args.training):
        folder = args.output / name
        if args.collect:
            collect(args.collect, folder, lesson, model, rival)
        if source is None:
            source = read(folder / "config.json")["source"]
        runs[name] = load_run(folder, source, lesson, model, rival)
        if args.decisions and name in ("klassisch", "kandidat"):
            switches(folder)
    exercises(runs)
    report(runs, args.output / "KI-Vergleich.csv")


if __name__ == "__main__":
    main()
