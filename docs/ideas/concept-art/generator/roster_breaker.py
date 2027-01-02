"""What the Breaker Fields are made of, hulls and scrap of the fill, wrecks that are Deposits, rocks, what lies on the ground, a piece that falls and the animal. See rosters.py.
breaker_places.py adds the wrecks of a Storm, their marks, the tanks, instruments and pools, and the three buildings.

Four kinds of things must be told apart at once, so each has colours of its own:
- the fill is cold, dull steel with some rust, all broken, half buried and dark;
- a wreck that is a Deposit has its paint still: cream with a mustard band and a light that is on, on a burnt spot;
- what nobody can remove is the land itself: layered rock in the colours of the ground;
- what only lies about is flat.
"""

import math
import random

import bpy
from build_models import C, COLORS, GLOW, MODELS, SN, ball, box, cone, limb, mat, model, path, ring
from land_parts import boulder, shade
from mathutils import Vector
from pictures import at, load, picture

MODELS.clear()

COLORS.update({
    "scrappale": "6c7275", "scrap": "62696c", "scrapmid": "585f63", "scrapdark": "4a5054", "scrapblack": "282c30",
    "oxide": "5b4434", "oxidedark": "4a372b", "oxidelight": "7a4f36",
    "paint": "c6b48f", "paintlight": "d2c19b", "paintdark": "a3967a", "band": "ad802f", "innards": "35302d", "copper": "b0653c", "bare": "a3afb3", "barelight": "c0c9c9",
    "sootlight": "8f8674", "soot": "5f5a52", "sootdark": "403d39",
    "mesa": "6f6d6a", "mesalight": "85827d", "mesamid": "585654", "mesadark": "403f3f",
    "plank": "bf9160", "planklight": "d3aa77", "plankdark": "98703f", "logend": "dcb988", "bark": "70503a", "cord": "4c4438",
    "burnt": "2e2d2d", "burntlight": "3f3d3b", "ashcloud": "6b635d",
    "stone": "b0a288", "stonelight": "c9bda2", "stonemid": "958871", "stonedark": "5d5446",
})
GLOW.update({"ring": "ff4a26", "fire": "ff7a24", "fireyellow": "ffc04a"})

STEEL = ("scrappale", "scrap", "scrapmid", "scrapdark")
DEAD = ("scrap", "scrapmid", "scrapmid", "scrapdark", "oxide", "oxidedark")
FRESH = ("paintlight", "paint", "paint", "paint", "paintdark", "sootlight", "soot")
MESA = ("mesalight", "mesa", "mesamid", "mesadark")
PI = math.pi


def panels(rnd, stations, a0, a1, n, names, missing=0.0, band=None, thick=0.07, jitter=0.0, dents=0.0, sooty=None):
    """The skin of a hull along X: plates between `stations` of (x, radius, height of its middle) and between two angles, 0 to +Y and a quarter turn up."""
    bm_verts, faces, kinds = [], [], []
    dead = not sooty  # Scrap is calm: a whole ring of its skin has about one colour.
    for i in range(len(stations) - 1):
        whole = rnd.choice(names)
        for j in range(n):
            if rnd.random() < missing:
                continue
            (x0, r0, z0), (x1, r1, z1) = stations[i], stations[i + 1]
            gap = 0.03 * (x1 - x0)
            angles = (a0 + (a1 - a0) * (j + 0.03) / n, a0 + (a1 - a0) * (j + 0.97) / n)
            push = rnd.uniform(0, jitter)
            dented = [-r0 * rnd.uniform(0.1, 0.27) if rnd.random() < dents else 0.0 for _ in range(4)]
            first = len(bm_verts)
            for inner in (0, thick):
                for corner, (x, r, z, a) in enumerate(((x0 + gap, r0, z0, angles[0]), (x1 - gap, r1, z1, angles[0]), (x1 - gap, r1, z1, angles[1]), (x0 + gap, r0, z0, angles[1]))):
                    k = r - inner + push + dented[corner]
                    bm_verts.append((x, C(a) * k, z + SN(a) * k))
            f = first
            quads = [(f, f + 1, f + 2, f + 3), (f + 7, f + 6, f + 5, f + 4), (f, f + 4, f + 5, f + 1), (f + 1, f + 5, f + 6, f + 2), (f + 2, f + 6, f + 7, f + 3), (f + 3, f + 7, f + 4, f)]
            faces.extend(quads)
            name = band if band and i in band[1] else None
            kind = band[0] if name else whole if dead and rnd.random() < 0.8 else rnd.choice(names)
            if sooty and rnd.random() < sooty[min(i, len(sooty) - 1)]:
                kind = rnd.choice(("soot", "sootdark", "sootlight"))
            kinds.extend([kind] * 6)
    data = bpy.data.meshes.new("panels")
    data.from_pydata(bm_verts, [], faces)
    used = list(dict.fromkeys(kinds))
    for name in used:
        data.materials.append(mat(name))
    for face, name in zip(data.polygons, kinds):
        face.material_index = used.index(name)
    o = bpy.data.objects.new("panels", data)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    return o


