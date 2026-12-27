"""What the land of the two worlds is made of: Wood, Ore and Crystal Deposits, rocks, plants and stones. See rosters.py.

They belong to no Faction. The shapes and colours are those of the dioramas docs/ideas/modes/art/environments/
forest_world.webp and mineral_planet.webp, a little lighter, as the game has to stay readable. The Deposits are modelled
on 1.3 m, which their scene scales to its footprint. Everything else is as large as in the game, and so are grown trees,
whose crowns reach over their Deposit. What only decorates the Map stays under half a metre, so that nobody takes it for something that blocks, and has no
berries, cut wood or ore on it, so that nobody sends a Worker there.
"""

import random
from contextlib import contextmanager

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
             "ridgecrystal": "8646f2", "ridgecrystallight": "9f5fff", "ridgecrystaldark": "6a30d8"})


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

@contextmanager
def life_size(k):
    """Makes what is modelled inside it `k` times as large. Grown trees are drawn small and end up as large as they stand in the game."""
    before = set(bpy.data.objects)
    yield
    for o in set(bpy.data.objects) - before:
        o.location *= k
        o.scale *= k


@model(None)
def land_wood_fir():
    with life_size(2.4):
        fir(3)


@model(None)
def land_wood_fir_slim():
    with life_size(2.3):
        fir(8, h=3.0, width=0.62, tiers=6)


@model(None)
def land_wood_oak():
    with life_size(3.0):
        oak(4, (OAK, OAK, DEEP, OAK, LIME))


@model(None)
def land_wood_oak_low():
    with life_size(2.9):
        oak(9, (OAK, LIME, OAK, DEEP, OAK), h=2.05, width=0.86)


@model(None)
def land_wood_oak_amber():
    with life_size(2.8):
        oak(12, (DEEP, AMBER, OAK, AMBER, DEEP), h=2.15, width=0.82)


# --- Trees that are not grown yet --------------------------------------------------------------------------------------

# A sapling comes up to the knee, a young tree to the chest of people and a half-grown one to half of a grown tree. The younger, the lighter its green.

SHOOT = ("shootlight", "shoot")
YOUNG = ("shootlight", "shoot", "firlight")


@model(None)
def land_tree_stump():
    """Of a tree that comes back: a fresh cut, and a shoot beside it that says so."""
    rnd = random.Random(8)
    cone("trunk", (0, 0, 0.1), 0.22, 0.17, 0.2, n=8)
    shade(("trunklight", "trunk"), rnd)
    cone("cut", (0, 0, 0.206), 0.145, 0.14, 0.02, n=8)
    for a in range(4):
        limb("trunk", (C(a * 1.6) * 0.12, SN(a * 1.6) * 0.12, 0.07), (C(a * 1.6) * 0.36, SN(a * 1.6) * 0.36, 0.0), 0.055, 0.02, n=4)
    leafy(rnd, (0.24, -0.2), 0.3)


def leafy(rnd, at, h):
    """A shoot with a few leaves on it."""
    limb("shoot", (*at, 0), (*at, h * 0.8), 0.018, 0.012, n=4)
    foot = Vector((*at, 0))
    rows = []
    for i in range(6):
        a, z, long = i * 2.4, h * (0.45 + 0.1 * i), h * (0.42 - 0.03 * i)
        out = Vector((C(a), SN(a), 0))
        rows.append([(foot + out * (long * t) + Vector((0, 0, z + h * 0.16 * t)), h * 0.15 * w) for t, w in ((0.05, 0.2), (0.5, 1.0), (1.0, 0.0))])
    leaves(rows, SHOOT, rnd)


def dug():
    """What tells one that somebody planted: dug earth, two stakes and a band of cloth."""
    cone("earthbrown", (0, 0, 0.03), 0.44, 0.27, 0.07, n=9)
    shade(("earthlight", "earthbrown", "earthdark"), random.Random(5))
    for s in (-1, 1):
        limb("trunklight", (0.21 * s, 0, 0), (0.21 * s, 0, 0.6), 0.028, n=4)
        ball("petalwhite", (0.21 * s, 0, 0.6), (0.045, 0.045, 0.045), sub=1)
    limb("petalwhite", (-0.21, 0, 0.4), (0.21, 0, 0.4), 0.024, n=4)


