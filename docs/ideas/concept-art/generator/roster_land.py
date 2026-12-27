"""What the land of the two worlds is made of: Wood, Ore and Crystal Deposits, rocks, plants and stones. See rosters.py.

They belong to no Faction. The shapes and colours are those of the dioramas docs/ideas/modes/art/environments/
forest_world.webp and mineral_planet.webp, a little lighter, as the game has to stay readable. The Deposits are modelled
on 1.3 m, which their scene scales to its footprint, and the crowns of trees reach over it. Everything else is as large
as in the game. What only decorates the Map stays under half a metre, so that nobody takes it for something that blocks.
"""

import random

import bmesh
import bpy
from build_models import C, COLORS, GLOW, MODELS, PI, SN, ball, cone, limb, mat, model, path, shard
from mathutils import Vector
from roster_mineral import crag

MODELS.clear()  # Those of roster_mineral.py have a file of their own.

COLORS.update({
    "fir": "2f5240", "firlight": "3d664b", "firdark": "24402f",
    "oak": "315a37", "oaklight": "416d41", "oakdark": "26472f", "oaklime": "76963a", "oakdeep": "3f4d28",
    "amber": "b9772c", "amberlight": "cf9138", "amberdark": "8a5526",
    "trunk": "4f3a2a", "trunklight": "664b35", "cut": "c49a66",
    "blade": "6d8a3e", "bladelight": "8fa84c", "bladedark": "4d6b35",
    "shrub": "3a6438", "shrublight": "4d783d", "shrubdark": "2d4e2d",
    "petalwhite": "efe9d6", "petalyellow": "e6c04a", "petalblue": "8f9bd8", "capred": "b5503f",
    "granite": "7b8285", "granitelight": "979d9c", "granitedark": "565d64", "lichen": "56683c", "lichenlight": "697a43",
    "orerock": "59616c", "orerocklight": "747d87", "orerockdark": "404852", "oregold": "d9923a", "oregoldlight": "f0b95c",
    "geode": "3a3446", "geodelight": "524a62",
    "petrified": "94685a", "petrifiedlight": "aa7d6b", "petrifieddark": "6f4b42", "petricut": "cdb092", "petriheart": "b5563f",
    "scree": "6c6577", "screelight": "857e90", "screedark": "474150",
    "deadwood": "5f4d4c", "deadwoodlight": "75615d",
})
GLOW.update({"spire": "8a55f0", "spirelight": "b592ff", "spiredark": "6236c4", "splinterviolet": "a274ff", "splintercyan": "62e0f2"})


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


FIR = ("firlight", "fir", "firdark")
OAK = ("oaklight", "oak", "oakdark")
LIME = ("oaklime", "oaklight", "oak")
DEEP = ("oak", "oakdeep", "oakdark")
AMBER = ("amberlight", "amber", "amberdark")
GRANITE = ("granitelight", "granite", "granitedark")
SCREE = ("screelight", "scree", "screedark")


def skirt(rnd, z, r, h, top, names, n=8):
    """One tier of a fir: a cone whose hem hangs unevenly."""
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=r * top, depth=h, end_fill_type="TRIFAN")
    o = bpy.context.object
    for v in o.data.vertices:
        if v.co.z < 0 and v.co.xy.length > r * 0.5:
            k = rnd.uniform(0.9, 1.08)
            v.co = (v.co.x * k, v.co.y * k, v.co.z + rnd.uniform(-0.1, 0.1) * h)
    o.location = (rnd.uniform(-0.02, 0.02), rnd.uniform(-0.02, 0.02), z)
    o.rotation_euler = (rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05), rnd.uniform(0, 3))
    shade(names, rnd)


def fir(seed, h=2.7, width=0.74, tiers=5):
    rnd = random.Random(seed)
    limb("trunk", (0, 0, 0), (0, 0, h * 0.4), 0.11, 0.07, n=6)
    for i in range(tiers):
        t = i / tiers
        tall = h * 0.33 * (1 - t * 0.25)
        skirt(rnd, h * (0.24 + t * 0.7), width * (1 - t) ** 0.85 + 0.09, tall, 0.12 if i < tiers - 1 else 0.0, FIR)


