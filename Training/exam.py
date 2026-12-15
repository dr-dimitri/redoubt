"""Audit #84, seal both models, then run paired tests on previously unseen seeds."""
import argparse
from collections import Counter, defaultdict
import csv
import fcntl
import gzip
import hashlib
import json
from pathlib import Path
import time

import numpy as np

from evaluate import groups, interval, measures, samples
from series import digest
from study import (LESSONS, PHASES, ROLES, TRIALS, checked, collect, commit, fixtures,
                   group, metrics, rank, read, source)
from validation import LIMIT, compare, comparison_games, require, simulate_guarded

REFERENCE = "a06acd6a04fe6bc5019b8e7ea09f1845be330a43b691f36ee35f03fa94917bfd"
RUNS = ("klassisch", "block3125", "kandidat", "klassisch-gegen-3125", "kandidat-gegen-3125")


def check_segment(path, result, totals, seen):
    """Check all generations, not just the end-of-phase summary."""
    config = read(path/"config.json")
    design = config["design"]
    require(design["Role"] == result["Role"] and design["Phase"] == result["Phase"]
            and design["Arm"] == result["Arm"] and design["Source"] == source()
            and config["games"] == result["Full"] and config["block"] == 32 and config["max_ticks"] == 7200
            and config["roles"] == [result["Role"]] and config["study"] and config["version"] == 2
            and config["command"] == "train" and config["transport"] == "binary", path)
    counts = Counter()
    before = None
    for i, file in enumerate(sorted(path.glob("block-*/result.json")), 1):
        block = read(file)
        t = block["Training"]
        require(file.parent.name == f"block-{i:07d}" and t["Device"] == "cpu"
                and t["StateSHA256"] == digest(file.parent/"state.pt")
                and t["After"] == read(file.parent/"weights.json")["ID"]
                and block["Models"] == dict(current=t["Before"], mirror=t["Before"], **design["Rivals"])
                and (before is None or t["Before"] == before)
                and block["Workers"] == 8 and not block["FreshProcess"] and block["Schedule"] == "long-first", file)
        before = t["After"]
        games = block["Games"]
        require(len(games) % 2 == 0 and t["Examples"] == sum(g["Result"]["ModelDecisions"] for g in games), file)
        for a, b in zip(games[::2], games[1::2], strict=True):
            left, right = a["Result"]["Job"], b["Result"]["Job"]
            require(left["Side"] == "Blue" and right["Side"] == "Gold"
                    and dict(left, Side="Gold", PolicySeed=right["PolicySeed"]) == right
                    and left["Set"] == "Training" and left["Explore"] and left["Model"] == "current"
                    and a["Result"]["Status"] == b["Result"]["Status"] == "done", file)
            seed = left["Seed"]
            if left["Lesson"]:
                require(left["Lesson"] == result["Arm"] and left["Lesson"] in LESSONS
                        and left["Version"] == 2 and 11000 <= seed < 11024, file)
                counts["Exercises"] += 2
            else:
                key = (seed, left["Map"], left["Trenches"], left["Profile"])
                require(key not in seen and seed >= 100000 and seed % 20 < 16
                        and left["Delegated"] == (result["Role"] == "delegated")
                        and left["Rival"] in ("classic", "mirror", "archive", "best"), file)
                seen.add(key)
                counts["Full"] += 2
                totals[left["Rival"]] += 2
                for j, g in ((left, a), (right, b)):
                    require(g["Weight"] == (2 if group(j) in design["Weak"] else 1), file)
                    totals["Weighted"] += g["Weight"] == 2
                    totals["Early"] += g["Result"]["Early"]
                    totals["Pozieres"] += j["Map"]
                    totals["Trenches"] += j["Trenches"]
        counts["Timeouts"] += sum(r["Status"] == "timeout" for r in block["Skipped"])
        counts["Examples"] += t["Examples"]
    summary = read(path/"summary.json")
    require(counts["Full"] == result["Full"] and before == result["Model"]
            and all(counts[k] == summary["Totals"][k] for k in ("Full", "Exercises", "Timeouts"))
            and counts["Examples"] == summary["Phases"]["Examples"]
            and digest(path/result["Checkpoint"]/"weights.json") == result["Weights"]
            and digest(path/"candidate.onnx") == result["ONNX"], path)
    totals.update(counts)
    totals["Seconds"] += summary["Totals"]["Seconds"]
    for field in ("SimulationPeakBytes", "TrainerPeakBytes"):
        totals[field] = max(totals[field], summary["Phases"][field])


