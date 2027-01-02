"""What lies and stands on the land of the Restless Dunes, and things from their mock-up that the game doesn't use yet: dune.blend. See rosters.py.

What blocks is pale and high (sand) or dark and layered (rock); the ground one walks on is dull and flat. Deposits stand on a dark, damp spot that no sand has.
The sand itself is no model: the game draws it (DriftField.cs, WalkingDuneMesh.cs).
"""

import math
import random

from build_models import C, COLORS, MODELS, SN, ball, box, cone, limb, model, path, ring
from land_parts import boulder
from mathutils import Vector
from pictures import at

MODELS.clear()

COLORS.update({
    "rock": "65503f", "rocklight": "7f6752", "rockmid": "523f34", "rockdark": "3d3029",
    "lime": "a28c6d", "limelight": "b8a280", "limemid": "8a765b", "limedark": "6b5a46",
    "bone": "d3c6a6", "bonedark": "a89c84", "dry": "8d8052", "drydark": "6c6140", "cactus": "66754e", "cactusdark": "4f5c3e", "bloom": "9c5a50",
    "timber": "7c6145", "timberdark": "5a4634", "cloth": "cdbf9f", "clothstripe": "8b5a4b", "water": "3f7f88", "waterlight": "6ba3a6",
    "damp": "54483a", "damplight": "625544", "pot": "94664c", "potdark": "74503d",
    "hide": "8f6f4d", "hidedark": "6b523a", "hidelight": "a08460", "ink": "2b2722", "pack": "6f5a6a",
    "stem": "7a6a66", "stemlight": "96847c",
})
PI = math.pi
ROCK = ("rocklight", "rock", "rockmid", "rockdark")


# --- Obstacles: rock that the sand has worn thin at its foot -------------------------------------------------------------

def yardang(rnd, x, y, width, length, height):
    """Layers of rock, the lowest worn in, the top wide and level."""
    layers = max(3, round(height / 0.45))
    z = -0.1
    turn = rnd.uniform(-0.2, 0.2)
    for i in range(layers):
        t = i / (layers - 1)
        k = 0.72 + 0.3 * math.sin(min(1.0, t * 1.25) * PI * 0.62) - 0.12 * (i % 2)
        tall = (height + 0.1) / layers * rnd.uniform(0.85, 1.15)
        sx, sy = width * k, length * k
        o = cone(("rocklight" if i == layers - 1 else "rock" if i % 2 else "rockmid") if i else "rockdark", (x + rnd.uniform(-0.05, 0.05), y + rnd.uniform(-0.05, 0.05), z + tall / 2), 0.5, 0.48, tall, rot=(0, 0, turn + rnd.uniform(-0.12, 0.12)), n=9)
        import bpy
        o = bpy.context.object
        o.scale = (sx, sy, 1)
        z += tall * 0.97


@model(None)
def dune_rocks_low():
    rnd = random.Random(3)
    yardang(rnd, -0.15, 0.1, 2.4, 2.2, 1.9)
    yardang(rnd, 0.85, -0.85, 1.1, 1.1, 0.9)


def _row(rnd, along):
    for a, b, w, l, h in ((-2.1, 0.1, 2.5, 2.4, 2.0), (0.25, -0.05, 2.7, 2.9, 2.9), (2.3, 0.05, 2.3, 2.1, 1.6), (1.4, 1.1, 1.0, 1.0, 0.8)):
        yardang(rnd, *((b, a, l, w, h) if along == "y" else (a, b, w, l, h)))


@model(None)
def dune_rocks_deep():
    _row(random.Random(5), "y")


@model(None)
def dune_rocks_wide():
    _row(random.Random(8), "x")


# --- Deposits -------------------------------------------------------------------------------------------------------------

def drum(x, y, z, r, h, m="lime", rot=(0, 0, 0)):
    cone(m, (x, y, z), r, r * 0.97, h, rot=rot, n=10)


@model(None)
def dune_ruin():
    """Stone: what is left of a house nobody remembers. Worked blocks and the drums of a column."""
    rnd = random.Random(7)
    box("limedark", (0, 0, 0.05), (1.5, 1.3, 0.1), rot=(0, 0, 0.1))
    for i in range(3):
        drum(-0.3, 0.2, 0.28 + 0.34 * i, 0.3, 0.33, ("lime", "limemid", "limelight")[i], (0, 0.02 * i, 0.3 * i))
    drum(0.42, -0.35, 0.28, 0.27, 0.5, "limemid", (PI / 2, 0, 0.9))
    for x, y, z, s, a in ((0.42, 0.32, 0.26, 0.5, 0.2), (0.45, 0.3, 0.58, 0.36, 0.7), (-0.42, -0.42, 0.22, 0.42, -0.3)):
        box(rnd.choice(("lime", "limelight", "limemid")), (x, y, z), (s, s * 0.75, s * 0.7), rot=(0, 0, a), top=0.95)


