"""Run with Blender 4.3, --background --python-exit-code 1 --python props.py -- <source>."""
import math
from pathlib import Path
import struct
import sys

import bpy
from mathutils import Vector

# Each source has one mesh, one albedo and no armature. Preserve its split
# normals and UV islands. No glTF parser or Blender installation in the player.
MODELS = {
    '1940s_street_lamp': ('Street', 3600, 256),
    'anthropomorphic_cat': ('Keeper', 4800, 512),
    'brass_pendant_ceiling_lamp': ('Pendant', 3700, 256),
    'dark_walnut_wooden_door': ('Walnut', 3300, 256),
    'small_wooden_shelf': ('Shelf', 6500, 512),
    'vintage_neon_ring': ('Ring', 4400, 256),
}


def pose(m):
    # The bookkeeper is supplied in a T pose. Relax the shoulders, letting
    # the book and watch hang at different heights like the pans of the scale.
    for v in m.vertices:
        r, h = abs(v.co.y), v.co.z
        if r < .085 or h < .45:
            continue
        side = 1 if v.co.y > 0 else -1
        w = min(1., (r - .085) / .065, (h - .45) / .09)
        w = w * w * (3 - 2 * w)
        a = math.radians(29 if side > 0 else 43) * w
        d = min(r - .085, .296)
        y = .085 + d * math.cos(a) + (h - .726) * math.sin(a) + max(0., r - .381)
        z = .726 - d * math.sin(a) + (h - .726) * math.cos(a)
        # Gradually stop the rotation at the wrist, so the chain hangs vertically.
        wrist = min(1., max(0., (r - .335) / .048))
        v.co.y = side * (y - (h - .697) * math.sin(a) * wrist)
        v.co.z = z + (h - .697) * (1 - math.cos(a)) * wrist
    m.update()


def pack(src, output, name, budget, size):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(src))
    obj, = [o for o in bpy.context.selected_objects if o.type == 'MESH']
    bpy.context.view_layer.objects.active = obj
    mat = obj.data.materials[0]
    main, = [node for node in mat.node_tree.nodes if node.type == 'BSDF_PRINCIPLED']
    tex = main.inputs['Base Color'].links[0].from_node.image
    tex.scale(size, size)
    tex.filepath_raw = str(output / (name + 'Map.jpg'))
    tex.file_format = 'JPEG'
    tex.save()
    for v in obj.data.vertices:
        v.co = obj.matrix_world @ v.co
    obj.matrix_world.identity()
    positions = [v.co.copy() for v in obj.data.vertices]
    lo, hi = [Vector(fn(p[j] for p in positions) for j in range(3)) for fn in (min, max)]
    foot = Vector(((lo.x + hi.x) * .5, (lo.y + hi.y) * .5, lo.z))
    for v in obj.data.vertices:
        v.co = (v.co - foot) / (hi.z - lo.z)
    if name == 'Keeper':
        pose(obj.data)
    obj.data.update()
    obj.data.calc_loop_triangles()
    count = len(obj.data.loop_triangles)
    if count > budget:
        mod = obj.modifiers.new('Reduce', 'DECIMATE')
        mod.ratio = budget / count
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    mesh = obj.data
    mesh.calc_loop_triangles()
    vertices, indices = {}, []
    for tri in mesh.loop_triangles:
        for loop in reversed(tri.loops):
            v = mesh.vertices[mesh.loops[loop].vertex_index]
            n = mesh.corner_normals[loop].vector
            u, t = mesh.uv_layers.active.data[loop].uv
            x, y, z = v.co
            # +X faces out in Blender. In Unity the counter faces -Z.
            key = struct.pack('<8f', y, z, -x, n.y, n.z, -n.x, u, t)
            indices.append(vertices.setdefault(key, len(vertices)))
    assert len(vertices) < 65535 and 0 < len(indices) <= budget * 3
    with (output / (name + '.rsprop')).open('wb') as f:
        f.write(struct.pack('<4sII', b'RSP1', len(vertices), len(indices)))
        for key in vertices:
            f.write(key)
        f.write(struct.pack('<%dH' % len(indices), *indices))
    print('PROP', name, count, len(indices) // 3, len(vertices), size, flush=True)


source = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
dest = Path(__file__).resolve().parents[2] / 'Assets/RiggedScale/Resources/Showcase'
dest.mkdir(parents=True, exist_ok=True)
for key, args in MODELS.items():
    pack(source / (key + '_3d_model.glb'), dest, *args)