def check_validation(folder, role, count, record, totals, model=None):
    rows = checked(fixtures(folder/"games", role, "Validation", count, model))
    cells = defaultdict(list)
    for r in rows:
        cells[group(r["Job"])].append(r)
    require(metrics(rows) == record["Total"] and len(cells) == 24
            and all(len(v) == count and metrics(v) == record["Cells"][k] for k, v in cells.items()), folder)
    totals["Validation"] += len(rows)
    for lesson in LESSONS:
        trials = checked(fixtures(folder/lesson, role, "Validation", count, model, lesson=lesson))
        require(sum(r["Exercise"] == "Solved" for r in trials) == record["Lessons"][lesson], folder)
        totals["ValidationExercises"] += len(trials)


def audit(folder, role):
    pilots = read(folder/"pilots.json")
    selection = read(folder/"selection.json")
    best = read(folder/"complete.json")
    totals, seen = Counter(), set()
    pilot = max(pilots["Results"], key=lambda r: r["Score"])
    require(pilots["Chosen"] == pilot["Arm"], folder)
    history = []
    for data, phases in [(pilots, [("pilot", 500)]*len(TRIALS)),
                         (selection, [(phase, n) for phase, repeat, n in PHASES for _ in range(repeat)])]:
        count = 4 if data is pilots else 10
        reference = folder/("pilot-classic" if data is pilots else "classic")
        check_validation(reference, role, count, data["Reference"], totals)
        for row, (phase, n) in zip(data["Results"], phases, strict=True):
            path = folder/row["Path"]
            require(row == read(path/"validated.json") and row["Role"] == role
                    and row["Phase"] == phase and row["Full"] == n
                    and rank(role, data["Reference"], row["Validation"])["Score"] == row["Score"], path)
            design = read(path/"config.json")["design"]
            if phase == "pilot":
                require(design["Parent"] is None and not design["Rivals"] and not design["Weak"], path)
            else:
                leader = max(history, key=lambda r: r["Score"], default=pilot)
                previous = leader if not history or phase == "fine" and history[-1]["Phase"] != phase else history[-1]
                rivals = dict(best=leader["Model"])
                if history:
                    rivals["archive"] = (history[-4] if len(history) >= 4 else pilot)["Model"]
                require(row["Arm"] == pilot["Arm"] and design["Rivals"] == rivals
                        and design["Weak"] == sorted(leader["Weak"] if phase in ("specialization", "fine") else [])
                        and design["Parent"] == digest(folder/previous["Path"]/previous["Checkpoint"]/"state.pt")
                        and read(path/"block-0000001/result.json")["Training"]["Before"] == previous["Model"], path)
                history.append(row)
            check_segment(path, row, totals, set() if phase == "pilot" else seen)
            check_validation(path/"validation", role, count, row["Validation"], totals,
                             path/row["Checkpoint"]/"weights.json")
    require(tuple(r["Arm"] for r in pilots["Results"]) == TRIALS and totals["Full"] == 150000
            and best == selection["Best"] == max(selection["Results"], key=lambda r: r["Score"]), folder)
    return best, totals


