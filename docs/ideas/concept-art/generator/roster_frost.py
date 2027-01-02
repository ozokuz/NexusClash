"""What the Long Frost is made of, as far as its mock-up needs it: blocks of ice, snowy pines, dark rocks under snow, what lies on the snow and on the frozen sea, and its own Ice Deposit.
See rosters.py. The colours are those of docs/ideas/modes/art/environments/long_frost.webp, darker, as snow must not glare in the game.

The ice of the fill is cloudy, blunt and lies under snow. The Ice Deposit is clear, pointed and pale blue, and stands on dark rock, so that nobody takes one for the other.
"""

import math
import random

import bpy
from build_models import C, COLORS, GLOW, MODELS, SN, box, cone, limb, mat, model
from land_parts import boulder, shade
from mathutils import Matrix, Vector
from pictures import at, load, picture
from roster_deposits import slab
from roster_land import blades, skirt
from roster_mineral import crag

MODELS.clear()

COLORS.update({
    "snowtop": "b2bdcb", "snowmid": "96a4b7", "snowlow": "7388ab",
    "blockface": "4f8fae", "blockdeep": "2f6c8f", "blockpale": "7db2c8", "blockdark": "245672",
    "ripple": "8996ab", "ripplelight": "9ba8bb",
    "needle": "2b4a45", "needledark": "1d3634", "needlelight": "3b5e55",
    "barkcold": "40342f",
    "frostrock": "3b404c", "frostrockdark": "262a34", "frostrocklight": "525867",
    "brownstone": "7d6c5c", "brownstonelight": "9b8a76", "brownstonedark": "584b41",
    "reedcold": "8b8268", "reedcoldlight": "a89e80",
})
# Pale, near the Ice that is gathered and its colour on the Minimap: far from the Cyan Side, and bluer than snow and Salt.
GLOW.update({"clearice": "93d3ec", "clearicelight": "c8edf9", "clearicedeep": "58a3cc"})

SNOW = ("snowtop", "snowmid")
NEEDLES = ("needlelight", "needle", "needledark")
ROCK = ("frostrocklight", "frostrock", "frostrockdark")


def snowy(rnd, part, names, level=0.62):
    """Snow on what lies level, and the colours of `names` from light to dark on the rest."""
    part.data.materials.clear()
    for name in (*SNOW, *names):
        part.data.materials.append(mat(name))
    bpy.context.view_layer.update()
    turned = part.matrix_world.to_3x3()
    for face in part.data.polygons:
        up = (turned @ face.normal).normalized().z + rnd.uniform(-0.12, 0.12)
        if up > level:
            face.material_index = 0 if rnd.random() < 0.7 else 1
        else:
            face.material_index = 2 + max(0, min(len(names) - 1, int((0.5 - up * 0.5 + rnd.uniform(-0.2, 0.2)) * len(names))))


def block(rnd, loc, size, turn=0.0, lean=(0.0, 0.0), cap=True):
    """A block of ice as it broke off: straight faces, split across so that each has a few facets, and a slab of snow on top."""
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.object
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.bevel(offset=0.07, segments=1, affect="EDGES")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.object.mode_set(mode="OBJECT")
    for v in o.data.vertices:
        slim = 1.0 - 0.14 * (v.co.z + 0.5)
        v.co = ((v.co.x * slim + rnd.uniform(-0.035, 0.035)) * size[0], (v.co.y * slim + rnd.uniform(-0.035, 0.035)) * size[1], (v.co.z + 0.5 + rnd.uniform(-0.03, 0.03)) * size[2])
    o.location = loc
    o.rotation_euler = (lean[0], lean[1], turn)
    shade(("blockpale", "blockface", "blockdeep", "blockdark"), rnd)
    if cap:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1)
        top = bpy.context.object
        for v in top.data.vertices:
            k = rnd.uniform(0.9, 1.1)
            v.co = (max(-0.84, min(0.84, v.co.x * 1.2)) * size[0] * 0.63 * k, max(-0.84, min(0.84, v.co.y * 1.2)) * size[1] * 0.63 * k, max(-0.35, v.co.z) * 0.32)
        bpy.context.view_layer.update()
        turned = o.matrix_world.copy()
        top.location = turned @ Vector((0, 0, size[2] * 0.985))
        top.rotation_euler = (lean[0] * 0.5, lean[1] * 0.5, turn)
        shade(SNOW, rnd)


