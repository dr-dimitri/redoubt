"""Regression tests for the launch guard. No running window required."""

import csv
import io
import json
import subprocess
import unittest
from unittest.mock import patch

from docs.front import canvas_profile, main, measure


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

    def measure(self, line=None, stderr="", full_frame=False, **changes):
        data = json.dumps(dict(self.row, **changes))
        output = f"{line or self.line}\nFRONTDATEN {data}\n"
        self.run.return_value = subprocess.CompletedProcess([], 0, output, stderr)
        return measure("Redoubt", self.row["map"], (3456, 2168), False, "nichts", 70, full_frame=full_frame)

    @patch("sys.stderr")
    def test_complete_run(self, _stderr):
        self.assertEqual(self.measure(), self.row)
        self.assertEqual(self.run.call_args.kwargs["timeout"], 70)
        self.assertIn("--vergleich", self.run.call_args.args[0])
        self.assertNotIn("--max-fps", self.run.call_args.args[0])

    @patch("sys.stderr")
    def test_field_and_window_are_both_measured(self, _stderr):
        area = dict(fieldX=220, fieldY=0, fieldWidth=3236, fieldHeight=2028, fieldGpu=13, fieldCpu=.26)
        self.assertEqual(self.measure(**area)["gpu"], 15)
        for change in (dict(fieldX=221), dict(fieldHeight=0), dict(fieldGpu=0),
                       dict(fieldGpu=15), dict(fieldCpu=.4), dict(fieldX=0, fieldWidth=3456, fieldHeight=2168)):
            with self.subTest(change=change), self.assertRaisesRegex(ValueError, "Spielfeld"):
                self.measure(**dict(area, **change))
        with self.assertRaisesRegex(ValueError, "Vollbildvergleich"):
            self.measure(full_frame=True, **area)
        with self.assertRaisesRegex(ValueError, "Spielfeld"):
            self.measure(**dict.fromkeys(area, 0))
        self.assertEqual(self.measure(full_frame=True, **dict.fromkeys(area, 0))["fieldGpu"], 0)
        self.assertIn("--vollbild-3d", self.run.call_args.args[0])

    @patch("sys.stderr")
    def test_capped_camera_run(self, _stderr):
        data = json.dumps(dict(self.row, pan=True))
        output = f"{self.line}\nFRONTDATEN {data}\n"
        self.run.return_value = subprocess.CompletedProcess([], 0, output, "")
        measure("Redoubt", self.row["map"], (3456, 2168), False, "nichts", 70, capped=True, pan=True)
        command = self.run.call_args.args[0]
        self.assertEqual(command[2:5], ["--max-fps", "60", "--"])
        self.assertIn("--kamerafahrt", command[5:])

    @patch("sys.stderr")
    def test_canvas_mode_and_renderer_options(self, _stderr):
        counts = dict(mode="statisch", callbacks=0, mainCpu=3.0, drawCpu=0,
                      canvasCalls=550, worldCalls=129.5)
        data = json.dumps(dict(self.row, canvas=counts, options=["--scissor"]))
        output = f"{self.line}\nFRONTDATEN {data}\n"
        self.run.return_value = subprocess.CompletedProcess([], 0, output, "")
        args = ("Redoubt", self.row["map"], (3456, 2168), False, "nichts", 70)
        row = measure(*args, canvas="statisch", options=["--scissor"])
        self.assertIn("--canvas=statisch", self.run.call_args.args[0])
        self.assertEqual(row["canvasCalls"], 550)
        with self.assertRaisesRegex(ValueError, "Canvas"):
            measure(*args, canvas="leer")
        with self.assertRaisesRegex(ValueError, "Renderer"):
            measure(*args, canvas="statisch")

    def test_canvas_profile_counts_only_measured_passes(self):
        def batch(frame):
            return f"CANVAS_RD {frame} 20 30 1 0 1 0 6 8 7 0 0 4"
        lines = [batch(9), "CANVAS_START 9", batch(10), batch(10), batch(11), batch(12)]
        row = canvas_profile(lines, 2, False)
        self.assertEqual((row["recordUs"], row["renderUs"], row["polygon"]), (30, 45, 9))
        with self.assertRaisesRegex(ValueError, "Unvollständig"):
            canvas_profile(lines, 4, False)
        self.assertEqual(canvas_profile(["CANVAS_START 9"], 2, True)["recordUs"], 0)
        with self.assertRaisesRegex(ValueError, "Unvollständig"):
            canvas_profile(lines, 2, True)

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
