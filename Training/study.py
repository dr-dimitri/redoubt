"""Role-specific training and validation for #84. No access to the final fixtures."""
import argparse
from collections import defaultdict
import fcntl
import json
from pathlib import Path
import time

from run import PROFILES, event, options, run
from series import EXERCISES, Worker, digest, identity, pair, save

ROLES = ("opponent", "delegated")
LESSONS = EXERCISES[:3]
TRIALS = ("original", "history", "deep", "arrival", "idle", "change", "stuck", *LESSONS)
PHASES = (("foundation", 5, 5000), ("specialization", 5, 10000),
          ("selfplay", 5, 10000), ("fine", 4, 5000))


def read(path):
    return json.loads(path.read_text())


def commit(path, data):
    tmp = path.with_suffix(".tmp")
    save(tmp, data)
    tmp.replace(path)


def source():
    return dict(identity(), **{name: digest(Path(__file__).with_name(name))
                              for name in ("study.py", "evaluate.py")})


def group(job):
    return "/".join((str(job["Map"]), "Graben" if job["Trenches"] else "HQ", job["Profile"], job["Side"]))


def feedback(game, arm, role):
    """Bounded terminal bonuses. No access to hints, scenario events or human input."""
    result = game["Result"]
    b, f = result["Behaviour"], game["Feedback"]
    free = max(1, b["FreeTicks"])
    terms = dict(arrival=min(1., b["Reached"] / 20), idle=-f["LongIdle"] / free,
                 change=-min(1., 50*f["Avoidable"]/max(1, f["Choices"])),
                 stuck=-f["Stuck"]/max(1, f["Choices"]))
    return (.1 if role == "opponent" else .2) * terms.get(arm, 0.)