@model(None)
def dune_well():
    """Water: a well that never moves, with a cloth over it."""
    box("damp", (0, 0, 0.02), (1.9, 1.9, 0.04), rot=(0, 0, PI / 4), top=0.9)
    for i in range(10):
        a = i * PI / 5
        box("limelight" if i % 2 else "lime", (C(a) * 0.62, SN(a) * 0.62, 0.24), (0.34, 0.24, 0.48), rot=(0, 0, a + PI / 2))
    cone("water", (0, 0, 0.3), 0.52, 0.52, 0.05, n=10)
    cone("waterlight", (-0.1, 0.1, 0.335), 0.22, 0.2, 0.02, n=8)
    for x, y in ((-0.95, -0.8), (0.95, -0.8), (-0.95, 0.8), (0.95, 0.8)):
        limb("timberdark", (x, y, -0.1), (x * 0.97, y * 0.97, 1.5 + 0.25 * (y > 0)), 0.05, n=5)
    for i in range(4):  # The cloth covers the back half only, so that the water shows from above.
        x = -0.72 + i * 0.48
        box("clothstripe" if i % 2 else "cloth", (x, 0.55, 1.62 + 0.03 * (i in (0, 3))), (0.47, 0.8, 0.035), rot=(0.3, 0, 0))
    limb("timber", (-0.75, 0, 0.95), (0.75, 0, 0.95), 0.05, n=5)
    for x in (-0.72, 0.72):
        limb("timber", (x, 0, 0.3), (x, 0, 1.0), 0.05, n=5)
    cone("timber", (0.15, -0.05, 0.55), 0.1, 0.13, 0.18, n=7)
    for x, y in ((0.8, -0.6), (0.62, -0.84)):
        cone("pot", (x, y, 0.15), 0.12, 0.17, 0.26, n=8)
        cone("potdark", (x, y, 0.32), 0.1, 0.12, 0.07, n=8)


# --- What stands along the sand ------------------------------------------------------------------------------------------

@model(None)
def dune_rim_column():
    for i in range(3):
        drum(0.05 * i, 0.08 * i, 0.3 + 0.5 * i, 0.42, 0.5, ("limemid", "lime", "limelight")[i], (0.07, 0.05, 0.4 * i))
    drum(1.05, -0.35, 0.3, 0.38, 0.75, "lime", (PI / 2, 0, 0.6))
    box("limemid", (-0.95, 0.1, 0.2), (0.8, 0.55, 0.5), rot=(0.1, 0.15, 0.4))


@model(None)
def dune_rim_wall():
    """The corner of a house, as high as the wind left it."""
    for i in range(5):
        for j in range((4, 3, 3, 2, 1)[i]):
            box(("lime", "limemid", "limelight")[(i + j) % 3], (-1.1 + 0.62 * j + 0.28 * (i % 2), 0.1, 0.2 + 0.4 * i), (0.6, 0.42, 0.39), rot=(0, 0.02 * (i - 2), 0.02 * j))
    for i in range(2):
        box("lime", (-1.15, -0.5 - 0.0 * i, 0.2 + 0.4 * i), (0.42, 0.75, 0.39))
    box("limemid", (0.7, -0.6, 0.15), (0.6, 0.42, 0.36), rot=(0.15, 0.1, 0.7))


@model(None)
def dune_rim_cactus():
    rnd = random.Random(4)
    for x, y, k in ((0, 0, 1.0), (0.7, 0.3, 0.62)):
        with at(x, y, 0, x, s=k):
            limb("cactus", (0, 0, -0.1), (0, 0, 1.5), 0.2, 0.16, n=8)
            ball("cactus", (0, 0, 1.5), 0.16, sub=1)
            for s, z in ((1, 0.65), (-1, 0.95)):
                path("cactusdark", [(0, 0, z), (0.44 * s, 0, z + 0.05), (0.46 * s, 0, z + 0.5)], 0.12, 0.1, n=7)
                ball("cactus", (0.46 * s, 0, z + 0.52), 0.1, sub=1)
            ball("bloom", (0, 0, 1.67), 0.08, sub=1)
    _tuft(rnd, -0.5, -0.3, 0.6)


def _tuft(rnd, x, y, r, n=9):
    for i in range(n):
        a = i * 2.4
        q = r * rnd.uniform(0.45, 1)
        limb("dry" if i % 3 else "drydark", (x, y, 0), (x + C(a) * q, y + SN(a) * q, r * rnd.uniform(0.5, 1.0)), 0.035, 0.01, n=3)