def small_fir(seed, h, width, tiers, names):
    rnd = random.Random(seed)
    limb("trunk", (0, 0, 0), (0, 0, h * 0.4), 0.05 * h, 0.03 * h, n=5)
    for i in range(tiers):
        t = i / tiers
        skirt(rnd, h * (0.26 + t * 0.7), width * (1 - t) ** 0.85 + 0.04, h * 0.36 * (1 - t * 0.2), 0.12 if i < tiers - 1 else 0.0, names, n=7)


def small_oak(seed, h, spots, crowns):
    rnd = random.Random(seed)
    path("trunk", [(0, 0, 0), (0.02, 0, h * 0.3), (0, 0.01, h * 0.6)], 0.05 * h, 0.03 * h, n=5)
    for i, (x, y, z, r) in enumerate(spots):
        ball("oak", (x, y, z), (r * 1.1, r * 1.1, r * 0.95), rot=(rnd.uniform(0, 1), rnd.uniform(0, 1), rnd.uniform(0, 6)), sub=1)
        shade(crowns[i % len(crowns)], rnd)


@model(None)
def land_tree_sapling():
    leafy(random.Random(1), (0, 0), 0.52)


@model(None)
def land_tree_sapling_planted():
    dug()
    leafy(random.Random(1), (0, 0), 0.52)


@model(None)
def land_tree_young():
    small_oak(2, 1.0, ((0, 0, 0.72, 0.24), (0.15, 0.08, 0.58, 0.17), (-0.12, -0.1, 0.56, 0.16)), (YOUNG, SHOOT, YOUNG))


@model(None)
def land_tree_half_grown():
    small_oak(3, 1.96, ((0, 0, 1.49, 0.38), (0.33, 0.15, 1.2, 0.31), (-0.28, 0.22, 1.16, 0.29), (-0.1, -0.34, 1.2, 0.29)), (OAK, LIME, OAK, OAK))


@model(None)
def land_fir_sapling():
    small_fir(4, 0.62, 0.14, 3, SHOOT)


@model(None)
def land_fir_sapling_planted():
    dug()
    small_fir(4, 0.62, 0.14, 3, SHOOT)


@model(None)
def land_fir_young():
    small_fir(5, 1.0, 0.29, 3, YOUNG)


@model(None)
def land_fir_half_grown():
    small_fir(6, 2.1, 0.52, 4, FIR)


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


def ferns(seed, plants):
    """Ferns: fronds that rise from one spot and hang over, broadest near the foot."""
    rnd = random.Random(seed)
    rows = []
    for x, y, k in plants:
        turn = rnd.uniform(0, 6)
        for i in range(7):
            a, long, tall = turn + i * 2 * PI / 7 + rnd.uniform(-0.2, 0.2), 0.52 * k * rnd.uniform(0.8, 1.1), 0.34 * k * rnd.uniform(0.85, 1.15)
            rows.append([(Vector((x + C(a) * long * t, y + SN(a) * long * t, max(0.02, tall * z))), 0.1 * k * w)
                         for t, z, w in ((0.06, 0.1, 0.25), (0.35, 0.85, 1.0), (0.68, 0.95, 0.72), (1.0, 0.55, 0.0))])
    leaves(rows, ("frondlight", "frond", "fronddark"), rnd)


@model(None)
def land_fern():
    ferns(21, ((0, 0, 1.0), (0.42, 0.2, 0.7)))


@model(None)
def land_fern_low():
    ferns(22, ((0, 0, 0.72),))


