# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Blender source for the Somme landscape. Geometry uses the game's X, up, Z.
Grass is modelled in figure centimetres. Other assets use board coordinates.
"""
from math import atan2, cos, exp, hypot, pi, sin, tau
from pathlib import Path
from random import Random
import sys
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from workshop import Model, export, linear

UP = Vector((0, 1, 0))


def ray(a):
    return Vector((cos(a), 0, sin(a)))


def grass(name, count, segments, limit, seed):
    """The small horizontal spread keeps roots together even on a slope."""
    m = Model(name)
    rng = Random(seed)
    ear = name == "Ears"
    for i in range(count):
        a = i*2.4 + rng.uniform(-.51, .51)
        out = ray(a)
        foot = out*rng.uniform(.25, 1.65 if ear else 3.8)
        lean = rng.uniform(1.7, 4.3) if ear else rng.uniform(4.2, 9.4)
        height = limit if i == 0 else limit*rng.uniform(.34, .94)
        width = rng.uniform(.13, .18) if ear else rng.uniform(.22, .43)
        twist = rng.uniform(-.95, .95)
        colour = (1, .95, .79) if ear else (rng.uniform(.8, 1), 1, rng.uniform(.72, 1))
        previous = None
        for j in range(segments+1):
            t = j/segments
            across = ray(a+pi*.5+twist*t)
            point = (foot + UP*height*(t+(.07 if ear else .32)*sin(pi*t))
                     + out*(lean*t*(t if ear else .39+.61*t)) + across*(.84*twist*t))
            if j == segments:
                tip = m.vertex(point, colour)
                m.face((*previous, tip), (0, 0))
            else:
                edge = across*width*(1-.64*t)
                pair = [m.vertex(point+edge*s, colour, .89+.11*s) for s in (-1, 1)]
                if previous:
                    m.face((*previous, *reversed(pair)), (0, 0), True)
                previous = pair
        if ear:
            # Alternate the husks around the top third of the stalk.
            for j in range(8):
                t = .70+j*.035
                base = (foot + UP*height*(t+.07*sin(pi*t)) + out*(lean*t*t)
                        + ray(a+pi*.5+twist*t)*(.84*twist*t))
                wing = ray(a+j*2.4)
                edge = UP.cross(wing)*.31
                tip = base + wing*.81 + UP*(1.02-.035*j) + out*.37
                m.face([m.vertex(base-edge, colour), m.vertex(base+edge, colour),
                        m.vertex(tip, (1, 1, .93))], (1, 0))
    assert max(p[2] for p in m.points) <= limit+.001
    m.finish()


def smooth(a, b, x):
    u = min(1, max(0, (x-a)/(b-a)))
    return u*u*(3-2*u)


def radius(style, angle):
    t = angle + style*1.72
    return (.512 + .035*style + .044*sin(2*t) + .026*cos(3*t+.47)
            + .024*sin(6*t) + .014*cos(9*t+style))


def bowl(style):
    """A signed height stamp. The game samples it into the continuous terrain.
    A depth of -1 is the playable floor. RGB stores mud, spoil and standing water.
    """
    m = Model(f"Bowl{style}")
    n = 33
    for j in range(n):
        for i in range(n):
            x, z = (i-16)/16, (j-16)/16
            a = atan2(z, x)
            r = hypot(x, z)/radius(style, a)
            ribs = .5*sin(13*a+style+1.7*r) + .35*cos(9*a-2*r) + .15*cos(23*a+style)
            bottom = 1-smooth(.34, 1.01, r)
            # Uneven collapse towards one side and short radial runnels.
            lip = exp(-((r-1.01)/.237)**2) * (1-smooth(1.2, 1.49, r))
            mass = .32 + .115*sin(3*a+style) + .092*cos(a-style) + .135*ribs
            y = -bottom + lip*mass + .109*ribs*bottom*(1-bottom)*4
            mud = 1-smooth(.78, 1.48, r+.074*ribs)
            spoil = smooth(.46, 1.01, r)*(1-smooth(1.04, 1.42, r))*(.77+.22*ribs)
            puddle = 1-smooth(.12, .67, r+.045*ribs)
            m.vertex((x, max(-1, y), z), (mud, spoil, puddle))
            if i and j:
                k = j*n+i
                m.face((k-n-1, k-1, k, k-n), (0, 0), True)
    m.finish()


def clod(m, center, size, angle, dye, n, seed, material):
    """Broken angular chunks with a broad buried base and chipped crest."""
    rng = Random(seed)
    ribs = [rng.uniform(.73, 1.23) for _ in range(n)]
    rings = []
    x, y, z = size
    for height, scale, light in [(-.72, .79, .46), (.1, 1, .86), (.77, .53, 1.13)]:
        row = []
        for i in range(n):
            a = tau*i/n
            r = ribs[i]*scale
            v = ray(angle)*((cos(a)*r+.17*height)*x) + ray(angle+pi*.5)*(sin(a)*z*r)
            v.y = (height+rng.uniform(-.23, .23))*y
            row.append((center+v, light*rng.uniform(.83, 1.17)))
        rings.append(row)
    m.loft(rings, linear(dye), (material, 0), False)


def ejecta(style, lod):
    """Clay plates, loose chalk, broken turf and small splinters on the rim."""
    m = Model(f"Rim{style}L{lod}")
    rng = Random(4924+style)
    n = (5, 6, 9)[lod]
    for i in range((23, 57, 134)[lod]):
        a = i*2.4+rng.uniform(-.51, .51)
        r = radius(style, a)
        spread = rng.uniform(-.06, .105) if i < 20 else rng.uniform(-.135, .30)
        p = ray(a)*(r+spread)
        wide = rng.uniform(.033, .098) if i < 20 else rng.uniform(.012, .049)
        if i >= 57:
            wide *= .49
        chalk = i%9 == 4 or i%13 == 3
        dye = "b9ac8e" if chalk else rng.choice(("745338", "644833", "48382c", "896c48", "52412f"))
        size = (wide*rng.uniform(.43, .81), wide*rng.uniform(.26, .64), wide)
        clod(m, p, size, a+rng.uniform(-.56, .56), dye, n, i+400*style, int(chalk))
    for i in range(3+lod):
        a = .45+style*2.1+i*2.36
        at = ray(a)*(radius(style, a)+.16)
        clod(m, at, (.09+.054*cos(a), .013, .011), a+.58,
             "755033" if i%2 else "98734b", 5, i+37, 2)
    m.finish()


class Tree(Model):
    """Sweep the bark along bent limbs. Caps and leaves have their own finish."""
    def __init__(self, style, lod):
        super().__init__(f"Tree{style}L{lod}")
        self.lod = lod
        self.bark = {}

    def limb(self, joints, dye, seed, tip=False, trunk=False):
        rng = Random(seed)
        n = (8, 15, 26)[self.lod] if trunk else (4, 6, 9)[self.lod]
        tint = linear(dye)
        shade = linear("bf935c")
        prev = None
        distance = .08
        axis = ray(seed)
        if self.lod and len(joints)>2:
            # Interpolate between the same branch junctions at every level.
            curve = []
            steps = (1, 2, 4)[self.lod] if trunk or tip else 2
            for i, ((a, r), (b, s)) in enumerate(zip(joints, joints[1:])):
                before, after = joints[max(0, i-1)][0], joints[min(i+2, len(joints)-1)][0]
                for j in range(steps):
                    t = j/steps
                    p = a.lerp(b, t*t*(3-2*t))
                    p += ((b-before)*(1-t)-(after-a)*t)*(.5*t*(1-t))
                    curve.append((p, r+(s-r)*t))
            joints = curve+[joints[-1]]
        for k, (p, width) in enumerate(joints):
            if k:
                distance += (p-joints[k-1][0]).length
            tangent = (joints[min(len(joints)-1, k+1)][0]-joints[max(0, k-1)][0]).normalized()
            across = tangent.cross(axis).normalized()
            axis = across.cross(tangent).normalized()
            ids = []
            for j in range(n):
                t = j*tau/n
                flute = .104*cos(5*t+distance*3+seed) + .059*sin(11*t+distance*2)
                v = p + (axis*cos(t)+across*sin(t))*width*(1+flute+rng.uniform(-.042, .042))
                level = .92+flute*1.89+rng.uniform(-.16, .16)
                if tip and k==len(joints)-1:
                    v += tangent*width*(.31*sin(t*3)+.55*cos(t)+rng.uniform(-.33,.33))
                if trunk:
                    level *= .63+.38*smooth(-.04, .37, p.y)
                index = self.vertex(v, tint, level)
                self.bark[index] = (j/n, distance*1.32)
                ids.append(index)
            if prev:
                for j in range(n):
                    self.face((prev[j-1], prev[j], ids[j], ids[j-1]), (0, 0), True)
            else:
                self.face(ids[::-1], (2, 0))
            prev = ids
        self.face(ids, (2, 0))
        if not tip:
            return
        # The torn crown exposes fibres of different lengths around a hollow.
        p, w = joints[-1]
        for j in range(10 if trunk else 5):
            t = j*2.4+seed
            out = axis*cos(t)+across*sin(t)
            side = out.cross(tangent)
            a = p + out*w*.59 - tangent*w*.73
            b = a+tangent*w*rng.uniform(1.11, 3.32)+out*w*rng.uniform(-.47, .56)
            base = [self.vertex(a+out*(w*x)+side*(w*z), shade, .68)
                    for x, z in ((.33, -.28), (.33, .3), (-.36, 0))]
            top = self.vertex(b, shade, rng.uniform(.86, 1.24))
            self.face(base, (2, 0))
            for s in range(3):
                self.face((base[s-1], base[s], top), (2, 0))

    def tuft(self, at, seed):
        # Sparse surviving foliage. Keep the same outline at each zoom.
        rng = Random(seed)
        for _ in range((12, 27, 49)[self.lod]):
            a = rng.uniform(0, tau)
            out = ray(a)
            stem = at+out*rng.uniform(.006, .113)+UP*rng.uniform(-.071, .079)
            extent = (1.43, 1.11, 1)[self.lod]
            edge = (out.cross(UP)+UP*rng.uniform(-.47, .47))*rng.uniform(.012, .023)*extent
            end = (out*rng.uniform(.032, .077)+UP*rng.uniform(-.039, .05))*extent
            dye = linear(rng.choice(("87954a", "566632", "8f903b", "7c813b", "636f2b")))
            mid = stem+.47*end + UP*.008
            v = [self.vertex(p, dye, bright) for p, bright in
                 [(stem, .49), (mid+edge, 1), (stem+end, 1.24), (mid-edge, .89)]]
            if self.lod:
                centre = self.vertex(mid+UP*.011, dye, 1.09)
                for k in range(4):
                    self.face((v[k-1], v[k], centre), (3, 0))
            else:
                self.face(v, (3, 0))

    def finish(self):
        super().finish()
        mesh = bpy.data.objects[self.name].data
        coords = mesh.uv_layers.active.data
        for face in mesh.polygons:
            if coords[face.loop_start].uv.x > 1:
                continue
            seam = max(self.bark[v][0] for v in face.vertices)-min(self.bark[v][0] for v in face.vertices) > .5
            for loop in face.loop_indices:
                u, v = self.bark[mesh.loops[loop].vertex_index]
                coords[loop].uv = (1 if seam and u == 0 else u, 1-v)


def tree(style, lod):
    m = Tree(style, lod)
    rng = Random(518+style)
    h = (1.41, 1.09, .76, 1.49)[style]
    tilt = ray(style*1.7)
    foot = Vector((0, -.131, 0))
    knee = UP*(h*.22) + tilt*.016
    elbow = UP*(h*.50) - tilt*(.04+style*.024)
    fork = UP*(h*.77) - tilt*.052
    top = UP*h + tilt*(.11-.064*style)
    m.limb([(foot, .171), (UP*.023, .145), (UP*.116, .119), (knee, .103),
            (elbow, .084), (fork, .071), (top, .053)], "614b38", 87+style, True, True)
    roots = Random(247+style)
    for i in range(6):
        out = ray(2.4*i+roots.uniform(-.52, .52))
        side = out.cross(UP)
        middle = out*roots.uniform(.16,.26)+side*roots.uniform(-.05,.05)
        bend = middle+out*.084+side*roots.uniform(-.086,.086)
        end = bend+out*roots.uniform(.062,.178)+side*roots.uniform(-.074,.074)-UP*.069
        m.limb([(out*.049+UP*roots.uniform(.1,.26), .046), (UP*.056+out*.114, .054),
                (middle+UP*.019, .032), (bend, .018), (end, .005)], "54402f", i+51)
        if lod:
            m.limb([(middle+UP*.019, .019), (middle-side*.093, .011),
                    (middle+out*.083-side*.15-UP*.035,.004)], "594534", i+85)
    for i in range((6, 5, 3, 8)[style]):
        a = i*2.4+rng.uniform(-.52, .52)
        out = ray(a)
        side = out.cross(UP)
        base = rng.choice((knee.lerp(elbow, .68), elbow, fork, fork.lerp(top, .62)))
        span = rng.uniform(.23, .42)
        shoulder = base + out*span*.54 + UP*rng.uniform(.07, .27)
        bend = shoulder + out*span*.46 + side*rng.uniform(-.13, .13) + UP*rng.uniform(-.07, .23)
        end = bend + out*rng.uniform(.041, .16)+UP*rng.uniform(.09, .24)
        broken = (i+style)%3 == 0
        joints = [(base, .051), (shoulder, .039), (bend, .024)]
        if not broken:
            joints.append((end, .011))
        m.limb(joints, "594535", i+7, broken)
        if broken:
            continue
        for k in range(3):
            p = (shoulder, bend, end)[k]
            d = out*rng.uniform(.021, .142)+side*rng.uniform(-.2, .2)
            v = p+d + UP*rng.uniform(.05, .26)
            seed = i*100+k*9
            m.limb([(p, .017), (p.lerp(v, .58)+UP*.037, .011), (v, .004)], "49382b", seed+91)
            if lod:
                for s in (-1, 1):
                    end1 = v + out*.047+side*(.071*s)+UP*(.08+.063*cos(seed+s))
                    m.limb([(p.lerp(v, .58)+UP*.037, .007), (end1, .002)], "504131", seed+54+s)
            if style == 3:
                m.tuft(v, seed+39)
                if k != 0:
                    m.tuft(p, seed+13)
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    grass("Turf", 5, 2, 17, 187)
    grass("Blades", 9, 3, 19, 731)
    grass("Ears", 2, 4, 26, 229)
    pebble = Model("Flint")
    clod(pebble, Vector((0, 0, 0)), (.51, .49, .43), .34, "ffffff", 6, 42, 0)
    pebble.finish()
    for style in range(3):
        bowl(style)
        for lod in range(3):
            ejecta(style, lod)
    for style in range(4):
        for lod in range(3):
            tree(style, lod)
    export("Landscape.glb")