@model(None)
def dune_rim_bush():
    rnd = random.Random(6)
    for x, y, r in ((0, 0, 0.85), (0.7, -0.35, 0.55), (-0.65, 0.25, 0.5)):
        _tuft(rnd, x, y, r, 12)


# --- What sticks out of the dunes ------------------------------------------------------------------------------------------

@model(None)
def dune_old_arch():
    """The upper half of a gate."""
    for x in (-1.45, 1.45):
        for i in range(3):
            box("limelight" if i % 2 else "lime", (x, 0, 0.1 + i * 0.72), (0.85, 0.85, 0.7), rot=(0, 0, 0.03 * i))
    for i in range(7):
        a = PI * i / 6
        box("limemid" if i % 2 else "limelight", (C(a) * 1.45, 0, 2.05 + SN(a) * 1.15), (0.66, 0.8, 0.62), rot=(0, -a + PI / 2, 0))
    box("lime", (0, 0, 3.6), (1.5, 0.95, 0.28))
    box("limemid", (2.6, -0.5, 0.4), (0.8, 0.6, 0.6), rot=(0.1, 0.3, 0.5))


@model(None)
def dune_old_ribs():
    """The ribs of something large."""
    for i in range(6):
        x = -1.9 + i * 0.76
        t = 2.5 - abs(i - 2) * 0.34
        for s in (1, -1):
            path("bone", [(x, 0.95 * s, -0.4), (x, 1.2 * s, t * 0.45), (x + 0.04, 0.88 * s, t * 0.85), (x + 0.05, 0.16 * s, t)], 0.13, 0.06, n=6)
        ball("bonedark", (x + 0.05, 0, t), (0.26, 0.17, 0.15), sub=1)


@model(None)
def dune_old_obelisk():
    box("lime", (0, 0, 1.2), (0.95, 0.95, 3.4), rot=(0.1, 0.13, 0.3), top=0.66)
    box("limelight", (0.37, -0.28, 3.02), (0.62, 0.62, 0.5), rot=(0.1, 0.13, 0.3), top=0.1)
    for z in (0.9, 1.6):
        box("limedark", (0.12 * z, -0.1 * z, z), (0.96 - 0.07 * z, 0.96 - 0.07 * z, 0.09), rot=(0.1, 0.13, 0.3))


@model(None)
def dune_old_tower():
    """The top floor of a tower with a dome."""
    cone("lime", (0, 0, 0.6), 1.3, 1.22, 1.6, n=10)
    cone("limemid", (0, 0, 1.45), 1.42, 1.42, 0.2, n=10)
    ball("limelight", (0, 0, 1.5), (1.15, 1.15, 0.95), sub=2)
    cone("limedark", (0, 0, 2.6), 0.1, 0.03, 0.6, n=6)
    for i in range(5):
        a = i * 2 * PI / 5 - 0.5
        box("ink", (C(a) * 1.22, SN(a) * 1.22, 0.95), (0.12, 0.36, 0.6), rot=(0, 0, a))


@model(None)
def dune_old_trunk():
    """Petrified trunks that the wind shows."""
    limb("stem", (-1.8, 0.2, 0.25), (1.7, -0.3, 0.5), 0.42, 0.3, n=9)
    limb("stemlight", (1.7, -0.3, 0.5), (1.74, -0.305, 0.503), 0.25, n=9)
    limb("stem", (0.5, 0.8, -0.2), (0.9, 1.1, 2.1), 0.34, 0.24, n=8)
    limb("stemlight", (0.9, 1.1, 2.1), (0.905, 1.105, 2.13), 0.2, n=8)
    limb("stem", (0.2, 0, 0.5), (0.7, -0.9, 1.1), 0.14, 0.08, n=6)


@model(None)
def dune_gate():
    """The landmark of a base: the gate that the last Storm freed."""
    dune_old_arch()
    for x in (-1.45, 1.45):
        box("limedark", (x, -0.44, 1.2), (0.5, 0.05, 1.1))
    box("limemid", (-2.6, 0.2, 0.5), (0.7, 0.7, 1.3), rot=(0.1, -0.18, 0.3), top=0.9)


# --- Flat things -----------------------------------------------------------------------------------------------------------

@model(None)
def dune_stones():
    rnd = random.Random(4)
    for x, y, r in ((0, 0, 0.26), (0.28, 0.16, 0.16), (-0.24, 0.22, 0.14), (0.08, -0.28, 0.12)):
        boulder(rnd, (x, y, 0), (r * 1.3, r * 1.1, r * 0.75), ("rock", "rockmid", "rocklight"))