def oak(seed, crowns, h=2.3, width=0.8):
    """A broad tree: a crown of clumps, each in the colours of one of `crowns`."""
    rnd = random.Random(seed)
    path("trunk", [(0, 0, 0), (0.05, 0, h * 0.25), (-0.02, 0.03, h * 0.5)], 0.12, 0.08, n=6)
    spots = [(0.0, 0.0, 0.84, 0.36), (0.1, -0.12, 0.66, 0.38)]
    spots += [(C(a * 1.257 + 0.3) * 0.44, SN(a * 1.257 + 0.3) * 0.44, 0.6 + 0.08 * (a % 2), 0.31 + 0.03 * (a % 3)) for a in range(5)]
    for i, (x, y, z, r) in enumerate(spots):
        if i > 1:
            limb("trunk", (0, 0, h * 0.36), (x * width, y * width, h * z), 0.045, 0.025, n=4)
        r *= width * rnd.uniform(0.95, 1.12)
        ball("oak", (x * width, y * width, h * z), (r * 1.15, r * 1.15, r * 0.95), rot=(rnd.uniform(0, 1), rnd.uniform(0, 1), rnd.uniform(0, 6)), sub=1)
        shade(crowns[i % len(crowns)], rnd)


# --- Deposits -----------------------------------------------------------------------------------------------------------

@model(None)
def land_wood_fir():
    fir(3)


@model(None)
def land_wood_fir_slim():
    fir(8, h=3.0, width=0.62, tiers=6)


@model(None)
def land_wood_oak():
    oak(4, (OAK, OAK, DEEP, OAK, LIME))


@model(None)
def land_wood_oak_low():
    oak(9, (OAK, LIME, OAK, DEEP, OAK), h=2.05, width=0.86)


@model(None)
def land_wood_oak_amber():
    oak(12, (DEEP, AMBER, OAK, AMBER, DEEP), h=2.15, width=0.82)


def nugget(rnd, at, r):
    ball("oregold", at, (r * 1.2, r, r * 0.9), rot=(rnd.uniform(0, 3), rnd.uniform(0, 3), rnd.uniform(0, 3)), sub=1)
    shade(("oregoldlight", "oregold"), rnd)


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


@model(None)
def land_ore():
    """Dark rock split open, with gold-brown ore standing out of it in lumps: nothing else on a Map has that colour."""
    rnd = random.Random(21)
    names = ("orerocklight", "orerock", "orerockdark")
    boulder(rnd, (0.1, 0.12, 0), (0.86, 0.8, 0.86), names)
    boulder(rnd, (-0.34, -0.2, 0), (0.56, 0.52, 0.5), names)
    boulder(rnd, (0.34, -0.36, 0), (0.44, 0.4, 0.34), names)
    for at, r in (((0.02, 0.0, 0.8), 0.17), ((0.3, 0.1, 0.66), 0.15), ((0.12, -0.27, 0.52), 0.15), ((-0.16, 0.24, 0.66), 0.13),
                  ((-0.36, -0.26, 0.46), 0.13), ((-0.5, -0.05, 0.3), 0.1), ((0.38, -0.42, 0.33), 0.11), ((-0.02, -0.5, 0.08), 0.09)):
        nugget(rnd, at, r)


@model(None)
def land_crystal():
    """Tall spires on a broken geode, as in the diorama, and as tall as a small tree."""
    rnd = random.Random(31)
    cone("geode", (0, 0, 0.09), 0.62, 0.44, 0.2, n=8)
    shade(("geodelight", "geode"), rnd)
    for i, (x, y, r, h, lean) in enumerate((
        (0.02, 0.04, 0.17, 1.75, 0.03), (-0.17, 0.0, 0.14, 1.3, 0.12), (0.2, -0.04, 0.13, 1.1, 0.2), (0.04, -0.24, 0.12, 0.85, 0.3),
        (-0.1, 0.26, 0.12, 0.95, 0.28), (-0.38, -0.16, 0.1, 0.62, 0.45), (0.4, 0.18, 0.1, 0.6, 0.45), (0.3, -0.34, 0.08, 0.42, 0.5),
    )):
        out = Vector((x, y, 0)).normalized()
        shard("spire", (x, y, 0.1), r, h * 1.15, rot=(-out.y * lean, out.x * lean, i), n=5)
        for part in [o for o in bpy.context.scene.objects if o.type == "MESH" and o.data.materials and o.data.materials[0].name == "spire" and len(o.data.materials) == 1]:
            shade(("spirelight", "spire", "spiredark"), rnd, part, by_height=False)