def rib(m, x, r, z, a0, a1, thick=0.09, n=7):
    points = [(x, C(a0 + (a1 - a0) * i / n) * r, z + SN(a0 + (a1 - a0) * i / n) * r) for i in range(n + 1)]
    for a, b in zip(points, points[1:]):
        limb(m, a, b, thick, n=4)


def plates(rnd, n, wide, tall, names=DEAD, size=(0.5, 1.1)):
    """A heap of plates, pipes and hoops that lean on each other."""
    n, size = (n + 1) // 2, (size[0] * 1.3, size[1] * 1.3)
    for i in range(n):
        a, r = rnd.uniform(0, 6.3), wide * math.sqrt(rnd.random())
        x, y = C(a) * r, SN(a) * r
        z = tall * max(0.0, 1 - r / wide) + 0.1
        m = rnd.choice(names)
        s = rnd.uniform(*size)
        kind = i % 6
        if kind == 5:
            ring(m, (x, y, z + 0.15), s * 0.42, 0.07, (rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0), 9)
        elif kind == 4:
            limb(m, (x, y, z - 0.3), (x + rnd.uniform(-0.8, 0.8), y + rnd.uniform(-0.8, 0.8), z + rnd.uniform(0.4, 1.0)), 0.07, n=5)
        else:
            box(m, (x, y, z), (s, s * 0.7, 0.09), rot=(rnd.uniform(-0.45, 0.45), rnd.uniform(-0.45, 0.45), a), top=0.95)


# --- The fill: along its rim --------------------------------------------------------------------------------------------

@model(None)
def breaker_rim_plates():
    """Torn plates on end, leaning inwards (+Y)."""
    rnd = random.Random(2)
    for x, w, h, lean, turn, m in ((-0.75, 1.1, 1.9, -0.28, 0.12, "scrapmid"), (0.3, 1.2, 2.4, -0.2, -0.1, "scrap"), (1.1, 0.8, 1.5, -0.38, -0.3, "oxide"), (-0.1, 0.9, 1.1, -0.5, 0.25, "scrapdark")):
        y = -0.35 if h < 1.2 else 0.0
        box(m, (x, y - lean * h / 2, h / 2 - 0.1), (w, 0.1, h), rot=(lean, 0, turn), top=0.82)
        for q in (-0.3, 0.3):
            box("scrapdark" if m != "scrapdark" else "oxidedark", (x + w * q, y - lean * h / 2 - 0.08, h / 2 - 0.1), (0.09, 0.07, h * 0.92), rot=(lean, 0, turn))
    plates(rnd, 7, 1.1, 0.3, size=(0.3, 0.6))


@model(None)
def breaker_rim_engine():
    """A dead engine: its bell looks out, black inside."""
    rnd = random.Random(3)
    n = Vector((0.25, -1, 0.28)).normalized()
    c = Vector((0, 0.2, 0.85))
    limb("scrapdark", c + n * 0.75, c - n * 0.15, 0.95, 0.5, n=10)
    limb("scrapblack", c + n * 0.77, c + n * 0.5, 0.84, 0.6, n=10)
    limb("oxide", c - n * 0.1, c - n * 0.35, 0.62, 0.62, n=10)
    limb("scrapmid", c - n * 0.35, c - n * 1.3, 0.55, 0.45, n=8)
    for a in range(5):
        t = a * 1.256
        side = Vector((C(t), 0, SN(t)))
        limb("scrap", c - n * 0.3 + side * 0.6, c - n * 1.25 + side * 0.5, 0.07, n=4)
    plates(rnd, 8, 1.3, 0.2, size=(0.35, 0.7))


