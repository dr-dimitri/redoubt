# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Original game silhouettes and three-dimensional impact sculptures for Redoubt.
Run in Blender. The two mesh resolutions sample the same lobes and spray paths.
"""
from math import cos, sin, tau, pi
from pathlib import Path
from random import Random
import sys
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from workshop import Model, export, linear


def bayonet(level):
    # Decorative silhouette in prop space. The rig supplies the entire transform.
    m = Model(f"Bayonet{level}")
    m.bar((-3, -.9, 0), (10, 3.2, 2.8), "494848", 4, edge=.55 if level else 0)
    m.bar((0, -.3, 0), (1.7, 7.3, 2.9), "8d9190", 4, edge=.42 if level else 0)
    rings = []
    for x, w, offset in [(.4, 1, 0), (23, .95, 0), (29, .72, .29), (36, .035, .96)]:
        profile = [(2, 0, 1.15), (.95, .63, .73), (-1.25, .48, .57), (-2, 0, 1.35),
                   (-1.25, -.48, .57), (.95, -.63, .73)]
        if not level:
            profile = [(2, 0, 1.15), (0, 1, .7), (-2, 0, 1.25), (0, -1, .7)]
        rings.append([((x, -1.65+offset+y*w, z*w+.25*y*w), v) for y,z,v in profile])
    m.loft(rings, linear("c5cdd1"), 4, False)
    if level == 2:
        for side in (-1, 1):
            m.bar((11, -1.52, side*.57), (18, .42, .16), "697077", 4, edge=.04)
            m.bar((-3.8, -.97, side*1.41), (4.8, 1.9, .18), "705448", 2, edge=.08)
    m.finish()


def tracer():
    """Bright leading bead and a short, tapered wake pointing along local +Z."""
    m = Model("Tracer")

    def profile(colour, sections):
        rings = []
        for z, radius, value in sections:
            rings.append([((radius*cos(i*tau/10), radius*sin(i*tau/10), z), value)
                          for i in range(10)])
        m.loft(rings, linear(colour), 0)

    profile("fff9cc", [(-1, .07, 1), (-.75, .68, 1), (-.25, .97, 1),
                       (.17, 1, 1), (.56, .8, .96)])
    profile("ffad35", [(.10, 1.02, 1), (.55, 1, 1), (1.85, .67, .86), (4.8, .25, .62)])
    profile("754a36", [(1.74, .7, 1), (4, .44, .7), (7.5, .03, .47)])
    m.finish()


# Shader animation groups. The mesh contains the full three-dimensional form
# at the crest of the burst. The same geometry is rendered by render.py in Cycles.
SKIRT, CLOUD, JET, CORE, SPARK = range(5)


def lobe(model, level, group, center, axis, width, colour, phase):
    """Distorted ellipsoid about a local axis, with smaller trailing folds."""
    long = Vector(axis)
    side = long.normalized().orthogonal().normalized()
    front = long.normalized().cross(side)
    n, rows = ((6, 4), (13, 9))[level]
    if group == SPARK:
        n, rows = 4, 2
    elif group == JET:
        n, rows = ((5, 3), (8, 6))[level]
    rings = []
    for j in range(rows+1):
        b = (j/rows-.5)*(pi-.07)
        t = sin(b)
        ring = []
        for i in range(n):
            a = tau*i/n
            ripple = sin(3*a+phase+5*t)*.15 + cos(7*a-4*t)*.08 + .1*sin(6*t+phase)
            pinch = 1-.73*t if group in (JET, SPARK) else 1
            radial = (cos(a)*side+sin(a)*front)*width*cos(b)*pinch
            point = center + long*t + radial*(1+ripple)
            ring.append((point, .89+.28*ripple+.1*t))
        rings.append(ring)
    model.loft(rings, linear(colour), (group, phase))


def burst(kind, index, level, count, height, heat):
    rng = Random(9337+count*71+index)
    m = Model(f"Burst{kind}{index}L{level}")

    def puff(group, center, axis, w, colour):
        lobe(m, level, group, Vector(center), axis, w, colour, rng.uniform(.1, 6.2))

    # Four silhouettes: vertical spire, split fountain, low crown, slanted fan.
    spokes = [(.0, .12, 1.56), (2., .36, 1.04), (4., .29, .95)]
    if index == 1:
        spokes = [(.15, .76, 1.21), (3.4, .79, 1.26), (1.8, .25, .5)]
    if index == 2:
        spokes = [(i*tau/6, .69, rng.uniform(.51, .77)) for i in range(6)]
    if index == 3:
        spokes = [(-.55, .92, .8), (-.18, .88, 1.13), (.25, .64, 1.39), (2.5, .31, .46)]

    for i in range(count+3):
        a = i*tau/(count+3)
        r = rng.uniform(.47, .77)
        puff(SKIRT, (r*cos(a), .065, r*sin(a)), (0, rng.uniform(.12, .23), 0),
             rng.uniform(.22, .39), rng.choice(["957452","ba926b","74523a"]))

    for a, reach, rise in spokes:
        tip = Vector((cos(a)*reach, rise*height, sin(a)*reach))
        for j in range(4):
            t = .26+.22*j
            v = tip*t + Vector((rng.uniform(-.1,.1), 0, rng.uniform(-.1,.1)))
            puff(CLOUD, v, tip.normalized()*rng.uniform(.26,.41), rng.uniform(.23,.36)*(1.22-.33*t),
                 rng.choice(["594334","614e3e","8e7155","716258"]) if j<3 else "958573")

    for i in range(count*2):
        # Loose soil follows the direction of the large lobes. Retain a
        # few stray jets outside the main shape, even on the narrow spire.
        a, reach, rise = spokes[i%len(spokes)]
        a += rng.uniform(-.42,.42)
        r = reach*rng.uniform(.65, 1.36)
        up = rise*height*rng.uniform(.7,1.31)
        if i%4==0:
            a, r, up = i*2.4, rng.uniform(.53,.98), rng.uniform(.25,.68)*height
        end = Vector((r*cos(a), up, r*sin(a)))
        puff(JET, end*.52, end*.5, rng.uniform(.022, .092), rng.choice(["302119","513428","795136"]))
    for i in range(count):
        a = i*2.4
        distance = rng.uniform(.11, .38)
        puff(CORE, (distance*cos(a), rng.uniform(.14,.46)*height, distance*sin(a)),
             (0, rng.uniform(.21,.41)*heat, 0), rng.uniform(.18,.33)*heat,
             rng.choice(["ff9228","ffdd74","fc6524"]))
    for i in range(count*2):
        a = i*2.4
        r = rng.uniform(.47,1.05)
        p = Vector((r*cos(a), rng.uniform(.21,1.04)*height, r*sin(a)))
        puff(SPARK, p, p.normalized()*rng.uniform(.021,.08), rng.uniform(.003,.009), "ffbb52")

    # Normalise in the horizontal plane so the in-game footprint controls size.
    radius = max((x*x+y*y)**.5 for x,y,z in m.points)
    m.points = [(x/radius, y/radius, z/radius) for x,y,z in m.points]
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        bayonet(lod)
    tracer()
    for family, jets, height, heat in [("Infantry", 5, .76, .86), ("Light", 7, .89, .93),
                                       ("Field", 10, 1, 1), ("Heavy", 14, 1.17, 1.07),
                                       ("Flame", 8, 1.04, 1.52)]:
        for variant in range(4):
            for lod in range(2):
                burst(family, variant, lod, jets, height, heat)
    export("Effects.glb")
