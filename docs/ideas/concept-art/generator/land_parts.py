"""What the models of the land share with those of the Deposits: colours, stones and leaves."""

import bmesh
import bpy
from build_models import COLORS, GLOW, mat
from mathutils import Vector

COLORS.update({
    "fir": "2f5240", "firlight": "3d664b", "firdark": "24402f",
    "oak": "315a37", "oaklight": "416d41", "oakdark": "26472f", "oaklime": "76963a", "oakdeep": "3f4d28",
    "amber": "b9772c", "amberlight": "cf9138", "amberdark": "8a5526",
    "trunk": "4f3a2a", "trunklight": "664b35", "cut": "c49a66",
    "blade": "6d8a3e", "bladelight": "8fa84c", "bladedark": "4d6b35",
    "shrub": "3a6438", "shrublight": "4d783d", "shrubdark": "2d4e2d",
    "petalwhite": "efe9d6", "petalyellow": "e6c04a", "petalblue": "8f9bd8", "capbrown": "a5825c", "capbrownlight": "c2a27a",
    "frond": "4a7436", "frondlight": "64903f", "fronddark": "35592c", "broadleaf": "5b8a45", "broadleaflight": "7aa552", "broadleafdark": "44703a",
    "fallen": "6f5c49", "fallendark": "54453a", "earthlight": "7a5a3f", "earthbrown": "694c35", "earthdark": "563d2b",
    "shoot": "5f9447", "shootlight": "7fb153",
    "granite": "7b8285", "granitelight": "979d9c", "granitedark": "565d64", "lichen": "56683c", "lichenlight": "697a43",
    "orerock": "59616c", "orerocklight": "747d87", "orerockdark": "404852", "oregold": "d9923a", "oregoldlight": "f0b95c",
    "geode": "3a3446", "geodelight": "524a62",
    "petrified": "94685a", "petrifiedlight": "aa7d6b", "petrifieddark": "6f4b42", "petricut": "cdb092", "petriheart": "b5563f",
    "scree": "6c6577", "screelight": "857e90", "screedark": "474150",
    "deadwood": "5f4d4c", "deadwoodlight": "75615d",
})
GLOW.update({"spire": "8a55f0", "spirelight": "b592ff", "spiredark": "6236c4", "splinterviolet": "a274ff",
             "ridgecrystal": "7436ee", "ridgecrystallight": "8f52ff", "ridgecrystaldark": "4e20c4"})


def shade(names, rnd, part=None, by_height=True):
    """Gives every face of what was made last a colour of `names`, from light to dark: those that look up the lightest."""
    o = part or bpy.context.object
    o.data.materials.clear()
    for name in names:
        o.data.materials.append(mat(name))
    bpy.context.view_layer.update()
    turned = o.matrix_world.to_3x3()
    for face in o.data.polygons:
        up = (turned @ face.normal).normalized().z if by_height else 0.0
        at = 0.5 - up * 0.42 + rnd.uniform(-0.3, 0.3)
        face.material_index = max(0, min(len(names) - 1, int(at * len(names))))
    return o


def boulder(rnd, at, size, names, turn=None):
    """A stone with few, large faces."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2 if max(size) > 0.5 else 1, radius=1)
    o = bpy.context.object
    for v in o.data.vertices:
        k = rnd.uniform(0.86, 1.08)
        v.co = (v.co.x * size[0] / 2 * k, v.co.y * size[1] / 2 * k, v.co.z * size[2] * 0.62 * k)
    o.location = (at[0], at[1], at[2] + size[2] * 0.36)
    o.rotation_euler = (0, 0, rnd.uniform(0, 6) if turn is None else turn)
    if max(size) > 0.5:  # Fewer, larger faces than a ball has.
        lighter = o.modifiers.new("facets", "DECIMATE")
        lighter.ratio = 0.5
        bpy.ops.object.modifier_apply(modifier=lighter.name)
    return shade(names, rnd)


def leaves(rows, names, rnd):
    """Leaves of one mesh: each row of `rows` is the middle line of one, as (point, half its width there), and it folds up along that line."""
    mesh = bmesh.new()
    for row in rows:
        ribs = []
        for i, (at, wide) in enumerate(row):
            ahead = row[min(i + 1, len(row) - 1)][0] - row[max(i - 1, 0)][0]
            side = Vector((-ahead.y, ahead.x, 0))
            side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
            ribs.append((mesh.verts.new(at - side * wide + Vector((0, 0, wide * 0.35))), mesh.verts.new(at), mesh.verts.new(at + side * wide + Vector((0, 0, wide * 0.35)))))
        for low, high in zip(ribs, ribs[1:]):
            mesh.faces.new((low[0], low[1], high[1], high[0]))
            mesh.faces.new((low[1], low[2], high[2], high[1]))
    bmesh.ops.triangulate(mesh, faces=mesh.faces)
    bmesh.ops.dissolve_degenerate(mesh, dist=1e-4, edges=mesh.edges)
    for face in mesh.faces:  # Seen from above.
        face.normal_update()
        if face.normal.z < 0:
            face.normal_flip()
    data = bpy.data.meshes.new("leaves")
    mesh.to_mesh(data)
    mesh.free()
    o = bpy.data.objects.new("leaves", data)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    return shade(names, rnd, o, by_height=False)