@model(None)
def breaker_rim_tank():
    rnd = random.Random(5)
    limb("scrapmid", (-1.1, 0.1, 0.62), (0.9, 0.0, 0.74), 0.62, n=10)
    limb("oxide", (-0.55, 0.07, 0.65), (-0.35, 0.06, 0.66), 0.66, n=10)
    limb("oxide", (0.35, 0.03, 0.7), (0.55, 0.02, 0.71), 0.66, n=10)
    limb("scrapdark", (-1.35, 0.11, 0.61), (-1.1, 0.1, 0.62), 0.35, 0.62, n=10)
    limb("scrapblack", (0.9, 0, 0.74), (0.93, 0, 0.74), 0.5, n=10)
    path("oxidedark", [(0.2, -0.3, 1.2), (0.2, -0.85, 1.0), (0.45, -1.0, 0.1)], 0.08, n=5)
    plates(rnd, 7, 1.3, 0.25, size=(0.35, 0.7))


@model(None)
def breaker_rim_girders():
    rnd = random.Random(7)
    for a, b, m in (((-1.2, 0.3, 0), (0.6, -0.2, 1.9), "oxide"), ((0.9, 0.4, 0), (-0.5, 0.2, 2.2), "scrapmid"), ((-0.2, 0.7, 0), (1.2, -0.3, 1.3), "scrap")):
        p, q = Vector(a), Vector(b)
        d = (q - p)
        side = Vector((-d.y, d.x, 0)).normalized() * 0.14
        limb(m, p + side, q + side, 0.06, n=4)
        limb(m, p - side, q - side, 0.06, n=4)
        for i in range(6):
            t = i / 6
            limb(m, p + d * t + side, p + d * (t + 1 / 6) - side, 0.035, n=4)
    plates(rnd, 11, 1.3, 0.4, size=(0.4, 0.8))


# --- The fill: hulls that stick out of it -----------------------------------------------------------------------------------

@model(None)
def breaker_hull_ribs():
    """The ribs of a ship, with some of its skin."""
    rnd = random.Random(11)
    stations = [(-3.0, 1.5, -0.1), (-1.8, 1.85, 0.0), (-0.6, 2.05, 0.05), (0.6, 2.1, 0.05), (1.8, 2.05, 0.0), (3.0, 1.9, -0.1)]
    for i, (x, r, z) in enumerate(stations):
        rib("oxide" if i % 2 else "scrapmid", x, r, z, 0.05 + 0.35 * (i == 4), PI - 0.05 - (0.9 if i == 5 else 0), 0.1)
    panels(rnd, stations[:4], 0.1, PI - 0.1, 8, DEAD, missing=0.28)
    limb("oxidedark", (-3.0, 0, 1.4), (2.0, 0, 2.1), 0.09, n=4)
    limb("scrapmid", (-1.8, 1.4, 1.1), (3.0, 1.45, 1.1), 0.06, n=4)


@model(None)
def breaker_hull_bow():
    """A bow, nose down."""
    rnd = random.Random(13)
    stations = [(-2.2, 0.35, 0.1), (-1.4, 0.85, 0.25), (-0.4, 1.25, 0.45), (0.7, 1.45, 0.65), (1.7, 1.5, 0.85)]
    panels(rnd, stations, -0.5, PI + 0.5, 9, ("scrap", "scrapmid", "scrapmid", "scrapdark", "scrappale", "oxide"), missing=0.05)
    limb("scrapblack", (-1.9, 0, 0.17), (1.35, 0, 0.78), 0.3, 1.35, n=12)
    for i in (1, 3, 4):
        rib("oxidedark", *stations[i][:1], stations[i][1] + 0.03, stations[i][2], -0.5, PI + 0.5, 0.08, 9)
    for x in (-0.6, 0.1, 0.8):
        box("scrapblack", (x, -1.22 - 0.12 * (x + 0.6), 0.95 + 0.17 * (x + 0.6)), (0.34, 0.16, 0.2), rot=(0.3, 0, 0))