# --- The fill: what stands in the drifts -------------------------------------------------------------------------------

@model(None)
def frost_block_tall():
    rnd = random.Random(2)
    block(rnd, (0, 0, 0), (1.35, 1.15, 2.5), 0.1, (0.07, -0.05))
    block(rnd, (0.85, -0.45, 0), (0.85, 0.8, 1.35), 0.6, (-0.1, 0.14))


@model(None)
def frost_block_wide():
    rnd = random.Random(5)
    block(rnd, (-0.45, 0, 0), (1.3, 1.25, 1.95), -0.1, (-0.05, -0.09))
    block(rnd, (0.72, 0.1, 0), (1.05, 1.1, 1.5), 0.25, (0.1, 0.1))
    block(rnd, (0.2, -0.8, 0), (0.7, 0.6, 0.8), 0.7, (0.2, 0.0))


@model(None)
def frost_block_slab():
    """A slab that was pushed up on end."""
    rnd = random.Random(8)
    block(rnd, (0, 0, -0.1), (1.9, 0.7, 2.15), 0.0, (0.28, 0.06))
    block(rnd, (-0.35, -0.75, 0), (1.0, 0.75, 1.1), -0.35, (0.1, -0.1))


@model(None)
def frost_block_low():
    rnd = random.Random(11)
    block(rnd, (0, 0, 0), (1.25, 1.1, 1.35), 0.2, (0.05, 0.08))
    block(rnd, (-0.85, -0.3, 0), (0.7, 0.75, 0.85), -0.3, (0.0, -0.16))


def snowy_fir(seed, h, width, tiers):
    """Dark needles that show under each load of snow."""
    rnd = random.Random(seed)
    limb("barkcold", (0, 0, 0), (0, 0, h * 0.4), 0.05 * h, 0.03 * h, n=6)
    for i in range(tiers):
        t = i / tiers
        r = width * (1 - t) ** 0.85 + 0.22
        tall = h * 0.33 * (1 - t * 0.25)
        z = h * (0.24 + t * 0.7)
        skirt(rnd, z, r, tall, 0.12 if i < tiers - 1 else 0.0, NEEDLES)
        skirt(rnd, z + tall * 0.2, r * 0.8, tall * 0.84, 0.1 if i < tiers - 1 else 0.0, ("snowtop", "snowtop", "snowmid"), n=7)
    # It stands in the snow that it kept off the ground round it.
    skirt(rnd, 0.16, width * 0.95, 0.4, 0.3, ("snowtop", "snowmid"), n=9)


@model(None)
def frost_pine():
    snowy_fir(3, 5.6, 1.5, 5)


@model(None)
def frost_pine_slim():
    snowy_fir(8, 6.3, 1.25, 6)


@model(None)
def frost_pine_small():
    snowy_fir(13, 3.4, 1.0, 4)


# --- The Ice Deposit ------------------------------------------------------------------------------------------------------

@model(None)
def frost_ice():
    """Clear, pointed and pale blue, on a foot of dark rock that the snow has blown off. On 1.3 m, as every Deposit."""
    rnd = random.Random(31)
    cone("frostrock", (0, 0, 0.07), 0.64, 0.5, 0.15, n=9)
    shade(ROCK, rnd)
    for i, (x, y, r, h, lean) in enumerate((
        (0.0, 0.05, 0.2, 1.2, 0.05), (-0.26, 0.0, 0.16, 0.9, 0.22), (0.27, -0.03, 0.16, 0.8, 0.28), (0.05, -0.3, 0.15, 0.62, 0.34),
        (-0.12, 0.32, 0.13, 0.66, 0.34), (0.36, 0.28, 0.1, 0.45, 0.45), (-0.38, -0.28, 0.11, 0.46, 0.45),
    )):
        out = Vector((x, y, 0)).normalized()
        bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=r, radius2=r * 0.8, depth=h * 0.72)
        o = bpy.context.object
        o.data.transform(Matrix.Translation((0, 0, h * 0.36)))
        top = max(v.co.z for v in o.data.vertices)
        for v in o.data.vertices:  # Cut off at a slant, as ice breaks.
            if v.co.z > top - 1e-4:
                v.co.z += v.co.x * 1.3 + h * 0.12
        o.location = (x, y, 0.08)
        o.rotation_euler = (-out.y * lean, out.x * lean, i * 1.3)
        shade(("clearicelight", "clearice", "clearicedeep"), rnd)


