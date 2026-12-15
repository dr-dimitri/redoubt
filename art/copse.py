# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Low leafy stool for the rides at Longueval and the four copses at Serre."""
from pathlib import Path
from random import Random
import sys
import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from landscape import Tree, UP, clod, ray
from workshop import export


def stool(lod):
    tree = Tree(4, lod)
    rng = Random(150716)
    tree.limb([(-UP*.105, .083), (UP*.14, .061), (UP*.55, .021)], "594634", 36, trunk=True)
    for i in range(10):
        a = i*2.39996
        stem = ray(a)*(.27 if i < 7 else .11)
        top = stem+UP*rng.uniform(.25, .48) if i < 7 else stem+UP*rng.uniform(.55, .73)
        tree.limb([(UP*.06, .036), (stem*.61+UP*.19, .019), (top, .006)], "64503b", i)
        dye = rng.choice(("575931", "48502c", "64682f", "596030", "6c7136"))
        clod(tree, top, (.17, .18, .16), a, dye, (5, 7, 9)[lod], i+37, 3)
        for j in range((2, 4, 7)[lod]):
            tree.tuft(top+ray(a+j*2.39)*.126+UP*(.036*(j%3)), 31*i+j)
    tree.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for level in range(3):
        stool(level)
    export("Copse.glb")