@model(None)
def breaker_hull_fin():
    """A fin that stands out far."""
    rnd = random.Random(17)
    data = [(-0.9, 0, -0.4), (1.2, 0, -0.4), (1.5, 0, 2.6), (1.05, 0, 4.1), (0.35, 0, 3.9)]
    for y, m in ((0.0, "scrapmid"),):
        verts = [(x, y + 0.12, z) for x, _, z in data] + [(x, y - 0.12, z) for x, _, z in data]
        mesh = bpy.data.meshes.new("fin")
        k = len(data)
        mesh.from_pydata(verts, [], [tuple(range(k))[::-1], tuple(range(k, 2 * k))] + [(i, (i + 1) % k, (i + 1) % k + k, i + k) for i in range(k)])
        mesh.materials.append(mat(m))
        o = bpy.data.objects.new("fin", mesh)
        bpy.context.scene.collection.objects.link(o)
    for s in (1, -1):
        box("scrap", (0.55, 0.14 * s, 1.5), (1.1, 0.06, 1.3), rot=(0, 0.12, 0))
        box("oxide", (0.85, 0.14 * s, 3.1), (0.7, 0.06, 0.8), rot=(0, 0.2, 0))
        box("scrapdark", (0.1, 0.15 * s, 0.4), (1.3, 0.08, 0.14))
    plates(rnd, 9, 1.5, 0.3, size=(0.5, 1.0))


@model(None)
def breaker_hull_turret():
    """A turret of the old battle, its guns in the air."""
    rnd = random.Random(19)
    cone("scrapdark", (0, 0, 0.3), 1.5, 1.35, 0.7, n=10)
    cone("scrapmid", (0, 0.1, 0.95), 1.25, 0.85, 0.75, rot=(0.1, 0.08, 0), n=8)
    box("oxide", (0, -0.75, 1.1), (1.1, 0.5, 0.5), rot=(0.5, 0, 0), top=0.85)
    for x in (-0.3, 0.3):
        limb("scrapdark", (x, -0.7, 1.15), (x * 1.1, -2.5, 2.15 + x * 0.4), 0.14, 0.1, n=7)
        limb("oxidedark", (x * 1.1, -2.4, 2.1 + x * 0.4), (x * 1.1, -2.75, 2.3 + x * 0.4), 0.17, n=7)
    box("scrappale", (0.55, 0.5, 1.3), (0.5, 0.5, 0.3), rot=(0.1, 0.1, 0.4))
    plates(rnd, 8, 1.8, 0.2, size=(0.5, 0.9))


@model(None)
def breaker_hull_tube():
    """A piece of a hull that broke at both ends, hollow."""
    rnd = random.Random(23)
    stations = [(-1.7, 1.25, 0.75), (-0.6, 1.3, 0.8), (0.5, 1.3, 0.85), (1.6, 1.25, 0.9)]
    panels(rnd, stations, -0.9, PI + 0.9, 11, ("scrap", "scrapmid", "scrapmid", "scrapdark", "oxide"), missing=0.1, thick=0.1)
    limb("scrapblack", (-1.0, 0, 0.77), (1.0, 0, 0.87), 1.12, n=12)
    for x, r, z in stations[1:3]:
        rib("oxide", x, r + 0.03, z, -0.9, PI + 0.9, 0.08, 9)
    plates(rnd, 8, 1.9, 0.0, size=(0.4, 0.9))


# --- Wrecks that are Deposits ----------------------------------------------------------------------------------------------

def burnt(rnd, reach):
    """The flat black spot where it came down, which no scrap of the fill has."""
    cone("burnt", (0, 0, 0.025), reach, reach * 0.94, 0.05, n=13)
    o = bpy.context.object
    for v in o.data.vertices:
        k = rnd.uniform(0.86, 1.0)
        v.co.x, v.co.y = v.co.x * k, v.co.y * k
    shade(("burntlight", "burnt"), rnd, by_height=False)


def light(x, y, z, r=0.1):
    cone("innards", (x, y, z), r * 1.3, r * 1.3, 0.06, n=8)
    ball("lamp", (x, y, z + 0.06), (r, r, r), sub=1)


@model(None)
def breaker_metal():
    with at(s=0.86):
        metal(random.Random(31))


def metal(rnd):
    """A piece of a hull with its paint on, and a stack of bare plates beside it: Metal."""
    burnt(rnd, 1.05)
    stations = [(-0.85, 0.5, 0.3), (-0.3, 0.56, 0.34), (0.15, 0.58, 0.36), (0.65, 0.58, 0.38)]
    with at(0, 0.2, 0, 0.25):
        panels(rnd, stations, -0.35, PI + 0.35, 7, FRESH, band=("band", (1,)), thick=0.06, missing=0.05, dents=0.42, sooty=(0.1, 0.12, 0.6))
        limb("innards", (-0.75, 0, 0.3), (0.4, 0, 0.37), 0.48, n=10)
        limb("paintdark", (-1.05, 0, 0.26), (-0.85, 0, 0.3), 0.3, 0.5, n=9)
        for a in (0.3, 1.1, 1.9, 2.7):
            limb("bare", (0.4, C(a) * 0.5, 0.37 + SN(a) * 0.5), (0.98, C(a) * 0.5, 0.4 + SN(a) * 0.5), 0.045, n=4)
        rib("bare", 0.92, 0.5, 0.4, 0.1, PI - 0.1, 0.05, 6)
        light(-0.45, -0.1, 0.92)
    for i in range(3):
        box("barelight" if i % 2 else "bare", (0.35 + 0.03 * i, -0.66, 0.09 + 0.08 * i), (0.62, 0.42, 0.07), rot=(0, 0, 0.2 * i - 0.1))