def ringed(at, along, r):
    """The broken end of a stone trunk."""
    a, d = Vector(at), Vector(along).normalized()
    limb("petricut", a, a + d * 0.015, r * 0.84, n=8)
    limb("petriheart", a + d * 0.015, a + d * 0.03, r * 0.42, n=7)


def stone_trunk(rnd, a, b, r1, r2, names=("petrifiedlight", "petrified", "petrifieddark"), cut=True):
    limb("petrified", a, b, r1, r2, n=8)
    shade(names, rnd)
    if cut:
        ringed(b, Vector(b) - Vector(a), r2)


@model(None)
def land_petrified_wood():
    """Two trunks of a stone wood still standing and one that fell."""
    rnd = random.Random(41)
    stone_trunk(rnd, (0.18, 0.24, 0), (0.24, 0.26, 1.75), 0.26, 0.19)
    stone_trunk(rnd, (0.24, 0.2, 0.95), (0.56, 0.02, 1.4), 0.09, 0.06)
    stone_trunk(rnd, (-0.32, 0.26, 0), (-0.36, 0.3, 1.0), 0.2, 0.16)
    stone_trunk(rnd, (-0.52, -0.2, 0.17), (0.42, -0.4, 0.17), 0.18, 0.16)
    ringed((-0.52, -0.2, 0.17), (-1, 0.2, 0), 0.18)


# --- Rocks that block: Obstacles of the Forest World ---------------------------------------------------------------------

def mossy(rnd, part):
    """Moss on what lies level, bare stone below."""
    names = ("lichenlight", "lichen", "granitelight", "granite", "granitedark")
    part.data.materials.clear()
    for name in names:
        part.data.materials.append(mat(name))
    for face in part.data.polygons:
        up = face.normal.z + rnd.uniform(-0.14, 0.14)
        face.material_index = (0 if rnd.random() < 0.4 else 1) if up > 0.8 else 2 if up > 0.5 else 3 if up > 0.05 else 4


def rock(rnd, at, size, lean=(0.0, 0.0)):
    crag(rnd, (*at, 0), size, lean=lean)
    mossy(rnd, bpy.context.object)


def row(rnd, along):
    for a, b, width, length, height in (
        (-2.15, 0.1, 2.7, 2.6, 2.1), (0.35, -0.05, 2.9, 3.4, 3.0), (2.35, 0.05, 2.7, 2.2, 1.8),
        (-0.95, -0.95, 1.0, 1.1, 1.0), (1.5, 0.95, 1.0, 1.2, 1.1), (3.0, -0.95, 0.9, 0.9, 0.6), (-3.0, 0.95, 0.9, 0.9, 0.7),
    ):
        rock(rnd, *(((b, a), (width, length, height)) if along == "y" else ((a, b), (length, width, height))))


@model(None)
def land_forest_rocks_low():
    rnd = random.Random(3)
    rock(rnd, (-0.2, 0.2), (2.5, 2.5, 2.0), lean=(0.08, 0.0))
    rock(rnd, (0.8, -0.75), (1.35, 1.4, 1.2))
    rock(rnd, (-0.95, -0.95), (1.0, 1.0, 0.7))
    rock(rnd, (1.05, 0.95), (0.8, 0.9, 0.6))


@model(None)
def land_forest_rocks_deep():
    row(random.Random(5), "y")


@model(None)
def land_forest_rocks_wide():
    row(random.Random(11), "x")