@model(None)
def dune_shards():
    rnd = random.Random(12)
    for i in range(5):
        a, r = i * 2.4, 0.08 + 0.09 * i
        box(("limemid", "pot", "lime")[i % 3], (C(a) * r, SN(a) * r, 0.04), (rnd.uniform(0.12, 0.28), rnd.uniform(0.1, 0.18), 0.06), rot=(rnd.uniform(-0.15, 0.15), 0, a), top=0.9)


@model(None)
def dune_tuft():
    _tuft(random.Random(5), 0, 0, 0.36, 9)


@model(None)
def dune_bones():
    for i in range(4):
        path("bone", [(-0.3 + i * 0.2, -0.22, 0.02), (-0.3 + i * 0.2, 0, 0.13), (-0.28 + i * 0.2, 0.2, 0.03)], 0.03, 0.02, n=4)
    ball("bonedark", (0.5, 0, 0.09), (0.16, 0.1, 0.1), sub=1)


# --- Who lives there ---------------------------------------------------------------------------------------------------------

@model(None)
def dune_beast():
    ball("hide", (0, 0, 1.3), (0.85, 0.45, 0.45))
    ball("hidedark", (0.05, 0, 1.68), (0.42, 0.3, 0.33), sub=1)
    path("hide", [(0.7, 0, 1.4), (1.15, 0, 1.45), (1.35, 0, 2.05)], 0.22, 0.13)
    ball("hidelight", (1.5, 0, 2.12), (0.3, 0.15, 0.16))
    limb("hidedark", (1.55, 0, 2.1), (1.85, 0, 2.0), 0.12, 0.08)
    for x in (-0.55, 0.5):
        for y in (-0.24, 0.24):
            path("hide", [(x, y, 1.1), (x + 0.06, y, 0.6), (x, y, 0)], 0.13, 0.07)
    for y in (-0.5, 0.5):
        box("timber", (-0.1, y, 1.3), (0.7, 0.25, 0.5))
        box("pack", (-0.1, y * 1.28, 1.35), (0.5, 0.03, 0.3))
    limb("hidedark", (-0.8, 0, 1.4), (-1.0, 0, 0.8), 0.04, 0.02)


@model(None)
def dune_tent():
    """The tent of the caravan people, open to the front."""
    for i in range(6):
        x = -1.25 + i * 0.5
        m = "clothstripe" if i % 2 else "cloth"
        box(m, (x, 0.48, 0.95), (0.49, 1.25, 0.05), rot=(-0.72, 0, 0))
        box(m, (x, -0.55, 1.3), (0.49, 1.15, 0.05), rot=(0.16, 0, 0))
    for x in (-1.45, 1.45):
        limb("timberdark", (x, -1.05, 0), (x, -1.05, 1.25), 0.05, n=5)
        limb("timberdark", (x, 0, 0), (x, 0, 1.45), 0.05, n=5)
    box("clothstripe", (0, -0.5, 0.03), (1.9, 1.1, 0.04))
    for x, y in ((-0.8, -0.2), (0.9, -0.1), (0.6, -0.35)):
        cone("pot", (x, y, 0.22), 0.14, 0.2, 0.36, n=8)
    box("timber", (-0.2, -0.15, 0.2), (0.5, 0.35, 0.32))


@model(None)
def dune_ray():
    """A sand ray asleep, with sand on its wings."""
    import bpy
    from build_models import mat
    half = [(0.95, 0.12), (0.8, 0.42), (0.5, 0.8), (0.1, 1.2), (-0.25, 1.5), (-0.3, 1.1), (-0.45, 0.7), (-0.7, 0.35)]
    outline = half + [(x, -y) for x, y in reversed(half)]
    n = len(outline)
    inner = [(x * 0.55 - 0.02, y * 0.36, 0.3 if x > -0.3 else 0.2) for x, y in outline]
    verts = [(0.1, 0, 0.36)] + inner + [(x, y, 0.02) for x, y in outline]
    faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    faces += [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)]
    mesh = bpy.data.meshes.new("ray")
    mesh.from_pydata(verts, [], faces)
    for m in ("hide", "hidelight", "hidedark"):
        mesh.materials.append(mat(m))
    for f in mesh.polygons:
        f.material_index = 2 if f.index < n else (1 if f.index % 5 == 0 else 0)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("ray", mesh))
    path("hidedark", [(-0.6, 0, 0.12), (-1.5, 0.15, 0.06), (-2.1, -0.1, 0.04)], 0.07, 0.02, n=5)
    for y in (-0.17, 0.17):
        ball("ink", (0.5, y, 0.27), 0.055, sub=1)


for other in [name for name in MODELS if not name.startswith("dune_")]:
    del MODELS[other]