@model(None)
def breaker_parts():
    with at(s=0.9):
        parts(random.Random(37))


def parts(rnd):
    """An engine on its side with its copper windings open: Parts."""
    burnt(rnd, 1.05)
    n = Vector((-1, -0.35, 0.18)).normalized()
    c = Vector((0.1, 0.1, 0.52))
    limb("sootlight", c + n * 0.95, c + n * 0.68, 0.56, 0.44, n=10)
    limb("paint", c + n * 0.68, c + n * 0.35, 0.44, 0.3, n=10)
    limb("innards", c + n * 0.96, c + n * 0.75, 0.47, 0.3, n=10)
    limb("band", c + n * 0.42, c + n * 0.3, 0.4, n=10)
    limb("innards", c + n * 0.3, c - n * 0.75, 0.3, n=8)
    for i in range(4):
        limb("copper", c + n * (0.2 - i * 0.24), c + n * (0.06 - i * 0.24), 0.43, n=10)
    box("soot", c - n * 0.55 + Vector((0.1, -0.33, 0.12)), (0.42, 0.1, 0.34), rot=(0.3, 0.1, 0.5))
    limb("paint", c - n * 0.72, c - n * 1.0, 0.44, 0.34, n=8)
    for s in (1, -1):
        limb("bare", c + n * 0.25 + Vector((0, 0.3 * s, 0.33)), c - n * 0.75 + Vector((0, 0.3 * s, 0.33)), 0.05, n=5)
    light(*(c - n * 0.86 + Vector((0, 0, 0.42))), 0.1)
    for x, y, r in ((0.45, -0.62, 0.24), (0.0, -0.72, 0.17)):  # Gears that rolled out.
        cone("bare", (x, y, 0.1), r, r, 0.1, n=10)
        cone("copper", (x, y, 0.17), r * 0.45, r * 0.45, 0.06, n=8)
        for i in range(7):
            a = i * 2 * PI / 7
            box("bare", (x + C(a) * r, y + SN(a) * r, 0.1), (0.1, 0.09, 0.09), rot=(0, 0, a))


def bow(rnd):
    """A whole ship's bow that fell lately, 6 m long: the Sleeping Wreck in the colours of a Deposit."""
    burnt(rnd, 3.0)
    stations = [(-2.9, 0.35, 0.3), (-2.2, 0.85, 0.5), (-1.3, 1.2, 0.72), (-0.3, 1.4, 0.92), (0.7, 1.45, 1.05), (1.7, 1.45, 1.15), (2.7, 1.4, 1.2)]
    panels(rnd, stations[:5], -0.6, PI + 0.6, 10, FRESH, band=("band", (2,)), thick=0.09, missing=0.04, dents=0.4, sooty=(0.3, 0.12, 0.05, 0.3))
    limb("innards", (-2.6, 0, 0.35), (0.3, 0, 1.0), 0.3, 1.25, n=12)
    limb("paintdark", (-3.15, 0, 0.24), (-2.85, 0, 0.3), 0.12, 0.36, n=10)
    for i in (3, 4, 5, 6):
        rib("bare" if i > 4 else "scrapdark", stations[i][0], stations[i][1] + 0.03, stations[i][2], -0.6, PI + 0.6, 0.085, 10)
    for a in (0.2, 0.9, 1.6, 2.3, 2.95):
        limb("bare", (0.7, C(a) * 1.42, 1.05 + SN(a) * 1.42), (2.7, C(a) * 1.38, 1.2 + SN(a) * 1.38), 0.055, n=4)
    box("innards", (0.8, 0, 0.85), (0.9, 1.5, 1.2))
    for i, m in enumerate(("copper", "bare", "copper")):
        limb(m, (1.0 + i * 0.3, -0.5, 0.75), (1.0 + i * 0.3, 0.5, 0.75), 0.33, n=9)
    for x in (-1.5, -0.8, -0.1):
        r = 1.12 + (x + 1.5) * 0.18
        z = 0.95 + (x + 1.5) * 0.2
        ring("scrapdark", (x, -r, z), 0.17, 0.05, (PI / 2 - 0.2, 0, 0), 9)
        cone("lamp" if x == -1.5 else "scrapblack", (x, -r - 0.01, z), 0.15, 0.15, 0.06, rot=(PI / 2 - 0.2, 0, 0), n=8)
    data = [(-0.9, 0, 2.0), (0.6, 0, 2.3), (1.0, 0, 3.9), (0.35, 0, 3.8)]
    mesh = bpy.data.meshes.new("fin")
    verts = [(x, 0.09, z) for x, _, z in data] + [(x, -0.09, z) for x, _, z in data]
    mesh.from_pydata(verts, [], [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, (i + 1) % 4 + 4, i + 4) for i in range(4)])
    mesh.materials.append(mat("paint"))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("fin", mesh))
    for s in (1, -1):
        box("band", (0.5, 0.1 * s, 3.1), (0.75, 0.05, 0.3), rot=(0, 0.1, 0))
    for i in range(5):  # Plates that came off, in a stack.
        box("barelight" if i % 2 else "bare", (1.7 + 0.04 * i, -2.35, 0.1 + 0.09 * i), (1.0, 0.7, 0.08), rot=(0, 0, 0.12 * i - 0.2))
    for i in range(3):
        box("paint", (0.3 + 0.05 * i, -2.5, 0.1 + 0.09 * i), (0.8, 0.6, 0.08), rot=(0, 0, 0.5 - 0.15 * i))