class Study:
    def __init__(self, role, arm="history", phase="validation", parent=None, archive=None, best=None, weak=()):
        self.role, self.arm, self.phase = role, arm, phase
        self.parent, self.archive, self.best = parent, archive, best
        self.weak = sorted(weak)
        self.rivals = {"archive": read(archive / "weights.json")} if archive else {}
        if best:
            self.rivals["best"] = read(best / "weights.json")

    def schema(self, schema):
        return schema if self.arm == "original" else schema["Extended"]

    def opponents(self, current):
        # The rival plays the regular computer role, as in #30. Freeze even
        # the mirror for the block. Only the studied side contributes gradients.
        return {"current": current, "mirror": current, **self.rivals}

    def pairing(self, args, index, generation, extra=None):
        for job in pair(args, index, generation, extra):
            if job["Explore"] and not job["Lesson"]:
                rivals = ["classic", "mirror", *self.rivals]
                if self.phase == "selfplay":
                    rivals += ["mirror", "archive", "best"]
                # Rotate also across rounds so no profile always faces the same policy.
                job["Rival"] = rivals[(index + index//12) % len(rivals)]
            yield job

    def prepare(self, block):
        if self.phase == "validation":
            if block["Skipped"]:
                raise ValueError("Keine Ersatzpaare bei der Prüfung.")
            return
        for g in block["Games"]:
            j = g["Result"]["Job"]
            if j["Lesson"]:
                if j["Lesson"] != self.arm or j["Version"] != 2 or not 11000 <= j["Seed"] < 11024:
                    raise ValueError("Unzulässige Zusatzübung.")
            elif (j["Delegated"] != (self.role == "delegated") or j["Model"] != "current"
                  or j["Rival"] == "current" or not 100000 <= j["Seed"] < 300000):
                raise ValueError("Falsche Trainingsrolle oder Paarung.")
            g["Adjustment"] = feedback(g, self.arm, self.role)
            if self.phase != "pilot" and self.role == "delegated":
                # The single-factor trials above isolate each signal. The main
                # autonomy objective also values continuity and prompt recovery.
                g["Adjustment"] += sum(feedback(g, term, self.role) for term in
                                       ("arrival", "idle", "change", "stuck")) / 8
            g["Weight"] = 2 if not j["Lesson"] and group(j) in self.weak else 1

    def execute(self, args):
        args.study = True
        args.deep = self.arm == "deep"
        args.design = dict(Role=self.role, Arm=self.arm, Phase=self.phase, Weak=self.weak,
                           Rivals={k: v["ID"] for k, v in self.rivals.items()}, Source=source(),
                           Parent=digest(self.parent/"state.pt") if self.parent else None)
        out = args.output
        out.mkdir(parents=True, exist_ok=True)
        with (out / ".lock").open("a") as lock:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            with Worker(args) as worker:
                try:
                    run(args, worker, self)
                except (KeyboardInterrupt, Exception) as exc:
                    event(out, "interrupted" if isinstance(exc, KeyboardInterrupt) else "error", str(exc))
                    raise


def train_args(out, role, arm, phase, games, seed):
    lr = {"fine": ".001", "selfplay": ".003"}.get(phase, ".006")
    args = ["train", str(out), "--games", str(games), "--workers", "8", "--block", "32",
            "--seed", str(seed), "--last-seed", str(199999 if phase == "pilot" else 299999),
            "--roles", role, "--profiles", *PROFILES, "--version", "2", "--lr", lr,
            "--random-seed", "426" if role == "opponent" else "427"]
    if arm in LESSONS:
        args += ["--exercises", arm]
    return options(args)


def fixtures(out, role, subset, count, model=None, rival=None, lesson=None, version=2):
    if subset not in ("Validation", "Test"):
        raise ValueError("Keine Lernpartien in der Auswertung.")
    args = ["collect", str(out), "--subset", subset, "--workers", "8", "--block", "32",
            "--roles", role, "--games", str(8 if lesson else 24*count)]
    if lesson:
        args += ["--lesson", lesson, "--version", str(version), "--seed", "11000" if version == 2 else "10008"]
    else:
        first = 800016 if subset == "Validation" else 900018
        args += ["--profiles", *PROFILES, "--seed", str(first), "--last-seed", str(first + (count//2-1)*20+1)]
    if model:
        args += ["--model", str(model)]
    if rival:
        args += ["--rival-model", str(rival)]
    if subset == "Validation":
        args += ["--discard"]
    return options(args)


def checked(args):
    """Reconstruct every job before accepting a persisted comparison."""
    folder = args.output
    config = read(folder/"config.json")
    nets = {k: read(p)["ID"] for k, p in (("current", args.model), ("previous", args.rival_model)) if p}
    if (config["source"] != identity() or config["command"] != "collect"
            or config["subset"] != args.subset or config["design"]["Source"] != source()
            or any(config[name] != (digest(path) if path else None)
                   for name, path in (("model", args.model), ("rival_model", args.rival_model)))):
        raise ValueError(f"{folder} · Abweichender Prüfstand")
    expected = (j for i in range(args.games // 2) for j in pair(args, i, 0))
    games = []
    for path in sorted(folder.glob("block-*/result.json")):
        block = read(path)
        if block["Models"] != nets or block["Skipped"]:
            raise ValueError(f"{path} · Geänderte Paarungen oder Modelle")
        for game in block["Games"]:
            r = game["Result"]
            j = next(expected, None)
            if (r["Job"] != j or r["Status"] != "done" or not game["Feedback"]
                    or args.model and not r["ModelDecisions"]
                    or not args.lesson and (r["Outcome"] not in ("Sieg", "Niederlage", "Unentschieden")
                        or r["Early"] != (j["Seed"] % 2 == 0) or r["TrenchVictory"] != j["Trenches"]
                        or r["Name"] != ("Beaumont-Hamel", "Pozières")[j["Map"]])
                    or args.lesson and r["Exercise"] not in ("Solved", "Failed")):
                raise ValueError(f"{path} · Abweichende Partie {j}")
            if game["File"] and digest(path.parent/game["File"]) != game["SHA256"]:
                raise ValueError(f"{path} · Abweichendes Einzelprotokoll")
            games.append(dict(r, Feedback=game["Feedback"]))
    if len(games) != args.games:
        raise ValueError(f"{folder} · Unvollständige Serie")
    return games


def collect(args):
    if not (args.output/"summary.json").exists():
        Study(args.roles[0]).execute(args)
    return checked(args)


def metrics(rows):
    def total(field):
        return sum(r["Behaviour"].get(field, r["Feedback"].get(field, r.get(field, 0))) for r in rows)
    n = len(rows)
    free, choices = max(1, total("FreeTicks")), max(1, total("Choices"))
    return dict(Wins=100*sum(r["Outcome"] == "Sieg" for r in rows)/n, Idle=100*total("IdleTicks")/free,
                Arrivals=total("Reached")/n, Avoidable=1000*total("Avoidable")/free,
                Switches=1000*total("Changes")/free, Timely=total("Timely"), Stuck=100*total("Stuck")/choices,
                Wait=100*total("Waits")/choices, LongIdle=100*total("LongIdle")/free)


def validate(out, role, count, model=None):
    rows = collect(fixtures(out/"games", role, "Validation", count, model))
    cells = defaultdict(list)
    for r in rows:
        cells[group(r["Job"])].append(r)
    if len(cells) != 24 or any(len(v) != count for v in cells.values()):
        raise ValueError("Unvollständige Validierung.")
    lessons = {}
    for lesson in LESSONS:
        trials = collect(fixtures(out/lesson, role, "Validation", count, model, lesson=lesson))
        lessons[lesson] = sum(r["Exercise"] == "Solved" for r in trials)
    return dict(Total=metrics(rows), Cells={k: metrics(v) for k, v in cells.items()}, Lessons=lessons)


def rank(role, base, candidate):
    def score(a, b):
        delta = b["Wins"]-a["Wins"]
        if role == "delegated":
            delta += (10*(a["Avoidable"]-b["Avoidable"]) - 3*(b["Idle"]-a["Idle"])
                      + 2*(b["Arrivals"]-a["Arrivals"]))
        return delta
    deficits = {k: score(a, candidate["Cells"][k]) for k, a in base["Cells"].items()}
    weak = sorted(deficits, key=deficits.get)[:6]
    penalty = sum(max(0, -5-d) for d in deficits.values())/24
    bonus = (sum(candidate["Lessons"].values()) - sum(base["Lessons"].values())) if role == "delegated" else 0
    return dict(Score=score(base["Total"], candidate["Total"]) - penalty + bonus,
                Weak=[k for k in weak if deficits[k] < 0])


def segment(path, plan, games, seed, reference, stop_after=None):
    if (path/"validated.json").exists():
        result = read(path/"validated.json")
        if digest(path/result["Checkpoint"]/"weights.json") != result["Weights"]:
            raise ValueError("Geänderter Zwischenstand.")
        return result
    args = train_args(path, plan.role, plan.arm, plan.phase, games, seed)
    args.stop_after = stop_after
    if not (path/"candidate.json").exists():
        plan.execute(args)
    if not (path/"candidate.json").exists():
        return None
    meta = read(path/"candidate.json")
    weights = path/meta["Checkpoint"]/"weights.json"
    if (read(path/"summary.json")["Totals"]["Full"] != games or read(weights)["ID"] != meta["Model"]
            or digest(path/"candidate.onnx") != meta["SHA256"]):
        raise ValueError("Abschnitt unvollständig.")
    count = 4 if plan.phase == "pilot" else 10
    check = validate(path/"validation", plan.role, count, weights)
    result = dict(Role=plan.role, Phase=plan.phase, Arm=plan.arm, Path=path.name, Full=games,
                  Checkpoint=meta["Checkpoint"], Model=meta["Model"], Weights=digest(weights),
                  ONNX=meta["SHA256"], Validation=check, **rank(plan.role, reference, check))
    commit(path/"validated.json", result)
    print("Validiert", path, result["Score"], check["Total"], flush=True)
    return result


def campaign(root, role, pilots_only=False):
    out = root/role
    out.mkdir(exist_ok=True)
    baseline = validate(out/"pilot-classic", role, 4)
    pilots = [segment(out/("pilot-"+arm), Study(role, arm, "pilot"), 500, 100000, baseline) for arm in TRIALS]
    best = max(pilots, key=lambda x: x["Score"])
    commit(out/"pilots.json", dict(Reference=baseline, Results=pilots, Chosen=best["Arm"]))
    if pilots_only:
        return
    baseline = validate(out/"classic", role, 10)
    def checkpoint(result):
        return out/result["Path"]/result["Checkpoint"]
    parent, archive = checkpoint(best), checkpoint(best)
    history = []
    for phase, rounds, games in PHASES:
        if phase == "fine":
            parent = checkpoint(best)
        for i in range(rounds):
            weak = best["Weak"] if phase in ("specialization", "fine") else []
            plan = Study(role, best["Arm"], phase, parent, archive if history else None,
                         checkpoint(best), weak)
            # Disjoint ranges, even when a whole timeout pair has to be replaced.
            seed = 200000 + 5000*len(history)
            result = segment(out/f"{phase}-{i+1}", plan, games, seed, baseline)
            parent = checkpoint(result)
            history.append(result)
            best = max(history, key=lambda x: x["Score"])
            if len(history) >= 4:
                archive = checkpoint(history[-4])
            commit(out/"selection.json", dict(Reference=baseline, Results=history, Best=best))
    if sum(r["Full"] for r in pilots+history) != 150000:
        raise ValueError("Falsche Partienzahl.")
    commit(out/"complete.json", best)


def main():
    parser = argparse.ArgumentParser(description="Getrennte Rollen für #84 trainieren und validieren")
    parser.add_argument("output", type=Path)
    parser.add_argument("--pilots-only", action="store_true")
    args = parser.parse_args()
    root = args.output
    root.mkdir(exist_ok=True, parents=True)
    with (root/".lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        manifest = root/"study.json"
        if manifest.exists():
            if read(manifest)["Source"] != source():
                raise ValueError("Programmstand der Studie geändert.")
        else:
            if any(p.name != ".lock" for p in root.iterdir()):
                raise ValueError("Leeres Verzeichnis für neue Studie erforderlich.")
            commit(manifest, dict(Source=source(), Roles=ROLES, Trials=TRIALS, Phases=PHASES, Start=time.time()))
        for role in ROLES:
            campaign(root, role, True)
        if not args.pilots_only:
            for role in ROLES:
                campaign(root, role)
            commit(root/"complete.json", dict(End=time.time(), Full=300000))


if __name__ == "__main__":
    main()
