# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Render the actual glTF exports with Blender Cycles, before the Godot import.
Example: blender -b --factory-startup --python-exit-code 1 --python art/render.py -- Works Models
"""
from math import ceil, sqrt
from pathlib import Path
import sys
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "build" / "blender"


def render(library):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    path = ROOT / "Game" / "Workshop" / (library+".glb")
    bpy.ops.import_scene.gltf(filepath=str(path),import_shading='NORMALS')
    models = sorted((o for o in scene.objects if o.type=='MESH'), key=lambda o:o.name)
    if not models:
        raise ValueError(f"No meshes in {path}")
    # Project each bounding box onto the same orthographic view. Each
    # cell fits one mesh, regardless of the scale used by the game rig.
    cols = ceil(sqrt(len(models)))
    rows = ceil(len(models)/cols)
    rotation = Vector((-.46,.82,-.63)).to_track_quat('-Z','Y')
    view = rotation.inverted()
    material = bpy.data.materials.new("Tint")
    tree = material.node_tree
    colour = tree.nodes.new("ShaderNodeVertexColor")
    shader = tree.nodes.get("Principled BSDF")
    shader.inputs['Roughness'].default_value = .83
    tree.links.new(colour.outputs['Color'],shader.inputs['Base Color'])
    for i,model in enumerate(models):
        if not model.data.color_attributes:
            raise ValueError(f"No vertex colours on {model.name}")
        if model.name.startswith(('Revetment','Ladder')):
            model.rotation_euler.z = 3.14159265
        model.data.materials.clear()
        model.data.materials.append(material)
        # In game, the two flag coordinates are replaced with a flag shader.
        # Use plain linen in the geometry render, leaving the GLB untouched.
        if model.name.startswith(('Cabin','Staff','Factory','Hangar')):
            mesh = model.data
            for loop,uv in zip(mesh.loops,mesh.uv_layers.active.data,strict=True):
                if abs(uv.uv.x-23)<.01:
                    attr = mesh.color_attributes.active_color
                    attr.data[loop.vertex_index if attr.domain=='POINT' else loop.index].color = (.85,.79,.69,1)
        box = [view @ (model.rotation_euler.to_matrix() @ Vector(p)) for p in model.bound_box]
        center = sum(box,Vector())/8
        scale = .43/max(max(abs(v.x-center.x),abs(v.y-center.y)) for v in box)
        model.scale = (scale,)*3
        cell = Vector((i%cols-(cols-1)/2,(rows-1)/2-i//cols,0))
        model.location = rotation @ (cell-center*scale)
        print(f"{library} {i//cols+1}/{i%cols+1} {model.name}")

    bpy.ops.object.camera_add(location=rotation @ Vector((0,0,20)),rotation=rotation.to_euler())
    camera = bpy.context.object
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = cols
    scene.camera = camera
    scene.world = bpy.data.worlds.new("Sky")
    background = scene.world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (.58,.61,.66,1)
    bpy.ops.object.light_add(type='SUN',rotation=(.73,.46,-.32))
    sun = bpy.context.object.data
    sun.energy = 3.2
    sun.angle = .19
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 12
    scene.cycles.max_bounces = 2
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 256*cols
    scene.render.resolution_y = 256*rows
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = str(OUT / (library+".png"))
    assert 'FINISHED' in bpy.ops.render.render(write_still=True)
    print("CYCLES",library,len(models),scene.render.filepath)


if __name__ == "__main__":
    OUT.mkdir(parents=True,exist_ok=True)
    for name in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ('Works','Models')):
        render(name)
