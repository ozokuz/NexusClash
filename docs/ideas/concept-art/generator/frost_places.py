"""The places of the Long Frost: the ice that closes its Glades, the circles of its Map events, its hot springs, and the ice round a building that froze shut.
roster_frost.py loads it, so that they are in frost.blend with the rest. Cells of a Glade's ring are 1 by 1 m, as in glades_quiet.py and roster_glades.py.

The rings are cut ice in courses, or ice that came down in lumps, paler than the blocks of the fill and without snow between them, so that nobody takes a ring for a drift.
"""

import math
import random

import bpy
from build_models import C, COLORS, MODELS, SN, ball, box, cone, model, ring
from land_parts import boulder, shade
from mathutils import Matrix
from pictures import at
from roster_frost import ROCK, SNOW

kept = dict(MODELS)
from roster_events import _flags  # noqa: E402  It clears the list and puts its own models on it.

MODELS.clear()
MODELS.update(kept)

COLORS.update({
    "cutice": "86a9ba", "cuticelight": "a8c3cf", "cuticedark": "648799", "cuticedeep": "48697c",
    "iceslab": "93aebc", "iceslabmid": "7f9dae", "iceslabdark": "68879a", "iceslabsnow": "a4b2c2",
    "thawedearth": "5d4a3b", "thawedlight": "705a47",
    "sinter": "b98447", "sinterpale": "cfae6a", "springwater": "4fa39b", "springdeep": "2c7f83",
    "gatewood": "54443a",
})
CUT = ("cuticelight", "cutice", "cuticedark", "cuticedeep")