@model(None)
def breaker_cargo():
    with at(s=0.86):
        cargo(random.Random(47))


def cargo(rnd):
    """A cargo box that burst when it fell, full of timber: Wood. It is square where the wrecks of Metal and Parts are round."""
    burnt(rnd, 1.25)
    with at(0, 0.1, 0, 0.18):
        # The back half of the box still stands, the front lies open.
        box("innards", (-0.55, 0, 0.44), (0.9, 0.86, 0.72))
        for s in (1, -1):
            for i in range(4):
                kind = ("paint", "band", "paint", "sootlight")[i]
                box(kind, (-0.95 + i * 0.27, 0.47 * s, 0.44 - 0.03 * i), (0.25, 0.06, 0.82 - 0.1 * (i == 3)), rot=(rnd.uniform(-0.09, 0.09), 0, rnd.uniform(-0.05, 0.05)))
        for i in range(3):
            box(("paint", "band", "soot")[i], (-0.93 + i * 0.29, rnd.uniform(-0.02, 0.02), 0.88 - 0.02 * i), (0.27, 0.98, 0.06), rot=(rnd.uniform(-0.05, 0.05), rnd.uniform(-0.1, 0.1), 0))
        box("paintdark", (-1.09, 0, 0.44), (0.06, 0.92, 0.84))
        light(-0.93, 0.25, 0.94, 0.09)
        # Logs slide out of it.
        for y, z, l in ((-0.3, 0.2, 1.35), (0.0, 0.18, 1.55), (0.3, 0.2, 1.25), (-0.16, 0.44, 1.35), (0.15, 0.44, 1.5), (0.0, 0.67, 1.2)):
            a, b = Vector((-0.5, y, z + 0.03)), Vector((-0.5 + l, y * 1.12, z - 0.05))
            limb("bark", a, b, 0.145, n=8)
            limb("logend", b, b + Vector((0.025, 0, 0)), 0.118, n=8)
        limb("cord", (0.42, -0.5, 0.05), (0.42, -0.2, 0.66), 0.03, n=4)
        limb("cord", (0.42, -0.2, 0.66), (0.42, 0.25, 0.66), 0.03, n=4)
    # Boards in a stack and a crate beside it.
    for i in range(4):
        for j in range(2):
            box(("planklight", "plank", "plank", "planklight")[(i + j) % 4], (0.1 + 0.02 * i, -0.72 - 0.2 * j, 0.08 + 0.085 * i), (1.0, 0.18, 0.07), rot=(0, 0, 0.1))
    box("plank", (-0.72, -0.78, 0.2), (0.4, 0.4, 0.38), rot=(0, 0, -0.35))
    for q in (0.06, 0.34):
        box("plankdark", (-0.72, -0.78, q), (0.43, 0.43, 0.06), rot=(0, 0, -0.35))