# --- Decoration of the Forest World ----------------------------------------------------------------------------------------

def blades(rnd, at, n, h, names=("bladelight", "blade", "bladedark"), spread=0.45, thick=0.034):
    """A tuft: thin three-sided spikes without a base."""
    mesh = bmesh.new()
    for _ in range(n):
        a, tall = rnd.uniform(0, 2 * PI), h * rnd.uniform(0.65, 1.1)
        root = Vector((at[0] + C(a) * 0.05, at[1] + SN(a) * 0.05, 0))
        tip = mesh.verts.new(root + Vector((C(a) * tall * spread, SN(a) * tall * spread, tall)))
        foot = [mesh.verts.new(root + Vector((C(a + t) * thick, SN(a + t) * thick, 0))) for t in (0, 2.1, 4.2)]
        for i in range(3):
            mesh.faces.new((foot[i], foot[(i + 1) % 3], tip))
    data = bpy.data.meshes.new("tuft")
    mesh.to_mesh(data)
    mesh.free()
    o = bpy.data.objects.new("tuft", data)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    return shade(names, rnd, o, by_height=False)


def patch(seed, tufts, h, reach=0.5):
    rnd = random.Random(seed)
    for i in range(tufts):
        a, r = i * 2.4, reach * ((i + 0.3) / tufts) ** 0.5
        blades(rnd, (C(a) * r, SN(a) * r), rnd.randint(4, 6), h * rnd.uniform(0.7, 1.15))


@model(None)
def land_grass_patch():
    patch(1, 6, 0.3)


@model(None)
def land_grass_tall():
    patch(2, 4, 0.42, 0.28)


@model(None)
def land_grass_short():
    patch(5, 7, 0.19, 0.55)


def blooms(seed, names, n=6):
    rnd = random.Random(seed)
    blades(rnd, (0, 0), 6, 0.2)
    for i in range(n):
        a, r, h = i * 2.4, 0.1 + 0.05 * i, rnd.uniform(0.2, 0.32)
        x, y = C(a) * r, SN(a) * r
        blades(rnd, (x, y), 2, h * 0.8, spread=0.3)
        ball(names[i % len(names)], (x, y, h), (0.055, 0.055, 0.035), sub=1)


@model(None)
def land_flowers_pale():
    blooms(3, ("petalwhite", "petalyellow"))


@model(None)
def land_flowers_blue():
    blooms(4, ("petalblue", "petalwhite", "petalblue"))


def shrub(seed, parts, names=("shrublight", "shrub", "shrubdark")):
    rnd = random.Random(seed)
    for x, y, r in parts:
        ball("shrub", (x, y, r * 0.55), (r * 1.1, r, r * 0.85), rot=(0, 0, rnd.uniform(0, 6)), sub=1)
        shade(names, rnd)


@model(None)
def land_bush():
    shrub(6, ((0, 0, 0.32), (0.3, 0.1, 0.23), (-0.22, -0.2, 0.21)))


@model(None)
def land_bush_low():
    shrub(7, ((0, 0, 0.22), (0.26, -0.12, 0.17)), ("bladelight", "shrublight", "shrub"))


@model(None)
def land_stump():
    """An old stump, low and overgrown: no tree to fell."""
    rnd = random.Random(8)
    cone("trunklight", (0, 0, 0.09), 0.24, 0.18, 0.18, n=7)
    cone("cut", (0, 0, 0.185), 0.155, 0.15, 0.015, n=7)
    for a in range(4):
        limb("trunk", (C(a * 1.6) * 0.12, SN(a * 1.6) * 0.12, 0.07), (C(a * 1.6) * 0.36, SN(a * 1.6) * 0.36, 0.0), 0.05, 0.02, n=4)
    blades(rnd, (0.26, 0.14), 5, 0.22)


