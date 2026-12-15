"""Tests for the frozen fixture set and the paired confidence intervals."""
from collections import Counter
import csv
from pathlib import Path
import tempfile
import unittest

import numpy as np

from evaluate import LESSONS, RUNS, fixtures, interval, load_run, measures, report, samples
from rules import paired
from series import save


class EvaluationTests(unittest.TestCase):
    def test_rule_comparison(self):
        games = [dict(Seed=960018, Name="Beaumont-Hamel", TrenchVictory=False, Profile="Leicht",
                      Side="Blue", Delegated=own, Revised=revised, Outcome="Sieg", Trajectory="same")
                 for own in (False, True) for revised in (False, True)]
        series = paired(games, 960018)
        self.assertEqual(next(series), tuple(games[:2]))
        self.assertEqual(next(series), tuple(games[2:]))
        with self.assertRaises(ValueError):
            next(series)  # The remaining fixtures are missing.
        with self.assertRaisesRegex(ValueError, "Abweichende Partie"):
            next(paired(games[1:], 960018))
        with self.assertRaisesRegex(ValueError, "HQ-Gefecht"):
            list(paired([*games[:3], dict(games[3], Trajectory="changed")], 960018))

    def test_schedule(self):
        games = list(fixtures(None, True, None))
        self.assertEqual(len(games), 4800)
        keys = {(g["Map"], g["Trenches"], g["Delegated"], g["Profile"], g["Side"], g["Seed"])
                for g in games}
        self.assertEqual(len(keys), 4800)
        self.assertEqual(Counter(g["Seed"] for g in games),
                         {s: 48 for s in range(20018, 21000) if s % 20 >= 18})
        for g in games:
            self.assertFalse(g["Explore"])
            self.assertEqual((g["Set"], g["Model"], g["Rival"]), ("Test", "current", "classic"))
            self.assertEqual(g["Profile"], g["RivalProfile"])
        for lesson in LESSONS:
            jobs = list(fixtures(lesson, True, None))
            self.assertEqual([(g["Seed"], g["Side"]) for g in jobs],
                             [(s, side) for s in range(10036, 10040) for side in ("Blue", "Gold")])
            self.assertTrue(all(g["Version"] == 1 and g["Delegated"] for g in jobs))

    def test_reject_replacements_and_mismatches(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            block = folder / "block-0000001"
            block.mkdir()
            save(folder / "config.json", dict(source={}, command="collect", model=None, rival_model=None))
            save(folder / "summary.json", dict(Totals=dict(Full=0, Exercises=8, Timeouts=0)))
            games = [dict(Result=dict(Job=j, Status="done", Name="Longueval", Exercise="Solved", TrenchVictory=False,
                                      Early=j["Seed"] % 2 == 0)) for j in fixtures("umweg", None, None)]

            def read(rows):
                save(block / "result.json", dict(Skipped=[], Models={}, Games=rows))
                return load_run(folder, {}, "umweg", None, None)

            self.assertEqual(len(read(games)), 8)
            for wrong in [games[:-1], games + games[:1], games[:-1] + games[:1]]:
                with self.assertRaises(ValueError):
                    read(wrong)
            for field, value in [("Set", "Validation"), ("Explore", True), ("Rival", "previous"),
                                 ("Side", "Gold"), ("Profile", "Leicht")]:
                first = games[0]["Result"]
                changed = dict(first, Job={**first["Job"], field: value})
                with self.assertRaises(ValueError):
                    read([dict(Result=changed), *games[1:]])

    def test_paired_resampling(self):
        weights = samples()
        self.assertEqual(weights.shape, (10001, 100))
        self.assertTrue(np.all(weights.sum(axis=1) == 100))
        self.assertTrue(np.array_equal(weights, samples()))
        # Swapping every result between sides has exactly zero effect on
        # every replicate. Resampling individual games would lose that property.
        rows = [dict(Job=dict(Seed=s), Outcome="Sieg" if win else "Niederlage", Tick=80,
                     Behaviour=dict(Changes=int(win), FreeTicks=100 if win else 400, IdleTicks=1, Reached=2))
                for s in range(100) for win in (True, False)]
        base = measures(rows, weights)
        other = measures([dict(r, Outcome="Niederlage" if r["Outcome"] == "Sieg" else "Sieg")
                          for r in rows], weights)
        self.assertEqual(interval(other["Sieg"] - base["Sieg"]), (0, 0, 0))
        self.assertEqual(interval(base["Wechsel"]), (2, 2, 2))
        self.assertEqual(interval(base["Leerlauf"]), (.4, .4, .4))
        self.assertEqual(interval(base["Sekunden"]), (20, 20, 20))
        self.assertEqual(interval(base["Bilanz"]), (0, 0, 0))

    def test_comparators_and_units(self):
        def games(wins):
            return [dict(Job=dict(Seed=s, Side="Gold", Delegated=False, Trenches=True, Profile="Normal"),
                         Name="Pozières", Outcome="Sieg" if s < wins else "Niederlage", Tick=80, Own=200,
                         Rival=300, ModelDecisions=7, Behaviour=dict(Changes=1, FreeTicks=200, IdleTicks=2, Reached=2))
                    for s in range(100)]

        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "report.csv"
            report(dict(zip(RUNS, map(games, (20, 40, 50, 60)), strict=True)), path)
            with path.open() as f:
                data = list(csv.DictReader(f))
        values = {row["Lauf"]: row for row in data if row["Modus"] == "Graben"}
        self.assertEqual(float(values["kandidat"]["Sieg_Delta"]), 30)
        self.assertEqual(float(values["direkt"]["Sieg_Delta"]), 20)
        self.assertEqual(float(values["frueher"]["Eigen"]), 200)
        self.assertTrue(all(not row["Eigen"] for row in data if row["Modus"] == "alle"))


if __name__ == "__main__":
    unittest.main()
