"""Plan paired, reproducible games and run the headless C# simulation."""
import hashlib
import itertools
import json
import os
from pathlib import Path
import resource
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


def simulate(stage, games, models, args, remaining):
    if remaining < MIB:
        raise ValueError("Zu wenig Platz im Plattenbudget.")
    request = dict(Games=games, Models=models, Workers=args.workers, MaxTicks=args.max_ticks,
                   BytesPerGame=remaining // max(1, len(games)), MemoryMiB=args.memory_mib)
    run = subprocess.run(["dotnet", str(CHECKS), "--selfplay"], text=True, cwd=stage,
                         input=json.dumps(request, allow_nan=False), capture_output=True,
                         env={**os.environ, "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
                              "DOTNET_GCHeapHardLimit": f"{args.memory_mib * MIB:x}"})
    if run.returncode:
        raise RuntimeError(run.stderr.strip() or f"Simulation abgebrochen ({run.returncode})")
    result = json.loads(run.stdout)
    # macOS returns bytes, including for the high-water mark of child processes.
    result["PeakBytes"] = max(result["PeakBytes"], resource.getrusage(resource.RUSAGE_CHILDREN).ru_maxrss)
    return result


def seed_at(index, subset, first, last, exercise=False):
    """Fixed membership independent of filters, game count, side or worker."""
    if exercise:
        start, stop = {"Training": (10008, 10032), "Validation": (10032, 10036),
                       "Test": (10036, 10040)}[subset]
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
            seed = 10008 + generation % 24
        else:
            seed = seed_at(n, args.subset, args.seed, args.last_seed, True)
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


def series(args, generation, cursor, needed, stage, networks, remaining, failure):
    """A timeout retires the whole pair. Never train on a one-sided remainder."""
    started = time.monotonic()
    good, skipped = [], []
    peak = 0
    used = 0
    size = len(args.sides)
    for attempt in range(5):
        count = (needed - len(good)) // size
        games = [job for i in range(cursor, cursor + count) for job in pair(args, i, generation)]
        cursor += count
        path = stage / f"part-{attempt}"
        path.mkdir()
        data = simulate(path, games, networks, args, remaining - used)
        peak = max(peak, data["PeakBytes"])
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
        games = [job for lesson in args.exercises for job in pair(args, generation, generation, lesson)]
        data = simulate(path, games, networks, args, remaining - used)
        peak = max(peak, data["PeakBytes"])
        for game in data["Games"]:
            if game["Result"]["Status"] != "done":
                failure("exercise", game["Result"])
                raise ValueError("Übung fehlgeschlagen.")
            game["File"] = str(Path(path.name) / game["File"])
            good.append(game)
    for game in good:
        game["SHA256"] = digest(stage / game["File"])
    return dict(Games=good, Skipped=skipped, Cursor=cursor, PeakBytes=peak,
                Schema=data["Version"], Features=data["Features"],
                SimulationSeconds=time.monotonic() - started)
