"""Local self-play. Only 'train' imports the machine learning dependencies."""
import argparse
import collections
import fcntl
import hashlib
import json
from pathlib import Path
import platform
import resource
import shutil
import statistics
import subprocess
import sys
import time

from series import CHECKS, EXERCISES, MIB, ROOT, Worker, digest, identity, save, series

MAPS = ("Beaumont", "Pozieres")
PROFILES = ("Leicht", "Normal", "Schwer")


def options(argv=None):
    p = argparse.ArgumentParser(description="Wiederholbare Partien mit der regulären Redoubt-Simulation")
    p.add_argument("command", choices=["collect", "train"])
    p.add_argument("output", type=Path)
    p.add_argument("--games", type=int, default=12)
    p.add_argument("--workers", type=int, choices=range(1, 17), default=4)
    p.add_argument("--fresh-process", action="store_true", help="C# für jeden Teilblock neu starten")
    p.add_argument("--schedule", choices=["ordered", "long-first"], default="long-first")
    p.add_argument("--transport", choices=["binary", "json"], help="Übergabe der Trainingsbeispiele")
    p.add_argument("--block", type=int, default=4)
    p.add_argument("--stop-after", type=int, help="nach N fertigen Blöcken kontrolliert anhalten")
    p.add_argument("--seed", type=int)
    p.add_argument("--last-seed", type=int, default=2147483647)
    p.add_argument("--random-seed", type=int, default=426)
    p.add_argument("--maps", nargs="+", choices=MAPS, default=list(MAPS))
    p.add_argument("--modes", nargs="+", choices=["HQ", "Graben"], default=["HQ", "Graben"])
    p.add_argument("--roles", nargs="+", choices=["opponent", "delegated"], default=["opponent", "delegated"])
    p.add_argument("--profiles", nargs="+", choices=PROFILES, default=["Normal"])
    p.add_argument("--rival-profile", choices=PROFILES)
    p.add_argument("--side", choices=["Blue", "Gold", "both"], default="both")
    p.add_argument("--subset", choices=["Training", "Validation", "Test"], default="Training")
    p.add_argument("--lesson", choices=EXERCISES)
    p.add_argument("--version", type=int, default=1)
    p.add_argument("--no-opponent", action="store_true")
    p.add_argument("--exercises", nargs="+", choices=EXERCISES)
    p.add_argument("--model", type=Path, help="eingefrorene weights.json für collect")
    p.add_argument("--rival-model", type=Path)
    p.add_argument("--max-ticks", type=int, default=7200)
    p.add_argument("--memory-mib", type=int, default=3072)
    p.add_argument("--disk-mib", type=int, default=4096)
    p.add_argument("--keep", action="store_true", help="auch beim Training alle Entscheidungsprotokolle aufheben")
    p.add_argument("--discard", action="store_true", help="auch bei collect nach Verdichtung freigeben")
    p.add_argument("--device", choices=["cpu", "mps"], default="cpu")
    p.add_argument("--batch", type=int, default=1024)
    p.add_argument("--lr", type=float, default=0.01)
    p.add_argument("--switch-cost", type=float, default=0.0)
    p.add_argument("--checks", action="store_true", help="feste Regelprüfungen separat ausführen")
    a = p.parse_args(argv)
    a.maps_catalog = list(MAPS)
    a.sides = ["Blue", "Gold"] if a.side == "both" else [a.side]
    if a.lesson and a.version == 2 and (a.seed is None or not 11000 <= a.seed < 11032):
        p.error("Die zweite Übungsserie benötigt einen eigenen Startwert von 11000 bis 11031.")
    if a.seed is None:
        a.seed = 10008 if a.lesson else 20000
    if not (1 <= a.block <= 256 and a.games >= 1 and a.games % len(a.sides) == a.block % len(a.sides) == 0):
        p.error("Spiele und Blockgröße (1–256) müssen ganze Seitenpaare enthalten.")
    if a.stop_after is not None and a.stop_after < 1:
        p.error("--stop-after benötigt eine positive Blocknummer.")
    if not ((10008 if a.lesson else 20000) <= a.seed <= a.last_seed <= 2147483647):
        p.error("Ungültiger Bereich oder reservierter Startwert.")
    if any(len(x) != len(set(x)) for x in [a.profiles, a.maps, a.roles, a.modes, a.exercises or []]):
        p.error("Keine doppelten Einträge in der Auswahl.")
    if not 0 <= a.switch_cost <= 0.1 or not 1 <= a.batch <= 8192 or not 0 < a.lr <= 0.1:
        p.error("Ungültige Lernparameter.")
    if not 1 <= a.max_ticks <= 100000 or not 1 <= a.disk_mib or not 256 <= a.memory_mib <= 8192:
        p.error("Ungültige Grenze für Zeit, Speicher oder Plattenplatz.")
    if a.command == "train" and (a.subset != "Training" or a.model or a.rival_model or a.lesson):
        p.error("Training nur mit vollständigen Trainingspartien. Für zusätzliche Lagen --exercises verwenden.")
    if (a.command == "collect" and (a.exercises or a.keep)) or (a.no_opponent and not a.lesson):
        p.error("Übungen für collect über --lesson auswählen.")
    if a.keep and a.discard:
        p.error("Nur eine Option für die Aufbewahrung wählen.")
    if not a.transport:
        a.transport = "binary" if a.command == "train" and not a.keep else "json"
    if a.transport == "binary" and (a.command != "train" or a.keep):
        p.error("Binärübergabe nur beim Training ohne --keep möglich.")
    return a


