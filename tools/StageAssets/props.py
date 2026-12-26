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
    '1940s_street_lamp': ('Street', 5000),
    'anthropomorphic_cat': ('Keeper', 5000),
    'brass_pendant_ceiling_lamp': ('Pendant', 13000),
    'dark_walnut_wooden_door': ('Walnut', 4000),
    'small_wooden_shelf': ('Shelf', 19500),
    'vintage_neon_ring': ('Ring', 13500),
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


def texture(tex, target, size):
    # Leave the colour space of the glTF material intact. In particular the
    # OpenGL tangent normals and the roughness/metal channels are linear data.
    if tex.size[0] > size:
        tex.scale(size, size)
    tex.filepath_raw = str(target)
    tex.file_format = 'JPEG'
    tex.save()


def pack(src, output, name, budget):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(src))
    obj, = [o for o in bpy.context.selected_objects if o.type == 'MESH']
    bpy.context.view_layer.objects.active = obj
    mat = obj.data.materials[0]
    main, = [node for node in mat.node_tree.nodes if node.type == 'BSDF_PRINCIPLED']
    texture(main.inputs['Base Color'].links[0].from_node.image, output / (name + 'Map.jpg'), 2048)
    if main.inputs['Normal'].is_linked:
        normal = main.inputs['Normal'].links[0].from_node.inputs['Color'].links[0].from_node.image
        split = main.inputs['Roughness'].links[0].from_node
        material = split.inputs[0].links[0].from_node.image
        assert normal.colorspace_settings.name == material.colorspace_settings.name == 'Non-Color'
        texture(normal, output / (name + 'Relief.jpg'), 1024)
        texture(material, output / (name + 'Finish.jpg'), 1024)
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
        # The imported split normals belong to the T-pose. Recompute them
        # before Unity builds tangent frames for the shoulders and wrists.
        if obj.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    obj.data.update()
    obj.data.calc_loop_triangles()
    count = len(obj.data.loop_triangles)
    # The full mesh is the desktop master. A second mesh is built only
    # for the three high-density surfaces, for smaller WebGL installations.
    write_mesh(obj.data, output, name, count)
    if count > budget:
        mod = obj.modifiers.new('Reduce', 'DECIMATE')
        mod.ratio = budget / count
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        write_mesh(obj.data, output, name + 'Far', budget)


def write_mesh(mesh, output, name, budget):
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
    assert len(vertices) <= 300000 and 0 < len(indices) <= budget * 3
    with (output / (name + '.rsprop')).open('wb') as f:
        f.write(struct.pack('<4sII', b'RSP2', len(vertices), len(indices)))
        for key in vertices:
            f.write(key)
        f.write(struct.pack('<%dI' % len(indices), *indices))
    print('PROP', name, budget, len(indices) // 3, len(vertices), flush=True)


source = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
dest = Path(__file__).resolve().parents[2] / 'Assets/RiggedScale/Resources/Showcase'
dest.mkdir(parents=True, exist_ok=True)
for key, args in MODELS.items():
    pack(source / (key + '_3d_model.glb'), dest, *args)