@model(None)
def frost_stone():
    """The slabs of every Stone Deposit in warm brown, as the usual pale ones are lost in snow."""
    rnd = random.Random(51)
    names = ("brownstonelight", "brownstone", "brownstonedark")
    slab(rnd, (0.1, 0.12, 0), (0.92, 0.8, 0.5), (0.03, -0.05), names, n=7)
    slab(rnd, (0.14, 0.17, 0.46), (0.66, 0.56, 0.26), (0.03, -0.05), names)
    slab(rnd, (-0.36, -0.18, 0), (0.54, 0.56, 0.36), (0.0, 0.07), names)
    slab(rnd, (0.28, -0.4, 0), (0.5, 0.4, 0.24), (0.04, 0.0), names, n=5)


# --- Rocks that block: Obstacles -------------------------------------------------------------------------------------------

def rock(rnd, spot, size, lean=(0.0, 0.0)):
    crag(rnd, (*spot, 0), size, lean=lean)
    snowy(rnd, bpy.context.object, ROCK, 0.72)


def row(rnd, along):
    for a, b, width, length, height in (
        (-2.15, 0.1, 2.7, 2.6, 2.1), (0.35, -0.05, 2.9, 3.4, 3.0), (2.35, 0.05, 2.7, 2.2, 1.8),
        (-0.95, -0.95, 1.0, 1.1, 1.0), (1.5, 0.95, 1.0, 1.2, 1.1), (3.0, -0.95, 0.9, 0.9, 0.6), (-3.0, 0.95, 0.9, 0.9, 0.7),
    ):
        rock(rnd, *(((b, a), (width, length, height)) if along == "y" else ((a, b), (length, width, height))))


@model(None)
def frost_rocks_low():
    rnd = random.Random(3)
    rock(rnd, (-0.2, 0.2), (2.5, 2.5, 2.0), lean=(0.08, 0.0))
    rock(rnd, (0.8, -0.75), (1.35, 1.4, 1.2))
    rock(rnd, (-0.95, -0.95), (1.0, 1.0, 0.7))
    rock(rnd, (1.05, 0.95), (0.8, 0.9, 0.6))


@model(None)
def frost_rocks_deep():
    row(random.Random(5), "y")


@model(None)
def frost_rocks_wide():
    row(random.Random(11), "x")


# --- What decorates the land -----------------------------------------------------------------------------------------------

@model(None)
def frost_stones():
    rnd = random.Random(4)
    for x, y, r in ((0, 0, 0.3), (0.28, 0.16, 0.2), (-0.22, 0.24, 0.16), (0.08, -0.3, 0.13)):
        boulder(rnd, (x, y, 0), (r * 1.3, r * 1.1, r * 0.9), ROCK)


@model(None)
def frost_ripple():
    """A low tongue of snow that the wind left: knee-high at most."""
    rnd = random.Random(6)
    for x, y, a, b, h in ((0, 0, 1.2, 0.3, 0.1), (0.7, 0.34, 0.8, 0.2, 0.07), (-0.65, -0.36, 0.75, 0.18, 0.06)):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
        o = bpy.context.object
        for v in o.data.vertices:
            k = rnd.uniform(0.9, 1.1)
            v.co = (v.co.x * a * k, v.co.y * b * k + 0.1 * v.co.z, max(-0.05, v.co.z) * h * k)
        o.location = (x, y, 0)
        shade(("ripplelight", "ripple"), rnd)