def size(path):
    return sum(f.stat().st_size for f in path.rglob("*") if f.is_file())


def event(out, kind, detail):
    with (out / "events.jsonl").open("a") as f:
        print(json.dumps(dict(Time=time.time(), Kind=kind, Detail=detail), ensure_ascii=False), file=f)


def initialize(a):
    out = a.output
    config = {k: v for k, v in vars(a).items()
              if k not in ("output", "stop_after", "workers", "disk_mib", "memory_mib", "device",
                           "schedule", "fresh_process")}
    for name in ("model", "rival_model"):
        if config[name]:
            config[name] = digest(config[name])
    config["source"] = identity()
    path = out / "config.json"
    if path.exists():
        if json.loads(path.read_text()) != config:
            raise ValueError("Konfiguration, Programmstand oder Modell weicht vom gespeicherten Lauf ab.")
    else:
        if any(f.name != ".lock" for f in out.iterdir()):
            raise ValueError("Neues, leeres Laufverzeichnis wählen.")
        save(out / "config.tmp", config)
        (out / "config.tmp").rename(path)
    event(out, "start", dict(Platform=platform.platform(), Workers=a.workers, Device=a.device,
                             Schedule=a.schedule, FreshProcess=a.fresh_process,
                             MemoryMiB=a.memory_mib, DiskMiB=a.disk_mib,
                             Commit=subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True,
                                                   capture_output=True).stdout.strip()))
    if a.checks:
        for name in ("zielwahl", "spiele", "uebungsheft"):
            report = out / f"check-{name}.log"
            if report.exists():
                continue
            with report.with_suffix(".tmp").open("w") as f:
                subprocess.run(["dotnet", str(CHECKS), "--" + name], check=True, stdout=f)
            report.with_suffix(".tmp").rename(report)