@model(None)
def land_branch():
    """A dead branch in the grass."""
    path("trunklight", [(-0.5, 0, 0.05), (0, 0.06, 0.06), (0.5, -0.03, 0.04)], 0.055, 0.03, n=5)
    limb("trunk", (0.05, 0.05, 0.06), (0.3, 0.3, 0.1), 0.03, 0.012, n=4)
    limb("trunk", (-0.15, 0.03, 0.06), (-0.3, -0.24, 0.12), 0.026, 0.01, n=4)


@model(None)
def land_stones():
    rnd = random.Random(9)
    for x, y, r in ((0, 0, 0.34), (0.26, 0.12, 0.2), (-0.12, 0.26, 0.15), (0.16, -0.2, 0.12)):
        boulder(rnd, (x, y, 0), (r, r * 0.9, r * 0.62), GRANITE)


@model(None)
def land_mushrooms():
    for x, y, k in ((0, 0, 1.0), (0.12, 0.07, 0.7), (-0.07, 0.12, 0.6)):
        limb("petalwhite", (x, y, 0), (x, y, 0.11 * k), 0.025 * k, 0.02 * k, n=5)
        cone("capred", (x, y, 0.13 * k), 0.08 * k, 0.015, 0.07 * k, n=6)


# --- Decoration of the Mineral Planet --------------------------------------------------------------------------------------

@model(None)
def land_scree():
    rnd = random.Random(13)
    for i in range(9):
        a, r, s = i * 2.4, 0.08 + 0.055 * i, rnd.uniform(0.1, 0.24)
        boulder(rnd, (C(a) * r, SN(a) * r, 0), (s, s * 0.9, s * 0.7), SCREE)


@model(None)
def land_scree_fine():
    rnd = random.Random(14)
    for i in range(8):
        a, r, s = i * 2.4 + 1, 0.05 + 0.07 * i, rnd.uniform(0.07, 0.13)
        boulder(rnd, (C(a) * r, SN(a) * r, 0), (s, s * 0.9, s * 0.7), SCREE)


@model(None)
def land_boulder():
    rnd = random.Random(15)
    boulder(rnd, (0, 0, 0), (0.62, 0.52, 0.4), SCREE)
    boulder(rnd, (0.34, 0.16, 0), (0.26, 0.24, 0.18), SCREE)
    boulder(rnd, (-0.2, -0.32, 0), (0.18, 0.16, 0.12), SCREE)


def splinters(seed, name):
    """Slivers no longer than a hand, lying about: Crystal stands as tall as a tree."""
    rnd = random.Random(seed)
    boulder(rnd, (0, 0, 0), (0.24, 0.2, 0.1), SCREE)
    for i in range(5):
        a = i * 1.3 + rnd.uniform(-0.3, 0.3)
        shard(name, (C(a) * 0.09, SN(a) * 0.09, 0.03), 0.028, rnd.uniform(0.18, 0.34), rot=(-SN(a) * 0.75, C(a) * 0.75, a), n=4)


@model(None)
def land_splinters_violet():
    splinters(16, "splinterviolet")


@model(None)
def land_splinters_cyan():
    splinters(17, "splintercyan")


DEAD = ("deadwoodlight", "deadwood", "petrifieddark")


@model(None)
def land_fallen_trunk():
    """A stone trunk half sunk in the dust, in pieces, with dull ends: nothing left to take."""
    rnd = random.Random(18)
    for x0, x1, dy in ((-0.95, -0.3, 0.0), (-0.24, 0.42, 0.05), (0.5, 0.95, -0.05)):
        limb("deadwood", (x0, dy, 0.05), (x1, dy + 0.03, 0.05), 0.15, 0.14, n=7)
        shade(DEAD, rnd)
    boulder(rnd, (0.2, 0.3, 0), (0.18, 0.15, 0.12), SCREE)


@model(None)
def land_dead_stub():
    rnd = random.Random(19)
    limb("deadwood", (0, 0, 0), (0.03, 0.02, 0.3), 0.17, 0.13, n=7)
    shade(DEAD, rnd)
    boulder(rnd, (0.26, 0.05, 0), (0.18, 0.15, 0.12), SCREE)
    boulder(rnd, (-0.18, 0.2, 0), (0.12, 0.1, 0.08), SCREE)
