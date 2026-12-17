"""Regression tests for the launch guard. No running window required."""

import csv
import io
import json
import subprocess
import unittest
from unittest.mock import patch

from docs.front import main, measure


class FrontTest(unittest.TestCase):
    def setUp(self):
        run = patch("docs.front.subprocess.run")
        self.run = run.start()
        self.addCleanup(run.stop)
        self.row = dict(map="Beaumont-Hamel", width=3456, height=2168, zone="B", force=46,
                        visible=11, zoom=10, images=480, fixedClock=True, start=582, tick=614,
                        omit="nichts", fps=60, median=16, p95=17, p99=18, step95=17,
                        cpu=6, renderCpu=0.4, gpu=15)
        self.line = "FRONT Beaumont-Hamel (3456, 2168), Graben B"

    def measure(self, line=None, stderr="", **changes):
        data = json.dumps(dict(self.row, **changes))
        output = f"{line or self.line}\nFRONTDATEN {data}\n"
        self.run.return_value = subprocess.CompletedProcess([], 0, output, stderr)
        return measure("Redoubt", self.row["map"], (3456, 2168), False, "nichts", 70)

    @patch("sys.stderr")
    def test_complete_run(self, _stderr):
        self.assertEqual(self.measure(), self.row)
        self.assertEqual(self.run.call_args.kwargs["timeout"], 70)
        self.assertIn("--vergleich", self.run.call_args.args[0])
        self.assertNotIn("--max-fps", self.run.call_args.args[0])

    @patch("sys.stderr")
    def test_capped_camera_run(self, _stderr):
        data = json.dumps(dict(self.row, pan=True))
        output = f"{self.line}\nFRONTDATEN {data}\n"
        self.run.return_value = subprocess.CompletedProcess([], 0, output, "")
        measure("Redoubt", self.row["map"], (3456, 2168), False, "nichts", 70, capped=True, pan=True)
        command = self.run.call_args.args[0]
        self.assertEqual(command[2:5], ["--max-fps", "60", "--"])
        self.assertIn("--kamerafahrt", command[5:])

    @patch("sys.argv", ["front.py", "Redoubt.app", "--60fps", "--laeufe", "1"])
    @patch("sys.stderr")
    @patch("sys.stdout", new_callable=io.StringIO)
    def test_csv_for_both_maps(self, output, _stderr):
        runs = []
        for size in [(2880, 1800), (3456, 2168)]:
            for name, zone, start in [("Beaumont-Hamel", "B", 582), ("Pozières", "C", 569)]:
                row = dict(self.row, map=name, zone=zone, start=start, tick=start+32,
                           width=size[0], height=size[1], bytes=31700, pan=False, rssMiB=865)
                lines = f"FRONT {name} {size}, Graben {zone}\nFRONTDATEN {json.dumps(row)}\n"
                runs.append(subprocess.CompletedProcess([], 0, lines, ""))
        self.run.side_effect = runs
        main()
        rows = list(csv.DictReader(io.StringIO(output.getvalue())))
        self.assertEqual([r["zone"] for r in rows], ["B", "C", "B", "C"])
        self.assertEqual([rows[-1][k] for k in ("capped", "pan", "fps", "bytes")],
                         ["True", "False", "60", "31700"])
        self.assertIn("--pozieres", self.run.call_args.args[0])

    def test_stalled_before_first_image(self):
        self.run.side_effect = subprocess.TimeoutExpired("Redoubt", 70)
        with self.assertRaisesRegex(ValueError, "Bildausgabe nach 70 s"):
            self.measure()

    def test_internal_timeout_with_buffered_measurements(self):
        with self.assertRaisesRegex(ValueError, "Fronttest nach 60 s"):
            self.measure(stderr="Fronttest nach 60 s ohne vollständige Bildausgabe abgebrochen.")

    def test_no_report(self):
        self.run.return_value = subprocess.CompletedProcess([], 0, "ANZEIGE Fullscreen\n", "")
        with self.assertRaisesRegex(ValueError, "FRONT-Messung"):
            measure("Redoubt", "Beaumont-Hamel", (3456, 2168), False, "nichts", 70)

    def test_wrong_window_or_report(self):
        for size in [(1280, 800), (3456, 1922)]:
            with self.subTest(size=size), self.assertRaisesRegex(ValueError, "Bildgröße"):
                self.measure(width=size[0], height=size[1])
        with self.assertRaisesRegex(ValueError, "Bildgröße"):
            self.measure(self.line.replace("2168", "1922"))
        with self.assertRaisesRegex(ValueError, "eindeutige"):
            self.measure(self.line + "\n" + self.line)

    def test_incomplete_or_different_scene(self):
        for change in (dict(zone="A"), dict(zone="C"), dict(force=45), dict(tick=613), dict(images=479),
                       dict(start=583, tick=615), dict(fps=0), dict(pan=True),
                       dict(zoom=5), dict(fixedClock=False), dict(fixedClock="false"),
                       dict(gpu=0), dict(p99=1)):
            with self.subTest(change=change), self.assertRaises(ValueError):
                self.measure(**change)