def summary(out, total):
    started = time.monotonic()
    rows = collections.defaultdict(collections.Counter)
    phases = collections.Counter()
    durations = []
    for path in sorted(out.glob("block-*/result.json")):
        data = json.loads(path.read_text())
        phases["SimulationWallSeconds"] += data["SimulationSeconds"]
        for field in ("StartupSeconds", "PlaySeconds", "ExchangeSeconds"):
            phases[field] += data[field]
        phases["SimulationPeakBytes"] = max(phases["SimulationPeakBytes"], data["PeakBytes"])
        phases["TrainerPeakBytes"] = max(phases["TrainerPeakBytes"], data["TrainerPeakBytes"])
        if "Training" in data:
            for name in ("LearnSeconds", "SaveSeconds", "ReadSeconds", "Examples", "Changed", "Probes"):
                phases[name] += data["Training"][name]
        for g in data["Games"]:
            r = g["Result"]
            j = r["Job"]
            for name in ("TotalMs", "SimulationMs", "WriteMs", "InferenceMs", "AuditMs", "AllocatedBytes", "Bytes"):
                phases[name] += g[name]
            for name in ("Paths", "Views", "Visibility"):
                phases[name+"Ms"] += g[name]["Milliseconds"]
                phases[name+"Calls"] += g[name]["Calls"]
            if not j["Lesson"]:
                durations.append(g["TotalMs"])
            role = "delegated" if j["Delegated"] else "opponent"
            key = "/".join([j["Set"], j["Lesson"] or r["Name"], "Graben" if r["TrenchVictory"] else "HQ",
                            j["Profile"], j["RivalProfile"], role, j["Side"], j["Model"], j["Rival"]])
            row = rows[key]
            row["Games"] += 1
            row[r["Outcome"] or r["Exercise"]] += 1
            for field in ("Tick", "Count", "ModelDecisions", "Deviations", "Waits", "Own", "Rival"):
                row[field] += r[field]
            row["NoModel"] += r["ModelDecisions"] == 0
            row["NoChoice"] += r["Alternatives"] == 0
            row["SolvedExercises"] += r["Exercise"] == "Solved"
            for field in ("IdleTicks", "FreeTicks", "Changes", "Reached"):
                row[field] += r["Behaviour"][field]
    if total["Full"]:
        phases["MedianMs"] = statistics.median(durations)
        phases["P95Ms"] = (statistics.quantiles(durations, n=20, method="inclusive")[-1]
                           if len(durations) > 1 else durations[0])
        phases["Estimate100kHours"] = total["Seconds"] / total["Full"] * 100000 / 3600
        phases["Estimate100kMiB"] = size(out) / MIB / total["Full"] * 100000
    phases["ReportSeconds"] = time.monotonic() - started
    save(out / "summary.json", dict(Totals=total, Phases=phases, Groups=rows))