@model(None)
def breaker_stone():
    """Stone: brown, blunt and broken into blocks, so that nobody takes it for Salt."""
    rnd = random.Random(53)
    cone("stonedark", (0, 0, 0.03), 0.85, 0.72, 0.07, n=9)
    for x, y, w, h, turn in ((0.05, 0.12, 0.78, 0.8, 0.3), (-0.42, -0.12, 0.5, 0.46, 0.9), (0.42, -0.2, 0.52, 0.5, -0.4), (0.0, -0.48, 0.4, 0.28, 0.2)):
        box(("stone", "stonelight", "stonemid")[rnd.randrange(3)], (x, y, h / 2), (w, w * 0.8, h), rot=(rnd.uniform(-0.14, 0.14), rnd.uniform(-0.14, 0.14), turn), top=0.72)
        box("stonelight", (x, y, h * 0.97), (w * 0.62, w * 0.5, 0.09), rot=(0.05, 0.05, turn), top=0.8)


# --- Rocks that block: Obstacles -------------------------------------------------------------------------------------------

def layered(rnd, x, y, width, length, height):
    """A stump of layered rock with straight broken faces: layers of uneven height that stand in and out a little, level and pale on top."""
    n = 7
    outline = []
    for i in range(n):
        a = 2 * PI * (i + rnd.uniform(-0.3, 0.3)) / n
        k = 1 / max(abs(C(a)), abs(SN(a))) * 0.6 + 0.4  # Between round and square.
        outline.append((C(a) * k * rnd.uniform(0.82, 1.0), SN(a) * k * rnd.uniform(0.82, 1.0)))
    z, shift = -0.1, (rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12))
    layers = max(2, round(height / 0.5))
    for i in range(layers):
        t = i / max(1, layers - 1)
        tall = (height + 0.1) / layers * rnd.uniform(0.75, 1.25) if i < layers - 1 else height - z
        k = (1 - 0.3 * t) * (1.0 if i % 2 else 0.9)
        verts = []
        for level, q in ((z, k * 1.02), (z + tall, k * 0.95)):
            verts += [((x + (px * q + shift[0] * t) * width / 2), (y + (py * q + shift[1] * t) * length / 2), level) for px, py in outline]
        mesh = bpy.data.meshes.new("layer")
        mesh.from_pydata(verts, [], [tuple(range(n, 2 * n))] + [(j, (j + 1) % n, (j + 1) % n + n, j + n) for j in range(n)])
        for name in MESA:
            mesh.materials.append(mat(name))
        for face in mesh.polygons:
            face.material_index = (0 if i == layers - 1 else 1) if face.index == 0 else (2 if i % 2 else 3)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new("layer", mesh))
        z += tall


def row(rnd, along):
    for a, b, width, length, height in (
        (-2.15, 0.1, 2.6, 2.5, 2.1), (0.3, -0.05, 2.8, 3.3, 3.0), (2.35, 0.05, 2.6, 2.2, 1.7), (-0.95, -0.95, 1.0, 1.1, 0.9), (1.5, 0.95, 1.0, 1.1, 1.0),
    ):
        layered(rnd, *((b, a, width, length, height) if along == "y" else (a, b, length, width, height)))


@model(None)
def breaker_rocks_low():
    rnd = random.Random(3)
    layered(rnd, -0.15, 0.15, 2.5, 2.5, 2.0)
    layered(rnd, 0.85, -0.8, 1.2, 1.2, 1.0)
    layered(rnd, -1.0, -0.95, 0.9, 0.9, 0.6)


@model(None)
def breaker_rocks_deep():
    row(random.Random(5), "y")


@model(None)
def breaker_rocks_wide():
    row(random.Random(11), "x")


# --- What decorates the land: flat -------------------------------------------------------------------------------------------

@model(None)
def breaker_stones():
    rnd = random.Random(4)
    for x, y, r in ((0, 0, 0.3), (0.3, 0.16, 0.19), (-0.24, 0.24, 0.16), (0.08, -0.3, 0.13)):
        boulder(rnd, (x, y, 0), (r * 1.3, r * 1.1, r * 0.8), ("mesa", "mesamid", "mesadark"))


@model(None)
def breaker_chips():
    """Bits of plate, trodden flat."""
    rnd = random.Random(9)
    for i in range(6):
        a, r = i * 2.4, 0.1 + 0.09 * i
        box(("scrapmid", "oxidedark", "scrap")[i % 3], (C(a) * r, SN(a) * r, 0.03), (rnd.uniform(0.14, 0.34), rnd.uniform(0.1, 0.2), 0.04), rot=(rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), a), top=0.9)