def cap(rnd, x, y, z, a, b, h=0.16):
    """Snow that lies on something level."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
    o = bpy.context.object
    for v in o.data.vertices:
        k = rnd.uniform(0.9, 1.1)
        v.co = (max(-0.86, min(0.86, v.co.x * 1.25)) * a * k, max(-0.86, min(0.86, v.co.y * 1.25)) * b * k, max(-0.2, v.co.z) * h)
    o.location = (x, y, z)
    shade(SNOW, rnd)


# --- A wall of cut ice ---------------------------------------------------------------------------------------------------

def wall(seed, high, width=1.0):
    """A cell of wall of large blocks of ice, each a little out of line."""
    rnd = random.Random(seed)
    box("cuticedeep", (0, 0, high * 0.46), (width * 0.94, 0.8, high * 0.92))
    z, course = 0.0, 0
    while z < high - 0.05:
        h = min(0.62, high - z)
        split = 0.0 if width > 0.7 and course % 2 else rnd.uniform(-0.16, 0.16)
        for side in (-1, 1):
            for a, b in ((-width / 2, split), (split, width / 2)):
                box("cutice", ((a + b) / 2, side * rnd.uniform(0.34, 0.41), z + h / 2), (b - a - 0.035, 0.24, h - 0.035), rot=(0, 0, rnd.uniform(-0.05, 0.05)), top=0.97)
                shade(CUT, rnd)
        z, course = z + h, course + 1
    return rnd


@model(None)
def frost_wall_a():
    rnd = wall(2, 1.9)
    for x in (-0.25, 0.26):
        box("cuticelight", (x, 0, 2.05), (0.4, 0.8, 0.34), top=0.9)
        shade(CUT, rnd)
    cap(rnd, 0, 0, 2.2, 0.46, 0.5)


@model(None)
def frost_wall_b():
    rnd = wall(4, 1.72)
    cap(rnd, 0.03, 0, 1.7, 0.62, 0.58, 0.26)


@model(None)
def frost_wall_c():
    rnd = wall(6, 1.86)
    box("cuticelight", (-0.2, 0.05, 2.0), (0.5, 0.7, 0.36), rot=(0, 0.06, 0.1), top=0.86)
    shade(CUT, rnd)
    cap(rnd, 0.1, 0, 1.86, 0.5, 0.52, 0.2)


@model(None)
def frost_wall_rest():
    """What stays where it was cut: flat enough to walk over."""
    rnd = random.Random(9)
    for _ in range(8):
        s = rnd.uniform(0.12, 0.26)
        box("cutice", (rnd.uniform(-0.38, 0.38), rnd.uniform(-0.38, 0.38), 0.035), (s, s * 0.7, 0.07), rot=(0, 0, rnd.uniform(0, 3)))
        shade(CUT[:3], rnd)


@model(None)
def frost_gate():
    """The one gate, 3 by 1, with the middle free. Its leaves are apart."""
    for s in (-1, 1):
        with at(s, 0, 0):
            rnd = wall(12 + s, 2.3)
            cap(rnd, 0, 0, 2.32, 0.56, 0.52, 0.24)
        for z in (0.45, 1.35):
            box("dark", (s * 0.51, -0.3, z), (0.06, 0.12, 0.12))
        box("dark", (s * 0.72, -0.54, 1.72), (0.12, 0.14, 0.05))
        box("glow_amber", (s * 0.72, -0.56, 1.58), (0.11, 0.11, 0.2))
    rnd = random.Random(3)
    for i in range(5):
        a = math.pi * (i + 0.5) / 5
        box("cuticelight", (0.58 * C(a), 0, 1.74 + 0.34 * SN(a)), (0.34, 0.76, 0.26), rot=(0, math.pi / 2 - a, 0))
        shade(CUT, rnd)
    cap(rnd, 0, 0, 2.18, 0.5, 0.44, 0.2)


@model(None)
def frost_gate_leaf():
    """The left leaf, 0.5 wide. It turns about the origin and reaches to +X."""
    for i in range(3):
        box("gatewood", (0.09 + i * 0.165, 0, 0.88), (0.155, 0.08, 1.7))
    for z in (0.45, 1.35):
        for y in (-0.045, 0.045):
            box("dark", (0.24, y, z), (0.48, 0.03, 0.09))
    ring("dark", (0.42, -0.08, 0.9), 0.07, 0.018, rot=(math.pi / 2, 0, 0), n=8)


# --- Ice that came down -----------------------------------------------------------------------------------------------------

def lump(rnd, x, y, z, w, d, h):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.object
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.object.mode_set(mode="OBJECT")
    for v in o.data.vertices:
        up = v.co.z > 0
        v.co = [v.co[i] * s * rnd.uniform(0.66 if up else 0.85, 0.98 if up else 1.06) for i, s in enumerate((w, d, h))]
    o.location = (x, y, z)
    o.rotation_euler = (rnd.uniform(-0.22, 0.22), rnd.uniform(-0.22, 0.22), rnd.uniform(0, math.pi))
    shade(CUT, rnd)


def fall(seed, high):
    """A cell of it, too high to look over."""
    rnd = random.Random(seed)
    lump(rnd, -0.05, 0.05, high * 0.24, 0.98, 0.94, high * 0.56)
    lump(rnd, 0.1, -0.05, high * 0.6, 0.78, 0.78, high * 0.48)
    lump(rnd, -0.05, 0.08, high * 0.88, 0.5, 0.48, high * 0.28)
    cap(rnd, -0.03, 0.06, high * 0.99, 0.3, 0.28, 0.14)
    for i in range(4):
        a = i * math.pi / 2 + rnd.uniform(0.2, 1.2)
        s = rnd.uniform(0.3, 0.42)
        lump(rnd, 0.4 * C(a), 0.4 * SN(a), s * 0.35 + (i % 2) * 0.35, s, s, s * 0.9)


@model(None)
def frost_fall_a():
    fall(2, 1.9)


@model(None)
def frost_fall_b():
    fall(7, 2.3)


@model(None)
def frost_fall_c():
    fall(12, 1.7)


@model(None)
def frost_fall_rest():
    rnd = random.Random(4)
    for _ in range(7):
        s = rnd.uniform(0.1, 0.2)
        lump(rnd, rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), 0.02, s, s, 0.07)


# --- The circle of a Map event -------------------------------------------------------------------------------------------------

@model(None)
def frost_circle():
    """Plates of ice laid in rings on 8 by 8 cells, low enough to walk over. Snow lies on some, and some are gone."""
    rnd = random.Random(3)
    cone("iceslabdark", (0, 0, 0.021), 0.52, 0.5, 0.042, n=10)
    for r1, r2, n in ((0.55, 1.3, 7), (1.3, 2.1, 11), (2.1, 2.95, 15), (2.95, 3.9, 20)):
        turn = rnd.uniform(0, 1)
        for i in range(n):
            if rnd.random() < (0.05 if r1 < 2.5 else 0.14):
                continue
            m = rnd.choice(("iceslab", "iceslab", "iceslab", "iceslabmid", "iceslabmid", "iceslabdark", "iceslabsnow"))
            _flags(m, r1, r2, turn + i * 2 * math.pi / n, turn + (i + 1) * 2 * math.pi / n, rnd.uniform(0.026, 0.038))
    # Four blocks that say where it begins, from every side.
    for i in range(4):
        with at(r=i * math.pi / 2 + math.pi / 4):
            box("cuticelight", (3.62, 0, 0.17), (0.34, 0.66, 0.34), top=0.84)
            shade(CUT, rnd)
            cap(rnd, 3.62, 0, 0.33, 0.17, 0.3, 0.1)


# --- A hot spring -----------------------------------------------------------------------------------------------------------------

def blot(rnd, m, r, z, n=14, stray=0.12):
    """A flat patch with an uneven rim."""
    cone(m, (0, 0, z / 2), r, r * 0.985, z, n=n)
    o = bpy.context.object
    strays = [rnd.uniform(1 - stray, 1 + stray) for _ in range(n)]
    for v in o.data.vertices:
        if v.co.xy.length > r * 0.5:
            k = strays[round(math.atan2(v.co.y, v.co.x) / (2 * math.pi) * n) % n]
            v.co = (v.co.x * k, v.co.y * k, v.co.z)


@model(None)
def frost_spring():
    """Warm water in a basin of its own yellow stone, on thawed earth between dark rocks."""
    rnd = random.Random(23)
    blot(rnd, "thawedearth", 1.95, 0.03)
    blot(rnd, "sinter", 1.5, 0.09, stray=0.07)
    blot(rnd, "sinterpale", 1.28, 0.115, stray=0.06)
    blot(rnd, "springwater", 1.1, 0.13, stray=0.05)
    blot(rnd, "springdeep", 0.62, 0.136, stray=0.12)
    for i, s in enumerate((0.62, 0.34, 0.5, 0.28, 0.42, 0.72, 0.3, 0.4, 0.52)):
        a = i * 2 * math.pi / 9 + rnd.uniform(-0.16, 0.16)
        boulder(rnd, (C(a) * 1.55, SN(a) * 1.55, 0), (s, s * 0.85, s * 0.75), ROCK)


# --- Frozen shut ------------------------------------------------------------------------------------------------------------------

@model(None)
def frost_shards():
    """Ice that grew out of the foot of a wall, which is behind it: 1.5 wide, and it leans to the front."""
    rnd = random.Random(29)
    for x, r, h, lean, aside in ((0.0, 0.2, 1.15, 0.5, 0.05), (-0.38, 0.17, 0.8, 0.6, -0.3), (0.36, 0.18, 0.9, 0.55, 0.28), (-0.68, 0.12, 0.45, 0.7, -0.5), (0.66, 0.12, 0.5, 0.7, 0.5)):
        cone("cuticelight", (0, 0, h / 2), r, r * 0.12, h, n=5)
        o = bpy.context.object
        o.data.transform(Matrix.Translation((0, 0, h / 2)))
        o.rotation_euler = (lean, aside, 0)
        o.location = (x, 0.12, -0.06)
        shade(("cuticelight", "cuticelight", "cutice", "cuticedark"), rnd)
    ball("iceslabsnow", (0, 0.05, 0.0), (0.8, 0.24, 0.12))