def fingerprint(folder):
    meta = read(folder/"candidate.json")
    weights = folder/meta["Checkpoint"]/"weights.json"
    require(meta["Model"] == read(weights)["ID"] and meta["SHA256"] == digest(folder/"candidate.onnx"), folder)
    return dict(Model=meta["Model"], Schema=meta["Schema"], Weights=digest(weights),
                Checkpoint=meta["Checkpoint"], ONNX=meta["SHA256"], Manifest=digest(folder/"candidate.json"))


def training_report(training, output):
    """Make selection and single-factor comparisons reproducible without shipping checkpoints."""
    with (output/"validation.csv").open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["Rolle", "Abschnitt", "Ansatz", "Training", "Übungen", "Validierung", "Sieg_pct",
                         "Vermeidbar_1000", "Wechsel_1000", "Rechtzeitig", "Leerlauf_pct", "Lang_pct",
                         "Ankünfte", "Abwarten_pct", "Festhalten_pct", "Umweg_8", "Wettlauf_8", "Frei_8",
                         "Wertung", "Modell"])
        for role in ROLES:
            folder = training/role
            for name, n in (("pilots", 96), ("selection", 240)):
                data = read(folder/f"{name}.json")
                for row in [None, *data["Results"]]:
                    result = row["Validation"] if row else data["Reference"]
                    v = result["Total"]
                    head = ([row["Path"], row["Arm"], row["Full"],
                             read(folder/row["Path"]/"summary.json")["Totals"]["Exercises"]] if row
                            else [name, "klassisch", 0, 0])
                    values = [v[k] for k in ("Wins", "Avoidable", "Switches", "Timely", "Idle", "LongIdle",
                                              "Arrivals", "Wait", "Stuck")]
                    writer.writerow([role, *head, n, *(round(x, 6) for x in values),
                                     *(result["Lessons"][key] for key in LESSONS),
                                     round(row["Score"], 6) if row else 0, row["Model"] if row else ""])
    folder = training.parent/"vergleich"
    choice = read(folder/"selection.json")
    with (output/"comparison.csv").open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["Gruppe", "Delta_200", "P025", "P975", "Schwach", "Klassisch_100", "Netz_100",
                         "Kombiniert_100", "Klassisch_festgelegt"])
        for key, values in sorted(read(folder/"groups.json")["Intervals"].items()):
            wins = [choice[k]["Cells"][key]["Wins"] for k in ("Classic", "Pure", "Combined")]
            writer.writerow([key, *(round(v, 5) for v in values), int(key in choice["Groups"]), *wins,
                             int(key in choice["Selected"])])


def runtime_files(folder, model):
    """The graph stays unchanged. Bind the selected policy to its weights."""
    meta = read(folder/"candidate.json")
    meta.update(WeightsSHA256=model["Weights"], ClassicalGroups=model.get("ClassicalGroups", []))
    require(meta["Release"] is False, folder)
    return {"candidate.json": (json.dumps(meta, indent=2, allow_nan=False, ensure_ascii=False)+"\n").encode(),
            "candidate.onnx": (folder/"candidate.onnx").read_bytes(), "LICENSE": (folder/"LICENSE").read_bytes()}