def run(a, worker, study=None):
    wall = time.monotonic()
    out = a.output
    initialize(a)
    blocks = sorted(out.glob("block-*"))
    generation = len(blocks)
    previous = blocks[-1] if blocks else None
    if previous and previous.name != f"block-{generation:07d}":
        raise ValueError("Lücke in den abgeschlossenen Blöcken.")
    total = dict(Full=0, Exercises=0, Checks=len(list(out.glob("check-*.log"))), Timeouts=0, Cursor=0, Seconds=0)
    if previous:
        total = json.loads((previous / "result.json").read_text())["Totals"]
    stage = out / ".partial"
    if stage.exists():
        event(out, "discard-partial", generation + 1)
        shutil.rmtree(stage)
    nets = {}
    trainer = None
    if a.command == "train":
        from learn import Trainer
        schema = worker.start()
        if study:
            schema = study.schema(schema)
            previous = previous or study.parent
        trainer = Trainer(a, previous, schema)
    else:
        for key, file in (("current", a.model), ("previous", a.rival_model)):
            if file:
                net = json.loads(file.read_text())
                identifier = net.pop("ID")
                if identifier != hashlib.sha256(json.dumps(net, sort_keys=True, allow_nan=False).encode()).hexdigest():
                    raise ValueError("Prüfsumme der Gewichte stimmt nicht.")
                nets[key] = dict(net, ID=identifier)
    used = size(out)
    counter = "Exercises" if a.lesson else "Full"
    while total[counter] < a.games:
        start = time.monotonic() - worker.startup
        remaining = min(a.disk_mib * MIB - used, shutil.disk_usage(out).free - 128 * MIB)
        if remaining < 2*MIB:
            raise ValueError("Plattenbudget erschöpft. Mit größerem --disk-mib fortsetzen.")
        needed = min(a.block, a.games - total[counter])
        stage.mkdir()
        if trainer:
            nets = trainer.networks()
            if study:
                nets = study.opponents(nets["current"])
        data = series(a, generation, total["Cursor"], needed, stage, nets, remaining - MIB,
                      lambda kind, detail: event(out, kind, detail), worker, study.pairing if study else None)
        data["Workers"] = a.workers
        data["Schedule"] = a.schedule
        data["FreshProcess"] = a.fresh_process
        data["Models"] = {name: model["ID"] for name, model in nets.items()}
        if study:
            study.prepare(data)
        if trainer:
            data["Training"] = trainer.update(stage, data, generation + 1)
        total["PeakDiskBytes"] = max(total.get("PeakDiskBytes", 0), used + data["PeakGameBytes"], used + size(stage))
        for g in data["Games"]:
            if a.discard or trainer and not a.keep:
                (stage / g["File"]).unlink()
                g["File"] = None
            total["Exercises" if g["Result"]["Job"]["Lesson"] else "Full"] += 1
        total["Cursor"] = data["Cursor"]
        total["Timeouts"] += sum(g["Status"] == "timeout" for g in data["Skipped"])
        total["Seconds"] += time.monotonic() - start
        data["Totals"] = total
        data["TrainerPeakBytes"] = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
        if data["TrainerPeakBytes"] + data["PeakBytes"] > a.memory_mib*MIB:
            raise ValueError("Speichergrenze überschritten.")
        save(stage / "result.json", data)
        amount = size(stage)
        if amount > remaining:
            raise ValueError("Block überschreitet das Plattenbudget.")
        generation += 1
        previous = out / f"block-{generation:07d}"
        stage.rename(previous)
        used += amount
        total["PeakDiskBytes"] = max(total["PeakDiskBytes"], used)
        done = total[counter]
        rate = done / total["Seconds"]
        print(f"Block {generation} · {done}/{a.games} · {rate:.2f} Partien/s · "
              f"Rest {(a.games-done)/rate:.0f} s · Simulation {data['PeakBytes']/MIB:.0f} MiB · "
              f"Trainer {data['TrainerPeakBytes']/MIB:.0f} MiB · Platte {used/MIB:.1f} MiB · "
              f"Übungen {total['Exercises']} · Prüfungen {total['Checks']} · Zeitgrenze {total['Timeouts']}", flush=True)
        if a.stop_after and generation >= a.stop_after and done < a.games:
            event(out, "stop", dict(Generation=generation, WallSeconds=time.monotonic()-wall))
            return
    worker.close()
    summary(out, total)
    started = time.monotonic()
    if trainer:
        trainer.export(out, previous)
    export_seconds = time.monotonic() - started
    disk = size(out)
    event(out, "complete", dict(total, ExportSeconds=export_seconds, DiskBytes=disk,
                                PeakDiskBytes=max(total["PeakDiskBytes"], disk),
                                PythonPeakBytes=resource.getrusage(resource.RUSAGE_SELF).ru_maxrss,
                                WallSeconds=time.monotonic() - wall))


if __name__ == "__main__":
    args = options()
    args.output.mkdir(parents=True, exist_ok=True)
    with (args.output / ".lock").open("a") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            sys.exit("Dieses Laufverzeichnis wird bereits verwendet.")
        try:
            with Worker(args) as worker:
                run(args, worker)
        except (KeyboardInterrupt, Exception) as exc:
            if (args.output / "config.json").exists():
                event(args.output, "interrupted" if isinstance(exc, KeyboardInterrupt) else "error", str(exc))
            raise