@model(None)
def land_broad_leaves():
    """Butterbur: large round leaves close over the ground, as grow where it is damp."""
    rnd = random.Random(23)
    rows = []
    for i in range(9):
        a, r, k = i * 2.4, 0.09 + 0.045 * i, rnd.uniform(0.75, 1.1)
        out = Vector((C(a), SN(a), 0))
        at, high = out * r, 0.2 - 0.013 * i + rnd.uniform(-0.03, 0.03)
        rows.append([(at + out * (0.17 * k * t) + Vector((0, 0, high - 0.06 * t * t)), 0.15 * k * w) for t, w in ((-0.9, 0.3), (-0.3, 0.95), (0.45, 0.85), (1.0, 0.25))])
    leaves(rows, ("broadleaflight", "broadleaf", "broadleafdark"), rnd)


@model(None)
def land_bush_wide():
    """A low, sprawling bush of many small clumps: something to wade through."""
    rnd = random.Random(24)
    parts = [(0, 0, 0.27)] + [(C(a * 1.05) * 0.44 * k, SN(a * 1.05) * 0.4 * k, 0.2 * k) for a, k in enumerate((1.0, 1.15, 0.9, 1.1, 0.95, 1.05))]
    for x, y, r in parts:
        ball("shrub", (x, y, r * 0.5), (r * 1.15, r * 1.05, r * 0.85), rot=(0, 0, rnd.uniform(0, 6)), sub=1)
        shade(("shrublight", "shrub", "shrubdark"), rnd)
    blades(rnd, (0.5, 0.3), 5, 0.3)
    blades(rnd, (-0.45, -0.35), 5, 0.3)


@model(None)
def land_branch():
    """A dead branch in the grass, grey and thin: no log to carry off."""
    path("fallen", [(-0.62, 0.02, 0.05), (-0.1, 0.08, 0.07), (0.35, 0.0, 0.05), (0.75, 0.1, 0.03)], 0.05, 0.018, n=5)
    limb("fallendark", (-0.1, 0.07, 0.07), (0.2, 0.4, 0.13), 0.028, 0.01, n=4)
    limb("fallendark", (0.2, 0.4, 0.13), (0.42, 0.5, 0.1), 0.012, 0.006, n=3)
    limb("fallendark", (-0.32, 0.05, 0.06), (-0.5, -0.32, 0.14), 0.026, 0.008, n=4)
    limb("fallen", (0.3, 0.0, 0.05), (0.55, -0.26, 0.1), 0.02, 0.006, n=4)


@model(None)
def land_twigs():
    """What the wind took off the trees."""
    rnd = random.Random(25)
    for i in range(7):
        a, r, turn = i * 2.4, 0.12 + 0.06 * i, rnd.uniform(0, PI)
        x, y, long = C(a) * r, SN(a) * r, rnd.uniform(0.13, 0.26)
        limb("fallen" if i % 2 else "fallendark", (x - C(turn) * long, y - SN(turn) * long, 0.02), (x + C(turn) * long, y + SN(turn) * long, 0.03), 0.016, 0.008, n=3)


@model(None)
def land_stones():
    rnd = random.Random(9)
    for x, y, r in ((0, 0, 0.34), (0.26, 0.12, 0.2), (-0.12, 0.26, 0.15), (0.16, -0.2, 0.12)):
        boulder(rnd, (x, y, 0), (r, r * 0.9, r * 0.62), GRANITE)


@model(None)
def land_mushrooms():
    """Brown caps: red ones would be taken for berries."""
    rnd = random.Random(26)
    for i in range(7):
        a, r, k = i * 2.4, 0.07 + 0.045 * i, rnd.uniform(0.7, 1.35)
        x, y = C(a) * r, SN(a) * r
        limb("petalwhite", (x, y, 0), (x, y, 0.1 * k), 0.024 * k, 0.02 * k, n=3)
        cone("capbrownlight" if i % 3 == 0 else "capbrown", (x, y, 0.12 * k), 0.085 * k, 0.02, 0.07 * k, n=6)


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


