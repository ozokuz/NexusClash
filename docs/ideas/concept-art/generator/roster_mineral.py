"""The Obstacles of the Mineral Planet: rocks of one piece with the dust they stand in. See rosters.py.

They belong to no Faction. Each fills one Obstacle size of match_rules.tres, as Units have to walk
round all of it: 3 by 3 and 2 high, and a ridge of 3 by 7 and 3 high, along either axis. The
colours are those of docs/ideas/modes/art/environments/mineral_planet.webp. The light comes from
above in the game, so the faces that look up are the pale ones, where dust lies.
"""

import random

import bpy
from build_models import COLORS, mat, model
from mathutils import Vector

COLORS["regolith"] = "8b8592"
COLORS["regolithmid"] = "625c6b"
COLORS["regolithdark"] = "3f3b47"


def crag(rnd, loc, size, turn=0.0, lean=(0.0, 0.0)):
    """A broken block of `size` around loc, which is the middle of its base. It stays inside that box."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    o = bpy.context.object
    half = Vector((size[0] / 2, size[1] / 2, size[2]))
    for v in o.data.vertices:
        # Between a ball and a block, then dented.
        d = v.co / max(abs(v.co.x), abs(v.co.y), abs(v.co.z)) * 0.55 + v.co * 0.45
        d *= rnd.uniform(0.78, 1.0)
        up = max(d.z, -0.15)
        v.co = (max(-1, min(1, d.x + lean[0] * up)) * half.x, max(-1, min(1, d.y + lean[1] * up)) * half.y, up * half.z)
    for name in ("regolith", "regolithmid", "regolithdark"):
        o.data.materials.append(mat(name))
    o.data.update()
    for face in o.data.polygons:
        up = face.normal.z + rnd.uniform(-0.12, 0.12)
        face.material_index = 0 if up > 0.72 else 1 if up > 0.2 else 2
    o.location = loc
    o.rotation_euler = (0, 0, turn)


def ridge(rnd, along):
    """Crags in a row of 7 m, the tallest off the middle, with stones that fell off between them."""
    def at(a, b, width, length, height, turn=0.0):
        loc, size = ((b, a, 0), (width, length, height)) if along == "y" else ((a, b, 0), (length, width, height))
        crag(rnd, loc, size, turn)
    at(-2.15, 0.1, 2.7, 2.6, 2.0)
    at(0.35, -0.05, 2.9, 3.4, 3.0)
    at(2.35, 0.05, 2.7, 2.2, 1.7)
    at(-0.95, -0.95, 1.0, 1.1, 1.0)
    at(1.5, 0.95, 1.0, 1.2, 1.1)
    at(3.0, -0.95, 0.9, 0.9, 0.6)
    at(-3.0, 0.95, 0.9, 0.9, 0.7)


@model(None)
def mineral_rocks_low():
    rnd = random.Random(3)
    crag(rnd, (-0.2, 0.2, 0), (2.5, 2.5, 2.0), lean=(0.08, 0.0))
    crag(rnd, (0.8, -0.75, 0), (1.35, 1.4, 1.2))
    crag(rnd, (-0.95, -0.95, 0), (1.0, 1.0, 0.7))
    crag(rnd, (1.05, 0.95, 0), (0.8, 0.9, 0.6))


@model(None)
def mineral_rocks_deep():
    ridge(random.Random(5), "y")


@model(None)
def mineral_rocks_wide():
    ridge(random.Random(11), "x")
