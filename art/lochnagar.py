# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Broken chalk beds on the shoulder of Lochnagar. Units are board cells.
Rim.gdshader lays the fragment bases onto the shared LargeCrater profile.
"""
from math import sin, tau
from pathlib import Path
from random import Random
import sys
import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from landscape import clod, ray
from workshop import Model, export


def shoulder(level):
    model = Model(f"LochnagarL{level}")
    rng = Random(1071916)
    # Keep the outline and major slabs fixed at every viewing distance.
    for i in range((175, 420, 925)[level]):
        a = i*2.39996+rng.uniform(-.031, .031)
        crest = 4.4+.12*sin(7*a)+.17*sin(13*a)
        if i < 175:
            r = crest+rng.uniform(-.49, .43)
            w = rng.uniform(.092, .28)
        else:
            r = crest+rng.uniform(-1.6, 1.16)
            w = rng.uniform(.024, .128) * (1 if i < 420 else .48)
        chalk = rng.random() < (.67 if r < crest else .33)
        dye = rng.choice(("dfd1af", "c6b499", "b6a991") if chalk else
                         ("694932", "7c573c", "463528", "876d51"))
        size = (w*rng.uniform(.51, .93), w*rng.uniform(.26, .64), w)
        clod(model, ray(a)*r, size, a+rng.uniform(-.61, .61),
             dye, (5, 6, 8)[level], i, int(chalk))
    model.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        shoulder(lod)
    export("Lochnagar.glb")