def freeze(training, old, output):
    # Recheck the seal on every restart, before reading even one test result.
    path = output/"frozen.json"
    existing = read(path) if path.exists() else None
    require(read(training/"study.json")["Source"] == source() and read(training/"complete.json")["Full"] == 300000,
            training)
    models = {"block3125": fingerprint(old)}
    require(models["block3125"]["Weights"] == REFERENCE, old)
    files = {}
    for role in ROLES:
        best, totals = audit(training/role, role)
        folder = training/role/best["Path"]
        model = fingerprint(folder)
        require(all(best[k] == model[k] for k in ("Model", "Weights", "ONNX", "Checkpoint")), role)
        if role == "opponent":
            comparison = training.parent/"vergleich"
            require((comparison/"selection.json").exists(), comparison)
            selection = compare(training, comparison)
            require(all(selection[k] == model[k] for k in ("Model", "Weights")), comparison)
            totals["Validation"] += selection["Games"]
            model.update(ClassicalGroups=selection["Selected"], ValidationSHA256=digest(comparison/"selection.json"))
        files[role] = runtime_files(folder, model)
        models[role] = dict(model, Path=best["Path"], Counts=totals,
                            RuntimeManifest=hashlib.sha256(files[role]["candidate.json"]).hexdigest())
    require(models["opponent"]["Model"] != models["delegated"]["Model"], training)
    code = dict(source(), **{name: digest(Path(__file__).with_name(name)) for name in ("exam.py", "validation.py")})
    if existing is None:
        require(not any(p.name != ".lock" for p in output.iterdir()), output)
        commit(path, dict(Time=time.time(), Models=models, Source=code, Limit=LIMIT))
    else:
        require(existing["Models"] == models and existing["Source"] == code and existing["Limit"] == LIMIT, path)
    for role, resources in files.items():
        folder = output/"models"/role
        folder.mkdir(parents=True, exist_ok=True)
        for name, data in resources.items():
            dest = folder/name
            if not dest.exists():
                temp = dest.with_suffix(".tmp")
                temp.write_bytes(data)
                temp.replace(dest)
            require(dest.read_bytes() == data, dest)
    training_report(training, output)
    print("Festgeschrieben", digest(path), models, flush=True)
    return models


def detail(rows, weights):
    metric = measures(rows, weights)
    by_seed = defaultdict(Counter)
    for r in rows:
        b, f = r["Behaviour"], r["Feedback"]
        by_seed[r["Job"]["Seed"]].update(Free=b["FreeTicks"], Avoidable=f["Avoidable"],
                                        Timely=f["Timely"], Long=f["LongIdle"], Stuck=f["Stuck"],
                                        Wait=r["Waits"], Choices=f["Choices"])
    values = np.array([[c[k] for k in ("Free", "Avoidable", "Timely", "Long", "Stuck", "Wait", "Choices")]
                       for _, c in sorted(by_seed.items())])
    free, avoid, timely, idle, stuck, wait, choices = (weights @ values).T
    metric.update(Vermeidbar=1000*avoid/free, Rechtzeitig=1000*timely/free, LangerLeerlauf=100*idle/free,
                  Festhalten=100*stuck/choices, Abwarten=100*wait/choices)
    return metric


