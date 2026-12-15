"""Integration tests with the real Release worker, offline after setup."""
import gzip
import json
from pathlib import Path
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest

from series import EXERCISES, ROOT, digest, pair, seed_at
from throughput import verify


def blocks(path):
    return [json.loads(p.read_text()) for p in sorted(path.glob("block-*/result.json"))]


def histories(path):
    return [(g["Result"], g["SHA256"]) for block in blocks(path) for g in block["Games"]]


class SeriesTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def invoke(self, name, *options, command="collect", ok=True):
        path = self.root / name
        call = [sys.executable, str(ROOT / "Training/run.py"), command, str(path), *options]
        proc = subprocess.run(call, capture_output=True, text=True)
        self.assertEqual(proc.returncode == 0, ok, proc.stdout + proc.stderr)
        return path

    def test_partition(self):
        for start in range(20000, 20020):
            samples = set()
            for subset in ("Training", "Validation", "Test"):
                values = [seed_at(n, subset, start, 1000000) for n in range(500)]
                self.assertEqual(sorted(set(values)), values)
                self.assertGreaterEqual(values[0], start)
                self.assertTrue(samples.isdisjoint(values))
                samples.update(values)
        for args in (["--seed", "1916"], ["--lesson", "hinterhalt"], ["--lesson", "umweg", "--seed", "10000"],
                     ["--games", "3"], ["--lesson", "wettlauf", "--version", "2"]):
            self.invoke("invalid", *args, ok=False)
        self.invoke("excluded", "--subset", "Validation", command="train", ok=False)
        self.invoke("held-out", "--subset", "Test", command="train", ok=False)
        self.invoke("binary-collect", "--transport", "binary", ok=False)
        self.invoke("binary-keep", "--transport", "binary", "--keep", command="train", ok=False)
        self.invoke("space", "--disk-mib", "1", ok=False)

    def test_large_plan(self):
        # Validate the schedule independently of the long release experiment.
        args = SimpleNamespace(command="train", lesson=None, maps=["Beaumont", "Pozieres"],
                               profiles=["Leicht", "Normal", "Schwer"], roles=["opponent", "delegated"],
                               modes=["HQ", "Graben"], sides=["Blue", "Gold"], rival_profile=None,
                               subset="Training", seed=20000, last_seed=99999, random_seed=426, no_opponent=False)
        args.maps_catalog = args.maps
        used = set()
        for i in range(50000):
            left, right = pair(args, i, i//16)
            self.assertEqual(left["Pair"], right["Pair"])
            self.assertEqual(left["Seed"], right["Seed"])
            self.assertLess(left["Seed"] % 20, 16)
            for job in (left, right):
                used.add(tuple(job[k] for k in ("Map", "Trenches", "Delegated", "Profile", "Seed", "Side")))
        self.assertEqual(len(used), 100000)

    def test_parallel_recovery(self):
        for lesson in ("wettlauf", "umweg", None):
            case = lesson or "full"
            options = ["--games", "4", "--block", "2"]
            if lesson:
                options += ["--lesson", lesson, "--version", "1"]
            else:
                options += ["--modes", "Graben"]
            single = self.invoke(case+"-one", *options, "--workers", "1")
            parallel = self.invoke(case+"-many", *options, "--workers", "4")
            out = self.invoke(case, *options, "--workers", "2", "--stop-after", "1")
            self.assertEqual(len(histories(out)), 2)
            (out / ".partial").mkdir()
            (out / ".partial/incomplete").write_bytes(b"partial")
            self.invoke(case, *options, "--workers", "1", "--schedule", "ordered", "--fresh-process")
            self.assertEqual(histories(single), histories(out))
            self.assertEqual(histories(single), histories(parallel))
            keys = {(r["Job"]["Pair"], r["Job"]["Side"]) for r, _ in histories(out)}
            self.assertEqual(len(keys), 4)
            self.assertFalse((out / ".partial").exists())
            totals = blocks(out)[-1]["Totals"]
            self.assertEqual((totals["Full"], totals["Exercises"]), (0, 4) if lesson else (4, 0))
            self.invoke(case, *options, "--seed", "20050", ok=False)
            self.assertEqual(histories(single), histories(out))

    def test_timeout(self):
        out = self.invoke("time", "--games", "2", "--max-ticks", "1", ok=False)
        events = [json.loads(line) for line in (out / "events.jsonl").read_text().splitlines()]
        self.assertTrue(any(event["Kind"] == "timeout" for event in events))
        self.assertFalse(blocks(out))
        recovered = self.invoke("replacement", "--subset", "Validation", "--roles", "opponent",
                                "--games", "2", "--max-ticks", "1100")
        result = blocks(recovered)[0]
        self.assertEqual(result["Totals"]["Timeouts"], 2)
        self.assertEqual(result["Totals"]["Full"], 2)
        self.assertEqual({r["Job"]["Pair"] for r, _ in histories(recovered)}, {1})

    def test_transport_parity(self):
        # Cross file and batch boundaries, with both learning sides, an
        # older opponent, non-integer rewards and a nonzero switching cost.
        options = ["--games", "12", "--block", "4", "--batch", "97", "--switch-cost", "0.05",
                   "--exercises", *EXERCISES[:3]]
        binary = self.invoke("binary", *options, "--workers", "4", command="train")
        audit = self.invoke("json", *options, "--workers", "1", "--keep", "--fresh-process",
                            "--schedule", "ordered", command="train")
        self.assertFalse(list(binary.rglob("*.bin")))
        self.assertGreater(verify(audit, binary)[0], 0)
        for i, (fast, full) in enumerate(zip(blocks(binary), blocks(audit), strict=True)):
            self.assertEqual(fast["Models"], full["Models"])
            for key in ("After", "Examples", "Loss", "MaxError"):
                self.assertEqual(fast["Training"][key], full["Training"][key])
            self.assertEqual(fast["StartupSeconds"] > 0, i == 0)
            self.assertGreater(full["StartupSeconds"], 0)
            for left, right in zip(fast["Games"], full["Games"], strict=True):
                self.assertEqual(left["Result"], right["Result"])
                self.assertEqual(left["DecisionSHA256"], right["DecisionSHA256"])
                self.assertTrue(left["Binary"] and left["File"] is None)
                self.assertTrue(not right["Binary"] and right["File"].endswith(".jsonl.gz"))
        report = json.loads((binary / "summary.json").read_text())
        phases = report["Phases"]
        self.assertAlmostEqual(phases["SimulationWallSeconds"],
                               phases["StartupSeconds"]+phases["PlaySeconds"]+phases["ExchangeSeconds"])
        self.assertAlmostEqual(phases["TotalMs"], sum(phases[name] for name in
                               ("SimulationMs", "WriteMs", "InferenceMs", "AuditMs")))
        self.assertGreaterEqual(phases["P95Ms"], phases["MedianMs"])
        for name in ("ViewsMs", "PathsMs", "VisibilityMs", "AllocatedBytes", "SimulationPeakBytes"):
            self.assertGreater(phases[name], 0)
        self.assertGreater(report["Totals"]["PeakDiskBytes"], 0)
        result = binary / "block-0000002/result.json"
        changed = json.loads(result.read_text())
        changed["Games"][0]["DecisionSHA256"] = "wrong"
        result.write_text(json.dumps(changed))
        with self.assertRaises(ValueError):
            verify(audit, binary)

    def test_learning(self):
        options = ["--games", "12", "--block", "4", "--modes", "Graben", "--exercises", *EXERCISES[:3]]
        straight = self.invoke("straight", *options, "--workers", "4", command="train")
        out = self.invoke("restart", *options, "--workers", "1", "--stop-after", "1", command="train")
        self.invoke("restart", *options, "--workers", "4", command="train")
        self.assertEqual(histories(out), histories(straight))
        self.assertEqual(digest(out / "candidate.onnx"), digest(straight / "candidate.onnx"))
        self.assertFalse(list(out.rglob("*.gz")))
        phases = json.loads((out / "summary.json").read_text())["Phases"]
        self.assertGreater(phases["ReportSeconds"], 0)
        end = json.loads((out / "events.jsonl").read_text().splitlines()[-1])
        self.assertEqual(end["Kind"], "complete")
        self.assertGreater(end["Detail"]["ExportSeconds"], 0)
        self.assertGreater(end["Detail"]["DiskBytes"], 0)
        report = json.loads((out / "candidate.json").read_text())
        self.assertEqual(report["SHA256"], digest(out / "candidate.onnx"))
        self.assertLessEqual(max(report["MaxErrors"]), report["Tolerance"])
        self.assertFalse(report["Release"])
        stages = blocks(out)
        self.assertEqual([x["Training"]["Generation"] for x in stages], [1, 2, 3])
        self.assertEqual(len({x["Training"]["After"] for x in stages}), 3)
        self.assertGreater(sum(x["Training"]["Changed"] for x in stages), 0)
        self.assertEqual(stages[-1]["Totals"]["Exercises"], 18)
        rows = [r for r, _ in histories(out)]
        self.assertEqual({r["Job"]["Rival"] for r in rows}, {"classic", "current", "previous"})
        self.assertTrue(all(r["Alternatives"] and r["ModelDecisions"] for r in rows if r["Job"]["Lesson"]))
        self.assertTrue(any(r["Deviations"] for r in rows if r["Job"]["Delegated"]))
        self.assertTrue(any(r["Deviations"] for r in rows if not r["Job"]["Delegated"]))
        # Same initial position, profile and seed. The new choices must also
        # change the simulated trajectory, independently of the final score.
        classic = self.invoke("reference", "--games", "4", "--modes", "Graben")
        self.assertTrue(any(a["Trajectory"] != b["Trajectory"] for (a, _), b in zip(histories(classic), rows)))
        compare = self.invoke("compare", "--subset", "Validation", "--model",
                              str(out / "block-0000003/weights.json"), "--games", "2", "--lesson", "umweg")
        for path in compare.rglob("*.gz"):
            with gzip.open(path) as f:
                records = [json.loads(line) for line in f]
            self.assertEqual(records[-1]["Result"]["Job"]["Set"], "Validation")
            self.assertTrue(records[:-1])
            for row in records[:-1]:
                self.assertNotIn("Reward", row["Choice"])
                self.assertEqual(row["Selected"], row["Probabilities"].index(max(row["Probabilities"])))
        (out / "block-0000003/state.pt").write_bytes(b"corrupt")
        self.invoke("restart", *options, command="train", ok=False)


if __name__ == "__main__":
    unittest.main()