@model(None)
def frost_chips():
    """Splinters of ice, flat on the ground."""
    rnd = random.Random(9)
    for i in range(6):
        a, r = i * 2.4, 0.09 + 0.07 * i
        box("blockpale", (C(a) * r, SN(a) * r, 0.05), (rnd.uniform(0.14, 0.28), rnd.uniform(0.08, 0.16), 0.1), rot=(rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), a), top=0.7)
        shade(("blockpale", "blockface"), rnd)


@model(None)
def frost_reeds():
    rnd = random.Random(12)
    for i in range(4):
        a, r = i * 2.4, 0.11 * i
        blades(rnd, (C(a) * r, SN(a) * r), 5, 0.42, ("reedcoldlight", "reedcold"), spread=0.35)


@model(None)
def frost_floe():
    """Broken plates at the shore of the frozen sea, no higher than a knee."""
    rnd = random.Random(15)
    for x, y, a, b, t, tip in ((0, 0, 0.9, 0.7, 0.2, 0.16), (0.75, 0.35, 0.6, 0.55, 0.9, -0.2), (-0.65, 0.4, 0.6, 0.5, -0.5, 0.22), (0.1, -0.65, 0.55, 0.45, 0.5, -0.14)):
        cone("blockpale", (x, y, 0.08), a * 0.6, a * 0.54, 0.16, rot=(tip, tip * 0.6, t), n=6)
        shade(("snowtop", "blockpale", "blockface"), rnd)


@model(None)
def frost_hummock():
    """Ice that the sea pushed up far out, beyond the Map."""
    rnd = random.Random(17)
    for x, y, s, h, t in ((0, 0, 1.6, 2.0, 0.2), (1.3, 0.5, 1.2, 1.3, 0.8), (-1.2, 0.3, 1.3, 1.5, -0.5), (0.4, -1.0, 1.0, 0.9, 0.5)):
        block(rnd, (x, y, -0.1), (s, s * 0.6, h), t, (0.3, 0.12), cap=False)


@model(None)
def frost_hole():
    """A hole that fishers keep open."""
    rnd = random.Random(19)
    for i in range(9):
        a = i * 2 * math.pi / 9
        boulder(rnd, (C(a) * 0.62, SN(a) * 0.62, 0), (0.42, 0.34, 0.24), SNOW, a)
    cone("needledark", (0, 0, 0.03), 0.56, 0.56, 0.04, n=10)


# --- From the picture of the world: its Hearth, a hut and its animal ------------------------------------------------------------

WORLD = load("environments")
for other in [name for name in MODELS if not name.startswith("frost_")]:  # The single props of that page.
    del MODELS[other]


@model(None)
def frost_woolback():
    with at(s=0.8):
        picture(WORLD["woolback"])


@model(None)
def frost_hut():
    with at(s=0.95):
        picture(lambda: WORLD["hut"](2.5, 2.1, 1.25, wall="wood", roof="bark", rh=1.15, snow=True, stone="stonedark", banner=True))


@model(None)
def frost_hearth():
    cone("frostrock", (0, 0, 0.2), 1.45, 1.25, 0.4, n=8)
    cone("frostrockdark", (0, 0, 1.1), 1.05, 0.78, 1.5, n=8)
    for a in range(4):
        t = a * math.pi / 2 + math.pi / 4
        box("lamp", (C(t) * 0.9, SN(t) * 0.9, 0.95), (0.5, 0.5, 0.62), rot=(0, 0, t))
        box("dark", (C(t) * 0.97, SN(t) * 0.97, 1.33), (0.6, 0.6, 0.1), rot=(0, 0, t))
        for q in (-0.14, 0.14):
            box("dark", (C(t) * 1.17 - SN(t) * q, SN(t) * 1.17 + C(t) * q, 0.95), (0.06, 0.06, 0.62), rot=(0, 0, t))
    cone("dark", (0, 0, 1.95), 0.9, 0.55, 0.3, n=8)
    cone("frostrock", (0, 0, 2.9), 0.4, 0.33, 1.8, n=8)
    cone("side_color", (0, 0, 2.95), 0.47, 0.47, 0.18, n=8)
    cone("lamp", (0, 0, 3.8), 0.24, 0.24, 0.08, n=8)


import frost_places  # noqa: E402, F401  It builds with the parts above.