def report(runs, role, output, suffix=""):
    weights = samples()
    tables = {name: groups(rows) for name, rows in runs.items()}
    fields = ("Sieg", "Vermeidbar", "Wechsel", "Leerlauf", "Ankünfte", "Sekunden",
              "Rechtzeitig", "LangerLeerlauf", "Festhalten", "Abwarten")
    header = ["Rolle", "Ort", "Modus", "Profil", "Seite", "Lauf", "Bezug", "N", "S", "U", "Niederlagen",
              "SD_s", "Eigen", "SD_eigen", "Gegen", "SD_gegen", "Freie_Schritte", "Aufrufe"]
    header += [field+suffix for field in fields for suffix in ("", "_Delta", "_P025", "_P975")]
    violations, summary = [], {}
    with (output/f"{role}{suffix}.csv").open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(header)
        for key in sorted(tables["klassisch"]):
            full = key[1] == "alle"
            results = {name: detail(t[key], weights) for name, t in tables.items()}
            for name in RUNS:
                rows = tables[name][key]
                metric = results[name]
                ref = "klassisch-gegen-3125" if name.endswith("-gegen-3125") else "klassisch"
                references = [ref, "block3125"] if name == "kandidat" else [ref]
                for reference in references:
                    base = results[reference]
                    row = [*key, name, reference, len(rows)]
                    row += [sum(r["Outcome"] == value for r in rows) for value in ("Sieg", "Unentschieden", "Niederlage")]
                    row.append(np.std([r["Tick"]/4 for r in rows], ddof=1))
                    for attr in ("Own", "Rival"):
                        v = [r[attr] for r in rows]
                        row.extend(["", ""] if key[2] == "alle" else [np.mean(v), np.std(v, ddof=1)])
                    row.extend([sum(r["Behaviour"]["FreeTicks"] for r in rows), sum(r["ModelDecisions"] for r in rows)])
                    for k in fields:
                        row.extend([metric[k][0], *interval(metric[k]-base[k])])
                    writer.writerow(f"{v:.5f}" if isinstance(v, float) else v for v in row)
                    if full:
                        summary[name+"/"+reference] = {k: [metric[k][0], *interval(metric[k]-base[k])] for k in fields}
            m, b = results["kandidat"], results["klassisch"]
            wins = interval(m["Sieg"]-b["Sieg"])
            if role == "opponent":
                if full and (m["Sieg"][0] < 60 or wins[1] <= 0):
                    violations.append("Siegquote oder Untergrenze")
                if key[2] != "alle" and wins[0] < -5-1e-10:
                    violations.append("/".join(key)+f" · Siege {wins[0]:+.2f}")
            elif key[2] == "alle":
                if full:
                    require(np.all(b["Vermeidbar"] > 0), role)
                    reduction = 100*(1-m["Vermeidbar"]/b["Vermeidbar"])
                    summary["Rückgang"] = interval(reduction)
                    if reduction[0] < 50 or interval(reduction)[1] <= 0:
                        violations.append("Vermeidbare Wechsel")
                if m["Leerlauf"][0] > b["Leerlauf"][0] or m["Ankünfte"][0] < .95*b["Ankünfte"][0] or wins[0] < -2-1e-10:
                    violations.append("/".join(key)+" · Leerlauf, Ankünfte oder Siegquote")
    return dict(Totals=summary, Violations=violations)


def race_decisions(path):
    """Inspect the known #30 regression only after selection. A pass keeps the previous order."""
    events = {}
    for game in read(path/"result.json")["Games"]:
        r = game["Result"]
        if r["Job"]["Seed"] != 10036:
            continue
        side = r["Job"]["Side"]
        orders = []
        with gzip.open(path/game["File"]) as stream:
            for row in map(json.loads, stream):
                c = row.get("Choice")
                if c and c["Side"] == side and c["Unit"] == 2:
                    zone = c["Options"][row["Selected"]]["Zone"]
                    if zone >= 0 and (not orders or orders[-1][1] != zone):
                        orders.append([c["Tick"], zone])
        events[side] = dict(Orders=orders, Own=r["Own"], Rival=r["Rival"], Solved=r["Exercise"] == "Solved")
    require(set(events) == {"Blue", "Gold"}, path)
    return events