@model(None)
def breaker_sheet():
    """One plate, half under the dust."""
    box("scrapmid", (0, 0, 0.03), (0.95, 0.6, 0.05), rot=(0.05, -0.04, 0.2), top=0.97)
    box("oxidedark", (0.1, 0.05, 0.065), (0.12, 0.56, 0.03), rot=(0.05, -0.04, 0.2))
    box("scrapdark", (0.62, -0.3, 0.03), (0.3, 0.24, 0.04), rot=(0, 0.1, 0.9))


@model(None)
def breaker_hoop():
    ring("oxidedark", (0, 0, 0.05), 0.42, 0.05, (0.06, 0.04, 0), 11)
    limb("scrapmid", (0.3, -0.5, 0.05), (0.9, 0.1, 0.06), 0.04, n=4)


# --- From the picture of the world ---------------------------------------------------------------------------------------------

@model(None)
def breaker_hand():
    """A hand as high as a house, and nobody knows whose."""
    limb("scrapmid", (0, 0, -0.5), (0, 0, 1.5), 0.95, 0.75, n=9)
    ring("oxide", (0, 0, 1.3), 0.82, 0.13, n=11)
    ring("oxidedark", (0, 0, 0.7), 0.9, 0.1, n=11)
    box("scrap", (0, 0, 2.5), (1.9, 0.85, 1.7), top=1.15)
    box("scrapdark", (0, -0.45, 2.45), (1.3, 0.12, 1.1), top=1.1)
    for i in range(4):
        x = -0.82 + i * 0.55
        l = 0.95 + 0.22 * (i in (1, 2))
        bend = 0.25 + 0.16 * i
        points = [Vector((x, 0, 3.3)), Vector((x * 1.14, -0.08, 3.4 + l)), Vector((x * 1.2, -0.25 - bend, 3.4 + l * 1.75)), Vector((x * 1.2, -0.6 - bend * 2, 3.4 + l * 2.1))]
        for (p, q), r in zip(zip(points, points[1:]), (0.24, 0.21, 0.17)):
            limb("scrap" if r != 0.21 else "scrapmid", p, q, r, r * 0.9, n=6)
            ball("oxide", p, r * 1.15, sub=1)
    path("scrap", [(-0.95, 0, 2.2), (-1.65, -0.2, 2.8), (-1.7, -0.55, 3.5)], 0.25, 0.17, n=6)


@model(None)
def breaker_falling():
    """A piece on its way down. Its fire and smoke trail along the way it comes, `_fallFrom` of ComingDepositRing: from beyond the ring as the camera sees it, so that they don't hide it."""
    d = Vector((26, 14, 30)).normalized()
    c = Vector((0, 0, 0.8))
    box("paintdark", c, (1.9, 1.35, 0.95), rot=(0.5, 0.6, 0.3), top=0.72)
    box("paint", c + Vector((-0.25, -0.3, 0.25)), (1.3, 0.9, 0.5), rot=(0.35, 0.5, 0.5), top=0.8)
    box("oxide", c + Vector((-0.45, 0.1, -0.35)), (1.1, 0.9, 0.7), rot=(-0.3, 0.5, 1.0), top=0.75)
    ring("oxidedark", c + d * 0.2, 0.78, 0.09, rot=(0.3, 0.72, 0.4), n=9)
    for dx, dy, l, r, m in ((0.1, 0, 4.2, 0.52, "fire"), (0.3, -0.3, 2.9, 0.3, "fireyellow"), (-0.2, 0.35, 3.0, 0.28, "fire"), (0.0, -0.45, 2.2, 0.2, "fireyellow")):
        a = c + d * 0.35 + Vector((dx, dy, 0))
        limb(m, a, a + d * l, r, 0.02, n=7)
    for i in range(8):
        ball("ashcloud", c + d * (3.9 + i * 0.72) + Vector((0.13 * (-1) ** i, 0.1 * (-1) ** (i // 2), 0)), 0.17 + i * 0.045, sub=1)


WORLD = load("environments")
for other in [name for name in MODELS if not name.startswith("breaker_")]:
    del MODELS[other]


@model(None)
def breaker_tin_crab():
    with at(s=0.36):
        picture(WORLD["tin_crab"])


import breaker_places  # noqa: E402, F401  It builds with the parts above.
