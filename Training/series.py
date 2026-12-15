"""Plan paired, reproducible games and run the headless C# simulation."""
import hashlib
import itertools
import json
import os
from pathlib import Path
import subprocess
import time

ROOT = Path(__file__).resolve().parents[1]
CHECKS = ROOT / "Checks/bin/Release/net10.0/Checks.dll"
EXERCISES = ("umweg", "wettlauf", "infanteriemassenangriff", "beaumont-abschnitte")
MIB = 1024**2


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def identity():
    files = [CHECKS, CHECKS.with_name("Core.dll"),
             *(ROOT / "Training" / name for name in ("series.py", "run.py", "learn.py", "requirements.txt"))]
    return {f.name: digest(f) for f in files}


def save(path, data):
    path.write_text(json.dumps(data, indent=2, allow_nan=False, ensure_ascii=False) + "\n")


class Worker:
    """One synchronous request per block, always with a fresh set of weights."""
    def __init__(self, args):
        self.args = args
        self.process = None
        self.startup = self.play = 0.

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc_value, traceback):
        self.close(abort=exc_type is not None)

    def start(self):
        start = time.monotonic()
        self.process = subprocess.Popen(
            ["dotnet", str(CHECKS), "--selfplay", "--stream"], text=True,
            stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            env={**os.environ, "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
                 "DOTNET_GCHeapHardLimit": f"{self.args.memory_mib * MIB:x}"})
        schema = self.receive()
        self.startup += time.monotonic() - start
        return schema

    def receive(self):
        line = self.process.stdout.readline()
        if not line:
            raise RuntimeError(f"Simulation abgebrochen ({self.process.wait()})")
        return json.loads(line)

    def close(self, abort=False):
        if self.process is not None:
            with self.process as process:
                self.process = None
                # EOF ends a healthy worker. On interruption stop an unfinished
                # request before the coordinator releases its directory lock.
                if abort and process.poll() is None:
                    process.terminate()
            if not abort and process.returncode:
                raise RuntimeError(f"Simulation abgebrochen ({process.returncode})")

    def simulate(self, stage, games, models, remaining):
        if remaining < MIB:
            raise ValueError("Zu wenig Platz im Plattenbudget.")
        if self.process is None:
            self.start()
        args = self.args
        request = dict(Games=games, Models=models, Directory=str(stage.resolve()), Workers=args.workers,
                       LongFirst=args.schedule == "long-first", Binary=args.transport == "binary",
                       Study=getattr(args, "study", False), MaxTicks=args.max_ticks,
                       BytesPerGame=remaining // max(1, len(games)), MemoryMiB=args.memory_mib)
        print(json.dumps(request, allow_nan=False), file=self.process.stdin, flush=True)
        result = self.receive()
        self.play += result["PlaySeconds"]
        if args.fresh_process:
            self.close()
        return result


def simulate(stage, games, models, args, remaining):
    """Replay saved jobs with the original one-shot API and full JSON diagnostics."""
    from types import SimpleNamespace
    replay = SimpleNamespace(workers=args.workers, max_ticks=args.max_ticks, memory_mib=args.memory_mib,
                             schedule="ordered", transport="json", fresh_process=False)
    with Worker(replay) as worker:
        return worker.simulate(stage, games, models, remaining)


def seed_at(index, subset, first, last, exercise=False, version=1):
    """Fixed membership independent of filters, game count, side or worker."""
    if exercise:
        start, stop = {"Training": (10008, 10032), "Validation": (10032, 10036),
                       "Test": (10036, 10040)}[subset]
        if version == 2:
            start, stop = start + 992, stop + 992
        seed = max(first, start) + index
        if seed >= stop:
            raise ValueError("Keine weiteren freigegebenen Übungsvarianten.")
    else:
        lo, hi = {"Training": (0, 16), "Validation": (16, 18), "Test": (18, 20)}[subset]
        width = hi - lo
        group, offset = divmod(first, 20)
        position = min(width, max(0, offset - lo)) + index
        seed = (group + position // width) * 20 + lo + position % width
    if seed > last:
        raise ValueError("Startwertbereich ausgeschöpft. Größeren Bereich vorsehen.")
    return seed


def pair(args, index, generation, extra=None):
    """Only learning games can sample actions. A pair always shares its subset."""
    lesson = extra or args.lesson
    train = args.command == "train"
    model = "current" if train or args.model else "classic"
    if lesson:
        role = "delegated"
        map_id = -1
        mode = "HQ" if lesson == "umweg" else "Graben"
        # A profile cannot vary the layout of an opponent-free exercise.
        profiles = args.profiles
        if args.no_opponent or lesson == "umweg" or args.rival_profile:
            profiles = [args.rival_profile or profiles[0]]
        profile = profiles[index % len(profiles)]
        n = index // len(profiles)
        if extra:
            seed = (11000 if args.version == 2 else 10008) + generation % 24
        else:
            seed = seed_at(n, args.subset, args.seed, args.last_seed, True, args.version)
    else:
        cases = [(site, mode, role, profile)
                 for site, mode, role in itertools.product(args.maps, args.modes, args.roles)
                 for profile in ([args.rival_profile] if role == "delegated" and args.rival_profile else args.profiles)]
        group, case = divmod(index, len(cases))
        site, mode, role, profile = cases[case]
        map_id = args.maps_catalog.index(site)
        # Rotate the parity of openings across the board, then reverse for
        # the next round. No pair can reuse an earlier (case,seed).
        n = (group // 2) * 2 + ((group + case) % 2)
        if n > group and seed_at(n, args.subset, args.seed, 2**32) > args.last_seed:
            n = group
        elif n < group:
            # The preceding round may have exhausted the range on an odd length.
            seed_at(group, args.subset, args.seed, args.last_seed)
        seed = seed_at(n, args.subset, args.seed, args.last_seed)
    rival = "classic"
    if train and not lesson:
        rivals = ["current", "classic", "previous"] if generation else ["current", "classic"]
        rival = rivals[(index + (group if len(cases) % 3 == 0 else 0)) % len(rivals)]
    elif args.rival_model and not lesson:
        rival = "previous"
    for side in args.sides:
        key = f"{args.random_seed}/{index}/{seed}/{side}/{lesson}"
        policy_seed = int(hashlib.sha256(key.encode()).hexdigest()[:7], 16)
        yield dict(Pair=index, Side=side, Seed=seed, PolicySeed=policy_seed, Map=map_id,
                   Trenches=mode == "Graben", Profile=profile, RivalProfile=args.rival_profile or profile,
                   Delegated=role == "delegated", Model=model, Rival=rival, Explore=train, Set=args.subset,
                   Lesson=lesson, Version=args.version if lesson else 0,
                   Unbound=lesson == "infanteriemassenangriff",
                   NoOpponent=lesson == "umweg" or args.no_opponent)


def series(args, generation, cursor, needed, stage, networks, remaining, failure, worker, pairing=None):
    """A timeout retires the whole pair. Never train on a one-sided remainder."""
    # Training reads the schema at startup before constructing the first model.
    started = time.monotonic() - worker.startup
    pairing = pairing or pair
    good, skipped = [], []
    peak = 0
    used = peak_files = 0
    size = len(args.sides)
    for attempt in range(5):
        count = (needed - len(good)) // size
        games = [job for i in range(cursor, cursor + count) for job in pairing(args, i, generation)]
        cursor += count
        path = stage / f"part-{attempt}"
        path.mkdir()
        data = worker.simulate(path, games, networks, remaining - used)
        peak = max(peak, data["PeakBytes"])
        # A timed-out pair is removed before the next request.
        peak_files = max(peak_files, used + sum(g.get("Bytes", 0) for g in data["Games"]))
        for batch in range(0, len(games), size):
            group = data["Games"][batch:batch+size]
            errors = [g["Result"] for g in group if g["Result"]["Status"] == "error"]
            if errors:
                failure("error", errors)
                raise ValueError(errors[0]["Error"])
            if any(g["Result"]["Status"] == "timeout" for g in group):
                for game in group:
                    (path / game["File"]).unlink()
                    skipped.append(game["Result"])
                failure("timeout", [g["Result"] for g in group])
                continue
            for game in group:
                game["File"] = str(Path(path.name) / game["File"])
                good.append(game)
                used += game["Bytes"]
        if len(good) == needed:
            break
    else:
        raise ValueError("Zu viele Zeitüberschreitungen. Diagnose im Ereignisprotokoll.")
    if args.exercises:
        path = stage / "exercises"
        path.mkdir()
        games = [job for lesson in args.exercises for job in pairing(args, generation, generation, lesson)]
        data = worker.simulate(path, games, networks, remaining - used)
        peak = max(peak, data["PeakBytes"])
        for game in data["Games"]:
            if game["Result"]["Status"] != "done":
                failure("exercise", game["Result"])
                raise ValueError("Übung fehlgeschlagen.")
            game["File"] = str(Path(path.name) / game["File"])
            good.append(game)
    for game in good:
        game["SHA256"] = digest(stage / game["File"])
    elapsed = time.monotonic() - started
    startup, play = worker.startup, worker.play
    worker.startup = worker.play = 0.
    return dict(Games=good, Skipped=skipped, Cursor=cursor, PeakBytes=peak,
                PeakGameBytes=max(peak_files, sum(g["Bytes"] for g in good)),
                Schema=data["Version"], Features=data["Features"],
                StartupSeconds=startup, PlaySeconds=play, ExchangeSeconds=elapsed-startup-play,
                SimulationSeconds=elapsed)