def exercises(out, role, current, old):
    result, failures = {}, []
    for version in (2, 1):
        for lesson in LESSONS:
            folder = out/f"v{version}-{lesson}"
            trials = {name: collect(fixtures(folder/name, role, "Test", 4, model, lesson=lesson, version=version))
                      for name, model in (("klassisch", None), ("block3125", old), ("kandidat", current))}
            for side in ("Blue", "Gold"):
                label = f"{version}/{lesson}/{side}"
                case = result[label] = {}
                reference = [r for r in trials["klassisch"] if r["Job"]["Side"] == side]
                for name, games in trials.items():
                    rows = [r for r in games if r["Job"]["Side"] == side]
                    both = [(a["Tick"], b["Tick"]) for a, b in zip(reference, rows, strict=True)
                            if a["Exercise"] == b["Exercise"] == "Solved"]
                    b = [r["Behaviour"] for r in rows]
                    case[name] = dict(Solved=[r["Job"]["Seed"] for r in rows if r["Exercise"] == "Solved"],
                                      Seconds=(np.mean(both, axis=0)/4).tolist() if both else [],
                                      Changes=sum(x["Changes"] for x in b),
                                      Idle=100*sum(x["IdleTicks"] for x in b)/sum(x["FreeTicks"] for x in b),
                                      Arrivals=sum(x["Reached"] for x in b),
                                      Avoidable=sum(r["Feedback"]["Avoidable"] for r in rows),
                                      Timely=sum(r["Feedback"]["Timely"] for r in rows),
                                      Choices=sum(r["Feedback"]["Choices"] for r in rows))
                seconds = case["kandidat"]["Seconds"]
                if (len(case["kandidat"]["Solved"]) < len(case["klassisch"]["Solved"])
                        or seconds and seconds[1] > 1.05*seconds[0]):
                    failures.append(label)
    race = {k: race_decisions(out/"v1-wettlauf"/k/"block-0000001") for k in ("klassisch", "block3125", "kandidat")}
    for side, tick in (("Blue", 52), ("Gold", 56)):
        require(race["klassisch"][side]["Orders"] == [[0, 1], [tick, 0]] and race["klassisch"][side]["Solved"]
                and race["block3125"][side]["Orders"] == [[0, 0]] and not race["block3125"][side]["Solved"], side)
    return dict(Results=result, Race10036=race, Violations=failures)


def exercise_report(out):
    with (out/"exercises.csv").open("w", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["Rolle", "Version", "Übung", "Seite", "Lauf", "Gelöst", "Startwerte_gelöst", "Klassisch_s",
                         "Sekunden", "Wechsel", "Leerlauf_pct", "Ankünfte", "Vermeidbar", "Rechtzeitig", "Wahlen"])
        for role in ROLES:
            for key, case in read(out/f"{role}.json")["Exercises"]["Results"].items():
                for name, row in case.items():
                    writer.writerow([role, *key.split("/"), name, len(row["Solved"]), " ".join(map(str, row["Solved"])),
                                     *(row["Seconds"] or ["", ""]), row["Changes"], round(row["Idle"], 5),
                                     row["Arrivals"], row["Avoidable"], row["Timely"], row["Choices"]])


def main():
    parser = argparse.ArgumentParser(description="Beide Kandidaten aus #84 unabhängig prüfen")
    for arg in ("training", "reference", "output"):
        parser.add_argument(arg, type=Path)
    parser.add_argument("--freeze-only", action="store_true")
    args = parser.parse_args()
    out = args.output
    out.mkdir(parents=True, exist_ok=True)
    with (out/".lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        models = freeze(args.training, args.reference, out)
        if args.freeze_only:
            return
        old = args.reference/models["block3125"]["Checkpoint"]/"weights.json"
        for role in ROLES:
            selected = models[role]
            current = args.training/role/selected["Path"]/selected["Checkpoint"]/"weights.json"
            runs = {}
            for name, (own, rival) in zip(RUNS, ((None, None), (old, None), (current, None),
                                                (None, old), (current, old)), strict=True):
                a = fixtures(out/role/name, role, "Test", 100, own, rival)
                a.max_ticks = LIMIT
                runs[name] = comparison_games(a)
            if role == "opponent":
                pure = report(runs, role, out, "-pure")
                if selected["ClassicalGroups"]:
                    for suffix, rival in (("", None), ("-gegen-3125", old)):
                        name = "kandidat"+suffix
                        a = fixtures(out/role/(name+"-guard"), role, "Test", 100, current, rival)
                        a.max_ticks = LIMIT
                        runs[name] = simulate_guarded(a, selected["ClassicalGroups"], runs["klassisch"+suffix],
                                                      runs[name])
            result = report(runs, role, out)
            if role == "opponent":
                result["Pure"] = pure
            result["Exercises"] = exercises(out/role, role, current, old)
            commit(out/f"{role}.json", result)
            print(role, result["Violations"], result["Exercises"]["Violations"], flush=True)
        exercise_report(out)


if __name__ == "__main__":
    main()
