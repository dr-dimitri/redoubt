# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Blender 5, headless. Sculpt periodic relief and project it onto a single quad.
R/G carry signed tangent slopes remapped to 0..1, B carries the height.
Only the small Cycles bakes are shipped, never the dense source meshes.
"""
from pathlib import Path
import bpy
import numpy as np

OUT = Path(__file__).resolve().parents[1] / "Game" / "Workshop"
OUT.mkdir(exist_ok=True)
TAU = np.pi * 2


def relief(name, size):
    # Extra samples on all four sides give matching normals at the wrap.
    rng = np.random.default_rng(1916)
    p = np.arange(-2, size+3, dtype=np.float32) / size
    u, v = np.meshgrid(p, p)

    def noise(nx, ny, x=u, y=v):
        a = rng.standard_normal((ny, nx), dtype=np.float32)
        px, py = x*nx, y*ny
        ix, iy = np.floor(px).astype(int), np.floor(py).astype(int)
        tx, ty = px-ix, py-iy
        tx, ty = tx*tx*(3-2*tx), ty*ty*(3-2*ty)

        def row(j):
            return a[j % ny, ix % nx]*(1-tx) + a[j % ny, (ix+1) % nx]*tx

        return (row(iy)*(1-ty) + row(iy+1)*ty).astype(np.float32)

    if name == "Timber":
        # Long fissures bend around a pair of tight knots.
        y = v + .011*noise(4, 8) + .002*noise(8, 39)
        knots = 0
        for x0, y0 in ((.24, .67), (.76, .27)):
            x, dy = np.sin(np.pi*(u-x0)), np.sin(np.pi*(v-y0))
            r = x*x*.7 + dy*dy*2
            y += dy*.64*np.exp(-r*11)
            knots += np.exp(-r*55)*(.48+.37*np.cos(141*r))
        rings = TAU*(39*y+.38*noise(3, 37, u, y))
        h = (.28*noise(4, 21, u, y) + .17*noise(11, 92, u, y) +
             .16*np.sin(rings) - .45*np.maximum(0, noise(6, 185, u, y)-.4) -
             knots + .092*noise(62, 303))
        scale = .00135
    elif name == "Planks":
        # Split, water-stained timber. Deflect the fibres near knots and
        # break up the longitudinal cracks with short eroded lips.
        y = v + .005*noise(4, 9) + .002*noise(13, 30)
        h = .14*noise(8, 21) + .16*noise(3, 5)
        for x0,y0 in ((.35,.72),(.13,.21),(.79,.48)):
            dy = np.sin(TAU*(v-y0))
            r = .55*np.sin(np.pi*(u-x0))**2 + 2.8*np.sin(np.pi*(v-y0))**2
            y += dy*.22*np.exp(-r*22)
            h -= (.39+.28*np.cos(316*r))*np.exp(-r*51)
        grain = noise(9, 165, u, y) + .31*noise(33, 248, u, y)
        fissure = noise(6, 36, u, y) + .14*noise(14, 102, u, y)
        split = np.exp(-48*fissure**2) * np.clip(.46+.62*noise(6,16),0,1)
        h += (.18*np.tanh(grain) + .16*noise(4, 64, u, y) - .85*split
              + .052*noise(413, 448) + .069*noise(101, 311, u, y))
        scale = .0019
    elif name == "Linen":
        # Broad slack folds carry a smaller diagonal twill.
        x = u+.012*noise(4, 6)
        y = v+.018*noise(5, 4)
        weave = np.sin(TAU*74*x)*np.sin(TAU*74*y)
        h = (.42*noise(5, 5) + .23*noise(7, 18, x, y) +
             .21*np.sin(TAU*(9*y+3*x+.24*noise(5, 7))) +
             .085*(weave+np.sin(TAU*37*(x-y))) + .06*noise(185, 185))
        scale = .0032
    elif name == "Bark":
        # Deep furrows between long plates, with shorter scales within each one.
        x = u + .012*noise(5, 6) + .0034*noise(14, 14)
        y = v + .027*noise(11, 4)
        cracks = noise(32, 6, x, y) + .41*noise(64, 13, x, y)
        split = np.exp(-14*cracks**2)
        coarse = np.tanh(1.7*noise(17, 4, x, v))
        chips = noise(72, 18, x, y) + .4*noise(122, 33, x, y)
        h = (.44*coarse + .22*np.tanh(chips*1.6) - .81*split
             - .34*np.exp(-7*chips**2) + .083*noise(242, 89, x, v)
             + .076*noise(463, 384))
        scale = .0031
    elif name == "Sward":
        # Matted, overlapping leaves. Each stroke has a central fold, an
        # arched spine and a tapered tip. Evaluate across the tile boundary.
        h = .32*noise(14, 14) + .27*noise(49, 49) + .123*noise(267, 267)
        for _ in range(7700):
            x0, y0 = rng.random(2)
            half = rng.uniform(.009, .038)
            width = rng.uniform(.0014, .0034)
            a = 1.8*np.sin(TAU*(x0+2*y0)) + rng.normal(0, .87)
            x, y = (p-x0+.5) % 1-.5, (p-y0+.5) % 1-.5
            i = np.flatnonzero(abs(x)<half+.009)
            j = np.flatnonzero(abs(y)<half+.009)
            dx, dy = x[i][None,:], y[j][:,None]
            t = (dx*np.cos(a)+dy*np.sin(a))/half
            bend = rng.uniform(-.005, .005)*(1-t*t)
            cross = (dy*np.cos(a)-dx*np.sin(a)-bend)/width
            leaf = np.maximum(0, 1-t*t-cross*cross*(1+.54*np.clip(t, -1, 1)))
            crown = .67*np.sqrt(leaf) + .29*leaf*np.minimum(abs(cross)*4, 1)
            area = np.ix_(j,i)
            h[area] = np.maximum(h[area], h[area]*(1-.52*leaf) + crown*rng.uniform(.36, 1.14))
        scale = .00168
    else:
        # Clay clods separated by channels, scattered grit and pebble crowns.
        clods = noise(27, 27) + .41*noise(68, 68) + .18*noise(131, 131)
        h = (.42*noise(9, 9) + .51*np.tanh(clods*1.6) + .20*noise(75, 75) +
             .12*noise(184, 184) + .052*noise(466, 466))
        for _ in range(310):
            x0, y0 = rng.random(2)
            r = rng.uniform(.002, .015)
            # Work only on affected rows/columns, including the opposite edge.
            x = ((p-x0+.5) % 1-.5)/r
            y = ((p-y0+.5) % 1-.5)/r
            i, j = np.flatnonzero(abs(x)<1.4), np.flatnonzero(abs(y)<1.4)
            d = (x[i]**2)[None, :] + (y[j]**2)[:, None]*rng.uniform(.6, 2)
            h[np.ix_(j,i)] += rng.uniform(.35, 1.25)*np.sqrt(np.maximum(0, 1-d)) - .19*np.exp(-6*(d-1)**2)
        scale = .0038
    return u-.5, v-.5, (h-h.mean())*scale, scale


def bake(name, size):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 2
    scene.cycles.use_denoising = False
    x, y, z, scale = relief(name, size)
    # A regular grid of actual faces provides the shading normals to Cycles.
    n = len(x)
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=n-1, y_subdivisions=n-1, size=1)
    source = bpy.context.object
    grid = source.data
    assert len(grid.vertices) == n*n
    grid.vertices.foreach_set('co', np.stack((x,y,z), axis=-1).astype('f').ravel())
    grid.polygons.foreach_set('use_smooth', np.ones(len(grid.polygons), dtype=bool))
    grid.update()
    material = bpy.data.materials.new(name)
    source.data.materials.append(material)
    tree = material.node_tree
    geo = tree.nodes.new("ShaderNodeNewGeometry")
    normal = tree.nodes.new("ShaderNodeVectorMath")
    normal.operation = "MULTIPLY_ADD"
    tree.links.new(geo.outputs['Normal'], normal.inputs[0])
    # Blender V points up, Godot V points down.
    normal.inputs[1].default_value = (.5,-.5,0)
    normal.inputs[2].default_value = (.5,.5,.5)
    packed = tree.nodes.new("ShaderNodeVectorMath")
    packed.operation = "MULTIPLY_ADD"
    tree.links.new(geo.outputs['Position'], packed.inputs[0])
    packed.inputs[1].default_value = (0,0,.30/scale)
    tree.links.new(normal.outputs[0], packed.inputs[2])
    emit = tree.nodes.new("ShaderNodeEmission")
    tree.links.new(packed.outputs[0], emit.inputs[0])
    tree.links.new(emit.outputs[0], tree.nodes.get("Material Output").inputs[0])

    bpy.ops.mesh.primitive_plane_add(size=1)
    target = bpy.context.object
    low = bpy.data.materials.new("Receiver")
    target.data.materials.append(low)
    tex = low.node_tree.nodes.new('ShaderNodeTexImage')
    img = bpy.data.images.new(name, size, size, alpha=False, is_data=True)
    tex.image = img
    low.node_tree.nodes.active = tex
    source.select_set(True)
    result = bpy.ops.object.bake(type='EMIT', use_selected_to_active=True,
                                 cage_extrusion=.05, max_ray_distance=.1, margin=0)
    assert 'FINISHED' in result
    pixels = np.empty(size*size*4, dtype='f')
    img.pixels.foreach_get(pixels)
    rgb = pixels.reshape(-1,4)[:,:3]
    print("BAKE", name, len(grid.polygons), size, rgb.mean(0), rgb.std(0), flush=True)
    assert np.isfinite(rgb).all() and (abs(rgb.mean(0)-.5)<.055).all()
    # Reject flat surfaces and holes left by a missed projection ray.
    assert rgb[:, :2].std()>.015 and rgb[:, 2].std()>.05 and not (rgb.max(1)==0).any()
    img.file_format = 'PNG'
    img.filepath_raw = str(OUT / (name+".png"))
    img.save()


if __name__ == "__main__":
    for tile, width in [('Linen',512), ('Timber',1024), ('Loam',1024),
                        ('Bark',1024), ('Sward',1024), ('Planks',1024)]:
        bake(tile, width)