@model(None)
def land_splinters():
    """Slivers no longer than a hand, lying about: Crystal stands as tall as a tree."""
    rnd = random.Random(16)
    boulder(rnd, (0, 0, 0), (0.24, 0.2, 0.1), SCREE)
    for i in range(5):
        a = i * 1.3 + rnd.uniform(-0.3, 0.3)
        shard("splinterviolet", (C(a) * 0.09, SN(a) * 0.09, 0.03), 0.028, rnd.uniform(0.18, 0.34), rot=(-SN(a) * 0.75, C(a) * 0.75, a), n=4)


DEAD = ("deadwoodlight", "deadwood", "petrifieddark")


@model(None)
def land_fallen_trunk():
    """A stone trunk half sunk in the dust, in pieces, with dull ends: nothing left to take."""
    rnd = random.Random(18)
    for x0, x1, dy in ((-0.95, -0.3, 0.0), (-0.24, 0.42, 0.05), (0.5, 0.95, -0.05)):
        limb("deadwood", (x0, dy, 0.05), (x1, dy + 0.03, 0.05), 0.15, 0.14, n=7)
        shade(DEAD, rnd)
    boulder(rnd, (0.2, 0.3, 0), (0.18, 0.15, 0.12), SCREE)


# --- Crystal on the ridges round the Mineral Planet ------------------------------------------------------------------------

def column(rnd, at, towards, lean, r, h):
    """A thick crystal with six sides and a blunt point, broken through the rock: nothing like the thin needles of a Crystal Deposit."""
    bm = bmesh.new()
    turn = rnd.uniform(0, 1)
    rings = []
    for z, wide in ((-0.3, 0.84), (h * 0.42, 1.0), (h * rnd.uniform(0.72, 0.8), 0.86)):
        rings.append([bm.verts.new((C(turn + i * PI / 3) * r * wide * (1.06 if i % 2 else 0.94), SN(turn + i * PI / 3) * r * wide * (1.06 if i % 2 else 0.94),
                                    z + (rnd.uniform(-0.03, 0.03) * h if z > h * 0.5 else 0))) for i in range(6)])
    tip = bm.verts.new((r * 0.2, r * 0.1, h))
    for i in range(6):
        j = (i + 1) % 6
        for low, high in zip(rings, rings[1:]):
            bm.faces.new((low[i], low[j], high[j], high[i])).material_index = i % 2 * 2
        bm.faces.new((rings[-1][i], rings[-1][j], tip)).material_index = i % 2
    mesh = bpy.data.meshes.new("column")
    bm.to_mesh(mesh)
    bm.free()
    for name in ("ridgecrystallight", "ridgecrystal", "ridgecrystaldark"):
        mesh.materials.append(mat(name))
    o = bpy.data.objects.new("column", mesh)
    bpy.context.collection.objects.link(o)
    o.location = at
    o.rotation_euler = (-SN(towards) * lean, C(towards) * lean, 0)
    return o


def ridge_crystal(seed, columns):
    """Columns out of one break in the rock, with the rock they pushed up round their feet."""
    rnd = random.Random(seed)
    for x, y, towards, lean, r, h in columns:
        column(rnd, (x, y, 0), towards, lean, r, h)
    for i in range(5):
        a, s = i * PI * 0.4 + rnd.uniform(-0.2, 0.2), rnd.uniform(1.0, 1.5)
        crag(rnd, (C(a) * 0.95, SN(a) * 0.95, -0.1), (s, s * 0.9, s * 0.8), turn=a)


@model(None)
def land_ridge_crystal_tall():
    ridge_crystal(51, ((0, 0, 0.6, 0.1, 0.68, 5.0), (0.62, 0.35, 0.5, 0.34, 0.46, 3.1), (-0.55, 0.35, 2.5, 0.38, 0.4, 2.5)))


@model(None)
def land_ridge_crystal_wide():
    ridge_crystal(52, ((0, 0, 1.6, 0.08, 0.66, 4.3), (0.62, 0.3, 0.5, 0.34, 0.48, 3.4), (-0.55, 0.35, 2.5, 0.4, 0.4, 2.5), (-0.1, -0.65, 4.6, 0.42, 0.42, 2.7)))
