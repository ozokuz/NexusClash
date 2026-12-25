"""Signature economy buildings for ten Factions, and one diorama. See ../kit.py and ../render.sh."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Matrix

colour("slops", "6a5c33")
colour("slopsdark", "4b4327")
colour("brick", "74503f")
colour("roofblue", "38475f")
colour("lacquer", "7a3a31")
colour("copper", "8a5a3a")
colour("coal", "201f22")
colour("thatch", "93784c")
colour("earth", "54452f")
colour("grass", "56613a")
colour("canvas", "8f8468")
colour("voidskin", "231d31")
colour("ore", "8f5a38")


# --- Helpers

def place(fn, loc=(0, 0, 0), turn=0.0, k=1.0, *args, **kw):
    """Runs fn at the origin, then moves, turns and scales what it made. Figures get the smaller heads of the concept art."""
    before = set(bpy.data.objects)
    fn(*args, **kw)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    neck = kit._necks[0] if kit._necks else None
    m = Matrix.Translation(loc) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(k, 4)
    for o in new:
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        if neck:
            z0, s = neck
            mid = [sum(p[i] for p in pts) / len(pts) for i in range(3)]
            if mid[2] > z0 and abs(mid[0]) < 0.36 and abs(mid[1]) < 0.5:
                pts = [Vector((p.x * s, p.y * s, z0 + (p.z - z0) * s)) for p in pts]
        o.matrix_world = Matrix.Identity(4)
        for v, p in zip(o.data.vertices, pts):
            v.co = m @ p
    kit._necks.clear()


def crate(x, y, z, s=0.4, turn=0.0, m="wood"):
    box(m, (x, y, z + s / 2), (s, s, s), rot=(0, 0, turn))
    box("bark", (x, y, z + s * 0.5), (s * 1.05, s * 1.05, s * 0.12), rot=(0, 0, turn))
    box("bark", (x, y, z + s), (s * 1.05, s * 0.16, s * 0.08), rot=(0, 0, turn + PI / 4))


def barrel(x, y, z=0.0, r=0.2, h=0.5, m="wood"):
    cone(m, (x, y, z + h / 4), r * 0.82, r, h / 2, n=9)
    cone(m, (x, y, z + h * 0.75), r, r * 0.82, h / 2, n=9)
    for a in (0.25, 0.75):
        ring("dark", (x, y, z + h * a), r * 0.95, 0.02, n=9)


def heap(m, x, y, z, r, seed=1, n=9, lump=0.14):
    """A pile of lumps on a low cone."""
    rnd = random.Random(seed)
    cone(m, (x, y, z + r * 0.25), r, r * 0.25, r * 0.5, n=8)
    for i in range(n):
        t, d = rnd.uniform(0, 2 * PI), rnd.uniform(0.1, 0.85) * r
        ball(m, (x + d * C(t), y + d * SN(t), z + (r - d) * 0.5 + 0.03), lump * rnd.uniform(0.7, 1.2), rot=(t, d, 0), sub=1)


def blob(m, x, y, r, z=0.0):
    ball(m, (x, y, z + r * 0.72), (r, r * 0.95, r * 0.82))
    disc(m, (x, y, z + 0.03), r * 1.1, 0.06, 10)
    for s in (-1, 1):
        ball("black", (x + s * r * 0.3 - r * 0.25, y - r * 0.9, z + r * 0.85), r * 0.12, sub=1)


def ground(m, w, d, seed, z=0.0, h=0.5, n=26):
    """An uneven slab: a wobbly outline with a slightly bumpy top."""
    rnd = random.Random(seed)
    me = bpy.data.meshes.new("ground")
    pts, faces = [], []
    ringpts = []
    for i in range(n):
        t = i * 2 * PI / n
        q = max(abs(C(t)), abs(SN(t))) * 0.86 + 0.14  # Between a circle and a rectangle.
        k = rnd.uniform(0.95, 1.02) / q
        ringpts.append((w / 2 * C(t) * k, d / 2 * SN(t) * k))
    for f, zz in ((1.0, z), (1.0, z - h * 0.5), (0.93, z - h)):
        pts += [(x * f, y * f, zz + (rnd.uniform(-0.05, 0.03) if zz == z else 0)) for x, y in ringpts]
    for f in (0.66, 0.33):
        pts += [(x * f, y * f, z + rnd.uniform(-0.03, 0.03)) for x, y in ringpts]
    pts.append((0, 0, z))
    for i in range(n):
        j = (i + 1) % n
        faces += [(i, n + i, n + j, j), (n + i, 2 * n + i, 2 * n + j, n + j), (3 * n + i, i, j, 3 * n + j),
                  (4 * n + i, 3 * n + i, 3 * n + j, 4 * n + j), (5 * n, 4 * n + i, 4 * n + j)]
    me.from_pydata([Vector(p) for p in pts], [], faces)
    o = bpy.data.objects.new("ground", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def cable(m, a, b, sag=0.3, r=0.025, n=7):
    pts = [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n,
            a[2] + (b[2] - a[2]) * i / n - sag * 4 * (i / n) * (1 - i / n)) for i in range(n + 1)]
    for p, q in zip(pts, pts[1:]):
        limb(m, p, q, r, n=4)
    return pts


# --- Gelatinate

@model(3.1)
def gelatinate_digestion_pool():
    disc("stonedark", (0, 0.2, 0.06), 2.65, 0.12, 11)
    for x, y, z, w, d, m in ((0.95, 1.05, 1.3, 1.6, 1.3, "slopsdark"), (-0.35, 0.5, 0.8, 1.7, 1.5, "slops"), (-1.0, -0.75, 0.38, 1.9, 1.4, "slime")):
        box("steel", (x, y, z / 2 + 0.1), (w, d, z), top=1.05)
        box(m, (x, y, z + 0.12), (w * 0.92, d * 0.9, 0.12))
        for s in (-1, 1):
            box("dark", (x + s * w * 0.51, y, z + 0.14), (0.1, d * 1.08, 0.16))
            box("dark", (x, y + s * d * 0.51, z + 0.14), (w * 1.08, 0.1, 0.16))
            for t in (-1, 1):
                box("rust", (x + s * w * 0.48, y + t * d * 0.5, z / 2 + 0.1), (0.12, 0.12, z + 0.1))
    path("slopsdark", [(0.34, 0.6, 1.44), (0.34, 0.3, 1.43), (0.3, 0.2, 0.92)], 0.12, 0.15)
    path("slops", [(-0.45, 0.0, 0.95), (-0.45, -0.38, 0.94), (-0.45, -0.46, 0.5)], 0.11, 0.15)
    box("side_color", (-1.0, -1.49, 0.3), (0.9, 0.05, 0.3))
    # A tipping hopper full of other people's rubbish.
    for x in (0.55, 1.55):
        limb("rust", (x, 1.85, 0.1), (x, 1.6, 2.5), 0.07)
    box("rust", (1.05, 1.5, 2.45), (1.1, 0.8, 0.7), rot=(0.55, 0, 0), top=1.3)
    heap("slopsdark", 1.05, 1.4, 2.6, 0.5, 4, 7, 0.16)
    limb("bone", (0.8, 1.2, 2.7), (0.55, 1.05, 3.05), 0.05)
    crate(1.25, 1.25, 2.65, 0.32, 0.4)
    ball("bark", (0.72, 1.0, 1.52), (0.2, 0.12, 0.1), sub=1)
    box("woodlight", (1.25, 0.8, 1.5), (0.5, 0.1, 0.08), rot=(0.1, 0.3, 0.6))
    # The seed: one lump of Ore on a hook, and more of it growing below.
    path("rust", [(-2.0, 0.5, 0.1), (-2.0, 0.5, 2.5), (-1.25, -0.5, 2.65)], 0.075)
    limb("dark", (-1.25, -0.5, 2.65), (-1.25, -0.5, 1.5), 0.018, n=4)
    ring("dark", (-1.25, -0.5, 1.48), 0.09, 0.02, (PI / 2, 0, 0), 8)
    ball("ore", (-1.25, -0.5, 1.22), (0.25, 0.22, 0.24), sub=1)
    ball("stone", (-1.15, -0.55, 1.12), 0.15, sub=1)
    for i, (x, y, r) in enumerate(((-1.45, -0.8, 0.2), (-0.8, -1.05, 0.24), (-0.55, -0.55, 0.17), (-1.2, -1.1, 0.14), (-1.65, -0.35, 0.13))):
        ball("ore", (x, y, 0.56), (r, r, r), rot=(i, i, 0), sub=1)
        ball("stone", (x + r * 0.7, y, 0.52), r * 0.7, sub=1)
    blob("slime", 0.95, -1.15, 0.36, 0.1)
    blob("slimeblue", 1.6, -0.6, 0.27, 0.1)
    blob("slimepink", 0.3, -1.75, 0.22, 0.1)
    ball("ore", (0.98, -1.1, 0.42), 0.13, sub=1)
    heap("ore", 1.75, 0.15, 0.1, 0.35, 8, 6, 0.12)


# --- Silkbound

def spider(body="violet", load=False):
    ball(body, (0, 0.35, 0.55), (0.34, 0.45, 0.33))
    ball("side_color", (0, 0.42, 0.72), (0.2, 0.28, 0.2), sub=1)
    ball("dark", (0, -0.15, 0.5), (0.22, 0.22, 0.19))
    for x, z in ((0.07, 0.56), (0.14, 0.6)):
        eyes("glow_violet", x, -0.33, z, 0.035)
    spider_legs("dark", 0.5, 0.85, 0.85, 0.045)


def cocoon_car(x, y, z):
    """A cable car: a silk hammock with crates in it, hanging under z."""
    ring("steel", (x, y, z), 0.1, 0.03, (PI / 2, 0, 0), 8)
    for s in (-1, 1):
        path("dark", [(x, y, z), (x + 0.42 * s, y, z - 0.45), (x + 0.45 * s, y, z - 0.85)], 0.035, n=5)
        for t in (-1, 1):
            limb("silk", (x + 0.43 * s, y, z - 0.45), (x + 0.4 * s, y + 0.28 * t, z - 0.85), 0.014, n=3)
    box("silk", (x, y, z - 0.98), (0.75, 0.48, 0.3), top=1.25)
    ring("dark", (x, y, z - 0.98), 0.4, 0.025, n=8)
    crate(x - 0.17, y, z - 0.92, 0.32)
    crate(x + 0.2, y + 0.03, z - 0.92, 0.27, 0.3, "woodlight")


@model(3.9)
def silkbound_cable_station():
    disc("stonedark", (0, 0.2, 0.08), 2.0, 0.16, 9)
    box("wood", (0, 0.1, 1.0), (2.7, 1.9, 0.14))
    for s in (-1, 1):
        for y in (-0.75, 0.95):
            path("dark", [(1.75 * s, y * 1.25, 0.1), (1.35 * s, y, 1.0), (1.2 * s, y * 0.95, 2.4), (0.55 * s, 0.1 + y * 0.3, 3.55)], 0.1, 0.05, n=5)
        for z in (0.45, 0.75):
            limb("silk", (1.6 * s, -0.95, z), (1.6 * s, 1.15, z), 0.016, n=3)
    for z in (0.4, 0.7):
        limb("silk", (-1.55, -0.92, z), (1.55, -0.92, z + 0.06), 0.016, n=3)
    # The great winding wheel, lying flat, with Silk rope around it.
    limb("dark", (0, 0.1, 1.05), (0, 0.1, 3.7), 0.09)
    ring("wood", (0, 0.1, 2.45), 0.95, 0.09, n=18)
    ring("silk", (0, 0.1, 2.45), 1.05, 0.05, n=18)
    for x, y, t in circle(6, 0.9):
        limb("woodlight", (0, 0.1, 2.45), (x, y + 0.1, 2.45), 0.04, n=5)
    cone("side_color", (0, 0.1, 2.5), 0.28, 0.2, 0.2, n=9)
    cone("violet", (0, 0.1, 3.45), 1.45, 0.12, 0.85, n=8)
    ring("dark", (0, 0.1, 3.04), 1.42, 0.05, n=8)
    shard("glow_violet", (0, 0.1, 4.0), 0.1, 0.42)
    a = cable("silk", (0.2, -0.95, 2.45), (-3.6, -1.15, 2.95), 0.3, 0.035)
    b = cable("silk", (0.2, 1.15, 2.45), (3.4, 0.9, 3.3), 0.3, 0.035)
    cocoon_car(a[4][0], a[4][1], a[4][2] - 0.08)
    cocoon_car(b[5][0], b[5][1], b[5][2] - 0.08)
    # Fresh rope and waiting Goods on the deck.
    for x, y in ((0.75, -0.45), (1.0, 0.15)):
        limb("silk", (x, y, 1.1), (x, y, 1.5), 0.2, n=10)
        for z in (1.09, 1.5):
            limb("wood", (x, y, z), (x, y, z + 0.05), 0.27, n=10)
    crate(-0.75, -0.35, 1.07, 0.4, 0.2)
    crate(-0.35, 0.5, 1.07, 0.36, -0.2, "woodlight")
    limb("wood", (0.28, -0.85, 1.05), (0.4, -1.75, 0.15), 0.04)
    limb("wood", (0.78, -0.85, 1.05), (0.9, -1.75, 0.15), 0.04)
    for i in range(5):
        k = i / 5 + 0.1
        limb("woodlight", (0.28 + 0.12 * k, -0.85 - 0.9 * k, 1.05 - 0.9 * k), (0.78 + 0.12 * k, -0.85 - 0.9 * k, 1.05 - 0.9 * k), 0.025, n=4)
    flag(-0.95, -0.9, 0.93, 0.5, 0.6)
    place(spider, (-0.75, -1.45, 0.16), 0.4, 0.7)


# --- Nine Courts

def pagoda(m, z, w, d, h, y=0.0, trim="gold"):
    """A roof with a hollow curve and lifted corners."""
    cone(m, (0, y, z + h * 0.2), w * 0.72, w * 0.47, h * 0.4, rot=(0, 0, PI / 4), n=4)
    cone(m, (0, y, z + h * 0.7), w * 0.45, w * 0.1, h * 0.62, rot=(0, 0, PI / 4), n=4)
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb(trim, (sx * w * 0.47, y + sy * w * 0.47, z + 0.02), (sx * w * 0.62, y + sy * w * 0.62, z + 0.28), 0.055, 0.02)


def sleeping_cat(fur="cat"):
    ball(fur, (0, 0, 0.17), (0.42, 0.3, 0.19))
    ball(fur, (-0.32, -0.16, 0.2), (0.17, 0.16, 0.15))
    for x in (-0.42, -0.24):
        cone(fur, (x, -0.15, 0.38), 0.06, 0, 0.14, n=4)
    path(fur, [(0.35, 0.05, 0.12), (0.4, -0.25, 0.08), (0.1, -0.36, 0.06)], 0.06, 0.04)
    ball("white", (-0.4, -0.29, 0.16), 0.06, sub=1)


@model(3.7)
def ninecourts_creamery():
    box("stone", (0, -0.15, 0.12), (3.7, 3.8, 0.24))
    box("stonelight", (0, 0.2, 0.27), (3.2, 2.7, 0.08))
    for x in (-1.25, 1.25):
        for y in (-0.85, 1.2):
            limb("lacquer", (x, y, 0.3), (x, y, 2.15), 0.1, n=8)
            box("gold", (x, y, 0.38), (0.28, 0.28, 0.14))
    for y in (-0.85, 1.2):
        box("lacquer", (0, y, 2.1), (2.8, 0.13, 0.16))
    box("wine", (0, 1.2, 1.2), (2.4, 0.08, 1.7))
    pagoda("roofblue", 2.15, 3.0, 3.0, 1.0, 0.2)
    pagoda("roofblue", 3.05, 1.35, 1.35, 0.65, 0.2)
    ball("gold", (0, 0.2, 3.85), 0.13, sub=1)
    # A big copper churn turned by a wheel, and Cream running into a saucer.
    for s in (-1, 1):
        limb("bark", (0.78 * s, 0.05, 0.3), (0.62 * s, 0.15, 1.35), 0.07)
        limb("bark", (0.78 * s, 0.6, 0.3), (0.62 * s, 0.3, 1.35), 0.07)
    limb("copper", (-0.55, 0.2, 1.25), (0.55, 0.2, 1.25), 0.52, n=12)
    for x in (-0.45, 0, 0.45):
        limb("gold", (x - 0.04, 0.2, 1.25), (x + 0.04, 0.2, 1.25), 0.55, n=12)
    ring("woodlight", (0.86, 0.2, 1.25), 0.42, 0.05, (0, PI / 2, 0), 12)
    limb("dark", (-0.7, 0.2, 1.25), (0.95, 0.2, 1.25), 0.05)
    limb("white", (-0.1, -0.28, 0.98), (-0.12, -0.55, 0.42), 0.055, 0.045)
    cone("white", (-0.12, -0.62, 0.38), 0.3, 0.46, 0.16, n=12)
    disc("paper", (-0.12, -0.62, 0.47), 0.4, 0.03, 12)
    for x, y in ((-1.5, -1.45), (-1.08, -1.62), (-1.55, -1.85)):
        limb("steel", (x, y, 0.24), (x, y, 0.66), 0.17, n=9)
        limb("steel", (x, y, 0.66), (x, y, 0.8), 0.15, 0.09, n=9)
        limb("gold", (x, y, 0.8), (x, y, 0.86), 0.12, n=9)
    flag(-0.95, -0.95, 2.05, 0.36, 0.75)
    flag(0.95, -0.95, 2.05, 0.36, 0.75)
    place(sleeping_cat, (-0.75, -0.72, 2.45), 0.2, 0.95)
    place(sleeping_cat, (1.2, 0.15, 0.31), -0.3, 0.7, "grey")
    place(lambda: cat("grey", "side_color", "dark", (0.36, -0.3, 0.85), (-0.36, -0.28, 0.8)), (0.75, -1.45, 0.24), 0.0, 0.8)


# --- Masquerade

def mask(m, x, y, z, k=1.0):
    ball(m, (x, y, z), (0.17 * k, 0.07 * k, 0.23 * k))
    for s in (-1, 1):
        ball("black", (x + 0.065 * k * s, y - 0.06 * k, z + 0.04 * k), (0.04 * k, 0.03 * k, 0.025 * k), sub=1)


@model(3.6)
def masquerade_false_front():
    def body():
        box("wood", (0, 0.65, 0.08), (3.3, 2.9, 0.16))
        # The painted front of an honest Smelter.
        box("brick", (0, -0.6, 1.2), (2.9, 0.09, 2.1))
        sheet("brick", (-1.45, -0.6, 2.25), (1.45, -0.6, 2.25), (0, -0.6, 2.95))
        limb("dark", (-1.55, -0.63, 2.22), (0, -0.63, 3.0), 0.06, n=4)
        limb("dark", (1.55, -0.63, 2.22), (0, -0.63, 3.0), 0.06, n=4)
        box("brick", (0.95, -0.55, 2.9), (0.45, 0.07, 1.3))
        box("dark", (0.95, -0.56, 3.55), (0.56, 0.08, 0.14))
        for x, z, r in ((1.0, 3.8, 0.2), (1.22, 4.02, 0.26), (1.55, 4.2, 0.3)):
            limb("white", (x, -0.57, z), (x, -0.52, z), r, n=9)
        limb("dark", (1.5, -0.45, 0.2), (1.5, -0.45, 4.1), 0.03, n=4)
        door(-0.67, 0.8, 1.3, "stonelight", z=0.16, inside="glow_amber")
        for x in (-0.95, 0.95):
            win(x, -0.67, 1.25, 0.42, 0.46)
            box("stonelight", (x, -0.68, 0.98), (0.6, 0.06, 0.08))
        for x in (-1.38, 1.38):
            for i in range(5):
                box("stone", (x, -0.66, 0.36 + i * 0.42), (0.24 if i % 2 else 0.16, 0.04, 0.2))
        box("side_color", (0, -0.7, 1.9), (1.4, 0.06, 0.28))
        # What is really behind it.
        for x in (-1.3, -0.4, 0.5, 1.3):
            limb("woodlight", (x, -0.52, 0.2), (x, -0.52, 2.15), 0.05, n=4)
            limb("woodlight", (x, -0.5, 1.95), (x, 0.95, 0.2), 0.045, n=4)
            ball("canvas", (x, 0.95, 0.27), (0.23, 0.16, 0.12), sub=1)
        limb("woodlight", (-1.4, -0.5, 1.5), (1.4, -0.5, 1.5), 0.045, n=4)
        limb("wood", (-1.35, 0.35, 0.2), (-1.35, 0.35, 1.7), 0.04)
        limb("wood", (-1.35, 1.8, 0.2), (-1.35, 1.8, 1.7), 0.04)
        limb("wood", (-1.35, 0.25, 1.65), (-1.35, 1.9, 1.65), 0.04)
        for i, m in enumerate(("white", "orange", "purple", "gold", "red")):
            y = 0.45 + i * 0.32
            limb("dark", (-1.35, y, 1.65), (-1.42, y, 1.4), 0.012, n=3)
            before = set(bpy.data.objects)
            mask(m, 0, 0, 0)
            for o in set(bpy.data.objects) - before:
                l = o.location.copy()
                o.location = (-1.42 + l.y, y - l.x, 1.18 + l.z)
                o.rotation_euler.z -= PI / 2
        prism("wine", (0.45, 1.35, 1.2), 1.7, 1.4, 0.75)
        box("canvas", (0.45, 1.35, 0.68), (1.5, 1.3, 1.05))
        limb("wood", (-0.55, 1.75, 0.2), (-0.55, 1.75, 1.0), 0.05)
        cone("copper", (-0.55, 1.75, 0.5), 0.2, 0.24, 0.5, n=8)
        ball("white", (-0.55, 1.75, 1.05), 0.17, sub=1)
        ball("white", (-0.5, 1.75, 1.35), 0.13, sub=1)
    place(body, (0, 0, 0), 0.5)
    # Two spare disguises: a flat rock and a flat tree on a stand.
    def tree():
        box("bark", (0, 0, 0.55), (0.18, 0.05, 1.0))
        for z, w in ((1.0, 0.9), (1.4, 0.7), (1.75, 0.45)):
            sheet("leafdark", (-w / 2, 0, z), (w / 2, 0, z), (0, 0, z + 0.6))
        limb("woodlight", (0, 0.05, 1.0), (0.05, 0.6, 0.05), 0.035, n=4)
        box("woodlight", (0, 0.25, 0.05), (0.5, 0.8, 0.08))
    place(tree, (-2.45, 1.0, 0), -0.4, 1.15)
    def stagehand():
        small("black", "wine", "dark", (0.42, -0.25, 0.75), (-0.42, -0.3, 0.8), head=0.24)
        mask("white", 0, -0.24, 1.2, 1.1)
        tophat("black", "side_color", 1.4, 0.17)
    place(stagehand, (-1.25, -1.35, 0), -0.15, 0.85)
    crate(-1.95, -1.0, 0, 0.42, 0.3)
    mask("gold", -1.95, -1.12, 0.6, 0.9)


# --- Ratline Union

def rails(length):
    n = int(length / 0.42)
    for i in range(n):
        box("bark", (-length / 2 + 0.2 + i * length / n, 0, 0.04), (0.17, 1.05, 0.08))
    for y in (-0.32, 0.32):
        box("steel", (0, y, 0.12), (length, 0.06, 0.09))


def wheels(xs, r=0.19):
    for x in xs:
        for y in (-0.33, 0.33):
            limb("red", (x, y - 0.03, r + 0.15), (x, y + 0.03, r + 0.15), r, n=11)
            limb("dark", (x, y - 0.05, r + 0.15), (x, y + 0.05, r + 0.15), r * 0.3, n=6)


def engine(smoke=True):
    """Runs toward -X."""
    box("dark", (0, 0, 0.45), (2.0, 0.62, 0.14))
    limb("teal", (-0.95, 0, 0.8), (0.35, 0, 0.8), 0.3, n=10)
    for x in (-0.95, -0.5, -0.05):
        limb("gold", (x - 0.03, 0, 0.8), (x + 0.03, 0, 0.8), 0.315, n=10)
    limb("dark", (-0.99, 0, 0.8), (-1.02, 0, 0.8), 0.24, n=10)
    box("side_color", (0.62, 0, 0.98), (0.66, 0.64, 0.95))
    box("dark", (0.62, 0, 1.5), (0.84, 0.8, 0.09))
    box("glow_amber", (0.62, -0.33, 1.2), (0.32, 0.03, 0.28))
    box("glow_amber", (0.28, 0, 1.22), (0.03, 0.36, 0.22))
    cone("dark", (-0.7, 0, 1.28), 0.08, 0.17, 0.45, n=8)
    ball("gold", (-0.15, 0, 1.12), 0.13, sub=1)
    ball("glow_amber", (-1.05, 0, 1.12), 0.09, sub=1)
    cone("rust", (-1.12, 0, 0.29), 0.36, 0.2, 0.26, rot=(0, 0, PI / 4), n=4)
    wheels((-0.72, -0.2, 0.35, 0.8))
    limb("steel", (-0.72, -0.4, 0.3), (0.35, -0.4, 0.3), 0.035, n=4)
    if smoke:
        for x, z, r in ((-0.66, 1.68, 0.17), (-0.48, 1.95, 0.24), (-0.18, 2.25, 0.3), (0.25, 2.5, 0.34)):
            ball("white", (x, 0, z), (r * 1.15, r, r * 0.85), sub=1)


def wagon(load="coal"):
    box("dark", (0, 0, 0.45), (1.3, 0.6, 0.1))
    wheels((-0.4, 0.4), 0.17)
    limb("dark", (0.6, 0, 0.42), (0.85, 0, 0.42), 0.04)
    if load == "crates":
        box("wood", (0, 0, 0.53), (1.35, 0.72, 0.07))
        crate(-0.4, 0, 0.56, 0.44, 0.1)
        crate(0.1, 0.05, 0.56, 0.4, -0.1, "woodlight")
        crate(0.48, -0.05, 0.56, 0.3)
        crate(-0.15, 0, 0.99, 0.34, 0.3)
    elif load == "logs":
        for y, z in ((-0.2, 0.62), (0.02, 0.62), (0.23, 0.62), (-0.1, 0.82), (0.12, 0.82)):
            limb("bark", (-0.68, y, z), (0.62, y, z), 0.11, n=7)
            limb("woodlight", (-0.7, y, z), (-0.68, y, z), 0.09, n=7)
        for x in (-0.4, 0.4):
            for y in (-0.36, 0.36):
                limb("steel", (x, y, 0.5), (x, y, 0.95), 0.03, n=4)
    else:
        box("side_color" if load == "rats" else "rust", (0, 0, 0.72), (1.3, 0.7, 0.45), top=1.08)
        if load == "rats":
            for x in (-0.35, 0.05, 0.42):
                place(figure_rat, (x, 0, 0.42), -PI / 2 + x, 0.5)
        else:
            heap(load, 0, 0, 0.88, 0.38, 5, 9, 0.12)


def figure_rat(top="brown", cap=True, left=(0.42, -0.3, 1.05), right=(-0.42, -0.3, 1.05), carry=None):
    rat(top, "dark", left, right)
    if cap:
        cone("side_color", (0, -0.03, 1.86), 0.2, 0.17, 0.1, n=8)
    if carry:
        crate(0, -0.42, 0.95, 0.42, 0.0)


def crane(reach=1.7, load=True):
    """A yard crane on a pillar. The jib points to -Y."""
    cone("stonedark", (0, 0, 0.2), 0.42, 0.32, 0.4, n=8)
    limb("rust", (0, 0, 0.4), (0, 0, 2.6), 0.12, 0.1, n=8)
    limb("rust", (0, 0.55, 2.35), (0, -reach, 2.75), 0.08, n=4)
    limb("rust", (0, 0, 1.4), (0, -reach * 0.6, 2.6), 0.055, n=4)
    limb("dark", (0, 0, 3.1), (0, -reach, 2.78), 0.02, n=4)
    limb("dark", (0, 0, 3.1), (0, 0.55, 2.35), 0.02, n=4)
    limb("rust", (0, 0, 2.6), (0, 0, 3.12), 0.06)
    box("dark", (0, 0.6, 2.3), (0.45, 0.4, 0.4))
    limb("dark", (-0.08, -reach, 2.72), (0.08, -reach, 2.72), 0.13, n=10)
    if load:
        limb("dark", (0, -reach, 2.7), (0, -reach, 1.95), 0.018, n=4)
        for s in (-1, 1):
            limb("dark", (0, -reach, 1.95), (0.2 * s, -reach, 1.67), 0.014, n=3)
        crate(0, -reach, 1.22, 0.44, 0.2)


def goods_shed(w=3.4):
    box("brick", (0, 0.7, 1.05), (w, 1.4, 1.8))
    box("stonelight", (0, 0.7, 0.2), (w + 0.1, 1.5, 0.3))
    k = 3
    for i in range(k):
        prism("dark", (-w / 2 + w / k * (i + 0.5), 0.7, 1.95), w / k, 1.5, 0.55)
        win(-w / 2 + w / k * (i + 0.5), -0.06, 2.12, 0.3, 0.2)
    box("wood", (-w * 0.24, -0.03, 0.85), (1.1, 0.06, 1.3))
    box("black", (w * 0.2, -0.02, 0.85), (1.1, 0.05, 1.3))
    box("wood", (w * 0.2 + 0.75, -0.06, 0.88), (0.6, 0.06, 1.35))
    for x in (-w * 0.24 - 0.27, -w * 0.24 + 0.27):
        limb("bark", (x - 0.24, -0.08, 0.3), (x + 0.24, -0.08, 1.4), 0.03, n=4)
    box("side_color", (0, -0.45, 1.72), (w, 0.95, 0.09), rot=(0.25, 0, 0))
    for x in (-w * 0.46, 0.05, w * 0.46):
        limb("dark", (x, -0.8, 0.25), (x, -0.8, 1.62), 0.045)
    limb("brick", (w * 0.36, 1.1, 1.9), (w * 0.36, 1.1, 3.25), 0.2, 0.16, n=8)
    ring("stonelight", (w * 0.36, 1.1, 3.2), 0.17, 0.05, n=8)


def yard_clock(h=2.6):
    limb("dark", (0, 0, 0), (0, 0, h), 0.07, 0.05)
    limb("gold", (0, -0.1, h + 0.25), (0, 0.1, h + 0.25), 0.36, n=14)
    limb("white", (0, -0.13, h + 0.25), (0, 0.13, h + 0.25), 0.3, n=14)
    limb("black", (0, -0.15, h + 0.25), (0, -0.15, h + 0.48), 0.022, n=4)
    limb("black", (0, -0.15, h + 0.25), (0.14, -0.15, h + 0.25), 0.022, n=4)


@model(3.6)
def ratline_goods_yard():
    box("stonedark", (0, 0.35, 0.06), (5.0, 4.3, 0.12))
    box("stone", (0, 1.0, 0.22), (4.8, 1.5, 0.3))
    place(goods_shed, (0.35, 1.25, 0.12), 0, 1.0)
    place(rails, (0, -0.55, 0.12), 0, 1.0, 5.0)
    place(wagon, (-1.35, -0.55, 0.13), 0, 1.0, "crates")
    place(wagon, (0.45, -0.55, 0.13), 0, 1.0, "coal")
    place(crane, (-1.95, 0.75, 0.12), 0.45, 1.05, 1.35)
    place(yard_clock, (2.15, 0.45, 0.35), -0.35, 0.95, 2.3)
    crate(-0.45, 0.6, 0.37, 0.42, 0.2)
    crate(-0.95, 0.75, 0.37, 0.36, -0.2, "woodlight")
    barrel(1.35, 0.55, 0.37)
    barrel(1.72, 0.7, 0.37)
    heap("coal", 1.75, -1.35, 0.1, 0.42, 3, 9, 0.13)
    place(figure_rat, (0.3, 0.55, 0.37), 0.1, 0.62, "navy", True, (0.4, -0.35, 1.5), (-0.4, -0.2, 0.9))
    place(figure_rat, (-0.35, -1.45, 0.12), 0.5, 0.62, "brown", True, (0.3, -0.35, 1.05), (-0.3, -0.35, 1.05), True)


# --- Tempestari

def jar(x, y, z, k=1.0, on=True):
    limb("gold", (x, y, z), (x, y, z + 0.12 * k), 0.36 * k, n=10)
    limb("glass", (x, y, z + 0.12 * k), (x, y, z + 0.95 * k), 0.33 * k, n=10)
    ball("glass", (x, y, z + 0.95 * k), (0.33 * k, 0.33 * k, 0.2 * k))
    limb("gold", (x, y, z + 1.05 * k), (x, y, z + 1.25 * k), 0.13 * k, 0.17 * k, n=8)
    if on:
        path("glow_blue", [(x, y, z + 1.1 * k), (x + 0.12 * k, y, z + 0.8 * k), (x - 0.1 * k, y, z + 0.6 * k), (x + 0.06 * k, y, z + 0.38 * k), (x, y, z + 0.14 * k)], 0.035 * k, n=4)
        ball("glow_blue", (x, y, z + 0.6 * k), 0.13 * k, sub=1)


@model(4.4)
def tempestari_bottling_works():
    disc("stone", (0, 0.2, 0.1), 2.3, 0.2, 10)
    disc("stonelight", (0, 0.2, 0.24), 2.0, 0.1, 10)
    box("storm", (0, 0.75, 0.6), (3.0, 0.9, 0.7), top=0.95)
    for x in (-1.0, 0, 1.0):
        jar(x, 0.7, 0.95, 1.05)
        path("gold", [(x, 0.7, 2.2), (x, 0.7, 2.45), (x * 0.4, 0.75, 2.62)], 0.05)
    # The funnel that catches the bolt.
    cone("gold", (0, 0.75, 2.95), 0.22, 0.85, 0.6, n=12)
    ring("side_color", (0, 0.75, 3.24), 0.86, 0.07, n=14)
    for x, y, t in circle(4, 0.8, PI / 4):
        limb("gold", (x, 0.75 + y, 3.2), (x * 1.15, 0.75 + y * 1.15, 3.65), 0.035, 0.015)
    path("glow_amber", [(0.0, 0.75, 2.95), (0.16, 0.75, 3.3), (-0.08, 0.75, 3.5), (0.12, 0.75, 3.95)], 0.05, n=4)
    for x, y, z, r in ((0, 0.75, 4.3, 0.62), (0.7, 0.8, 4.2, 0.48), (-0.72, 0.75, 4.2, 0.5), (0.25, 0.95, 4.55, 0.48), (-0.32, 0.6, 4.52, 0.44), (1.15, 0.8, 4.12, 0.3)):
        ball("storm", (x, y, z), (r, r * 0.85, r * 0.68))
    # The filling bench: a tap, small bottles, and the crate that has to leave today.
    box("stonelight", (0, -0.35, 0.5), (2.3, 0.6, 0.12))
    for x in (-1.0, 1.0):
        box("stone", (x, -0.35, 0.36), (0.2, 0.5, 0.3))
    path("gold", [(-0.35, 0.35, 0.75), (-0.35, 0.05, 1.05), (-0.35, -0.3, 1.05), (-0.35, -0.3, 0.92)], 0.05)
    jar(-0.35, -0.35, 0.56, 0.26)
    for x in (-0.85, 0.05, 0.35, 0.65):
        jar(x, -0.35, 0.56, 0.3, x != 0.65)
    box("wood", (1.35, -1.05, 0.38), (0.85, 0.55, 0.2))
    for x in (1.13, 1.38, 1.6):
        jar(x, -1.05, 0.42, 0.28)
    flag(-1.35, 0.25, 0.92, 0.45, 0.6)
    place(lambda: djinn("stormlight", "side_color", (0.5, -0.4, 1.25), (-0.45, -0.35, 1.2)), (-1.25, -1.05, 0.25), 0.55, 0.68)
    ball("cloud", (1.9, 0.1, 0.35), (0.4, 0.3, 0.22))
    ball("cloud", (-1.95, 0.55, 0.32), (0.36, 0.3, 0.2))


# --- Athenaeum

def book(m, x, y, z, w, d, h, r=0.0):
    def one():
        box(m, (0, 0, h * 0.06), (w, d, h * 0.12))
        box(m, (0, 0, h * 0.94), (w, d, h * 0.12))
        box("paper", (0.03, 0, h / 2), (w * 0.93, d * 0.93, h * 0.8))
        box(m, (-w / 2, 0, h / 2), (0.08, d, h))
        for s in (-0.3, 0.3):
            box("gold", (-w / 2 - 0.02, d * s, h / 2), (0.08, 0.07, h * 1.02))
    place(one, (x, y, z), r)


@model(3.7)
def athenaeum_copying_house():
    disc("stone", (0, 0.2, 0.06), 2.35, 0.12, 11)
    book("wine", 0, 0.5, 0.12, 2.7, 1.9, 0.4, 0.03)
    book("navy", 0.05, 0.5, 0.52, 2.4, 1.7, 0.34, -0.04)
    # A screw press as tall as a house.
    for s in (-1, 1):
        box("wood", (0.98 * s, 0.5, 1.95), (0.24, 0.34, 2.2))
        box("bark", (0.98 * s, 0.5, 0.95), (0.36, 0.6, 0.2))
    box("wood", (0, 0.5, 3.0), (2.5, 0.42, 0.34))
    box("bark", (0, 0.5, 3.2), (2.7, 0.5, 0.1))
    limb("steel", (0, 0.5, 1.85), (0, 0.5, 3.45), 0.13, n=8)
    for i in range(6):
        ring("dark", (0, 0.5, 2.05 + i * 0.13), 0.135, 0.02, n=8)
    limb("woodlight", (-0.75, 0.2, 2.42), (0.75, 0.8, 2.42), 0.045)
    for s in (-1, 1):
        ball("gold", (0.75 * s, 0.5 + 0.3 * s, 2.42), 0.08, sub=1)
    box("side_color", (0, 0.5, 1.75), (1.55, 1.15, 0.2), top=0.9)
    box("woodlight", (0, 0.4, 1.0), (1.6, 1.5, 0.14))
    for i in range(3):
        sheet("paper", (-0.6, -0.25, 1.09 + i * 0.03), (0.6, -0.25, 1.09 + i * 0.03), (0.6, 0.95, 1.09 + i * 0.03), (-0.6, 0.95, 1.09 + i * 0.03))
    for i in range(4):
        box("dark", (0, -0.05 + i * 0.1 - 0.13, 1.17), (0.8, 0.025, 0.012))
    # The page comes out at the front.
    sheet("paper", (-0.5, -0.36, 1.08), (0.5, -0.36, 1.08), (0.5, -0.85, 0.85), (-0.5, -0.85, 0.85))
    sheet("paper", (-0.5, -0.85, 0.85), (0.5, -0.85, 0.85), (0.5, -1.1, 0.35), (-0.5, -1.1, 0.35))
    for i, w in enumerate((0.6, 0.7, 0.5)):
        z = 0.76 - i * 0.14
        y = -0.91 - i * 0.07
        box("navy", (-0.05, y, z), (w, 0.02, 0.035), rot=(-0.45, 0, 0))
    # Washing line of finished copies.
    limb("wood", (-2.0, 0.55, 0.1), (-2.0, 0.55, 2.3), 0.05)
    c = cable("dark", (-1.05, 0.4, 2.3), (-2.0, 0.55, 2.25), 0.08, 0.012, 4)
    for i in (1, 2, 3):
        x, y, z = c[i]
        sheet("paper", (x - 0.1, y, z), (x + 0.1, y - 0.02, z), (x + 0.1, y - 0.06, z - 0.42), (x - 0.1, y - 0.04, z - 0.42))
    cone("dark", (1.55, -0.65, 0.35), 0.35, 0.28, 0.48, n=8)
    cone("steel", (1.55, -0.65, 0.62), 0.2, 0.24, 0.1, n=8)
    path("white", [(1.52, -0.65, 0.6), (1.65, -0.55, 1.4), (1.95, -0.45, 2.2)], 0.035, 0.025)
    for i in range(6):
        k = i / 6
        for s in (-1, 1):
            limb("silk", (1.68 + 0.27 * k, -0.53 + 0.08 * k, 1.5 + 0.7 * k), (1.68 + 0.27 * k + 0.2 * s, -0.53, 1.72 + 0.72 * k), 0.05, 0.015, n=4)
    book("teal", -1.6, -0.5, 0.12, 0.65, 0.5, 0.16, 0.3)
    book("wine", -1.58, -0.5, 0.28, 0.6, 0.46, 0.14, 0.1)
    def scribe():
        owl()
        box("dark", (0, -0.02, 1.52), (0.62, 0.62, 0.05), rot=(0, 0, PI / 4))
        limb("white", (0.42, -0.35, 0.55), (0.55, -0.45, 1.15), 0.02, 0.06, n=4)
        sheet("side_color", (-0.15, -0.38, 0.95), (0.15, -0.38, 0.95), (0.1, -0.42, 0.5), (-0.1, -0.42, 0.5))
    place(scribe, (-0.95, -1.3, 0.1), 0.35, 0.72)
    ball("glow_amber", (0.98, 0.28, 2.65), 0.11, sub=1)


# --- Nullborn

@model(4.2)
def nullborn_gullet():
    disc("stonedark", (0, 0.2, 0.05), 2.3, 0.1, 11)
    disc("violet", (0, 0.2, 0.12), 1.75, 0.06, 13)
    for i in range(7):
        t = i * 2 * PI / 7 + 0.35
        def at(r, z):
            return (r * C(t), 0.2 + r * SN(t), z)
        path("voidskin", [at(1.75, 0.05), at(1.15, 0.9), at(1.05, 1.6), at(1.6, 2.5), at(1.75, 3.1)], 0.19, 0.04, n=5)
        shard("black", at(1.3, 0.65), 0.17, 1.0, (-0.5 * SN(t), 0.5 * C(t), 0))
        if i % 2:
            shard("side_color", at(1.62, 2.35), 0.1, 0.6, (0.4 * SN(t), -0.4 * C(t), 0))
    cone("voidskin", (0, 0.2, 1.75), 0.5, 1.3, 1.0, n=11)
    cone("black", (0, 0.2, 2.27), 1.24, 1.24, 0.05, n=11)
    ring("glow_violet", (0, 0.2, 2.3), 1.22, 0.05, n=22)
    ring("glow_violet", (0, 0.2, 2.31), 0.75, 0.025, n=18)
    ring("glow_violet", (0, 0.2, 2.31), 0.35, 0.02, n=14)
    # A Deposit going down in pieces: turf and tree, ore, half a cart.
    cone("earth", (-0.2, 0.3, 3.25), 0.1, 0.6, 0.45, rot=(0.15, 0.2, 0), n=7)
    cone("moss", (-0.23, 0.3, 3.5), 0.61, 0.56, 0.08, rot=(0.15, 0.2, 0), n=7)
    limb("bark", (-0.3, 0.35, 3.5), (-0.4, 0.4, 4.0), 0.07)
    for z, r in ((3.95, 0.33), (4.25, 0.22)):
        cone("leafdark", (-0.42 - (z - 3.95) * 0.15, 0.4, z + 0.05), r, 0.02, 0.5, rot=(0.1, -0.15, 0), n=7)
    for x, y, z, r in ((0.7, -0.15, 2.75, 0.22), (0.95, 0.35, 3.3, 0.16), (0.2, -0.5, 2.6, 0.14), (-0.75, -0.3, 2.62, 0.13)):
        ball("ore", (x, y, z), r, rot=(x, y, z), sub=1)
        ball("stone", (x + r * 0.8, y, z - r * 0.5), r * 0.75, sub=1)
    crate(0.55, 0.45, 3.65, 0.3, 0.7)
    limb("woodlight", (-0.95, 0.0, 2.95), (-0.6, -0.3, 3.15), 0.07)
    # Void drips out below and is kept in black cups.
    limb("glow_violet", (0, 0.2, 1.25), (0, 0.2, 0.2), 0.09, 0.05)
    ball("glow_violet", (0, 0.2, 0.25), (0.35, 0.35, 0.1), sub=1)
    for x, y in ((-1.15, -1.35), (-0.7, -1.6), (1.2, -1.25)):
        cone("voidskin", (x, y, 0.22), 0.16, 0.23, 0.36, n=7)
        shard("glow_violet", (x, y, 0.55), 0.11, 0.4)
    def nobody():
        cone("black", (0, 0, 0.45), 0.36, 0.17, 0.9, n=8)
        ball("black", (0, 0, 1.1), 0.27)
        eyes("glow_violet", 0.1, -0.25, 1.13, 0.05)
        cone("side_color", (0, 0, 0.85), 0.25, 0.17, 0.12, n=8)
        path("black", [(-0.2, 0, 0.75), (-0.45, -0.3, 0.95)], 0.06)
        shard("glow_violet", (-0.47, -0.33, 1.15), 0.08, 0.3)
    place(nobody, (0.35, -1.75, 0.0), 0.2, 0.75)


# --- Larderfolk

def pie(x, y, z, r=0.2, m="thatch"):
    cone("claydark", (x, y, z + 0.05), r * 0.8, r, 0.1, n=10)
    ball(m, (x, y, z + 0.1), (r * 0.95, r * 0.95, r * 0.42))


def bench_halfling(body="moss", hair="brown"):
    halfling(body, "bark", (0.32, -0.42, 0.85), (-0.32, -0.42, 0.8), hair=hair)


@model(3.4)
def larderfolk_long_table():
    disc("moss", (0, 0.3, 0.05), 3.1, 0.1, 13)
    # The oven hill behind.
    ball("moss", (1.35, 1.6, 0), (1.35, 1.05, 1.5))
    limb("brick", (1.1, 0.75, 0.62), (1.05, 0.58, 0.62), 0.5, n=11)
    limb("black", (1.05, 0.6, 0.6), (1.04, 0.54, 0.6), 0.37, n=11)
    ball("glow_amber", (1.05, 0.58, 0.42), (0.27, 0.08, 0.14), sub=1)
    cone("stone", (1.7, 1.7, 1.85), 0.2, 0.16, 1.1, n=8)
    for x, z, r in ((1.75, 2.6, 0.17), (1.92, 2.88, 0.22)):
        ball("white", (x, 1.7, z), r, sub=1)
    # An open roof of thatch over the seat of honour, and the table out in front of it.
    for x in (-2.0, -0.1):
        for y in (0.75, 1.95):
            limb("wood", (x, y, 0.05), (x, y, 1.85), 0.08)
    prism("thatch", (-1.05, 1.35, 1.8), 1.9, 2.7, 0.95, PI / 2)
    prism("thatch", (-1.05, 1.35, 2.15), 1.0, 2.8, 0.72, PI / 2)
    for x in (-1.7, -1.05, -0.4):
        limb("dark", (x, 0.55, 1.88), (x, 0.55, 1.62), 0.012, n=3)
        ball("orange" if x > -1 else "wood", (x, 0.55, 1.5), (0.08, 0.08, 0.15), sub=1)
    box("wood", (-0.2, -0.55, 0.72), (4.4, 0.95, 0.1))
    box("side_color", (-0.2, -0.55, 0.78), (4.42, 0.5, 0.03))
    for s in (-1, 1):
        box("side_color", (-0.2 + 2.21 * s, -0.55, 0.62), (0.03, 0.5, 0.33))
    for x in (-2.1, -0.2, 1.7):
        limb("bark", (x, -0.85, 0.08), (x, -0.3, 0.7), 0.055)
        limb("bark", (x, -0.3, 0.08), (x, -0.85, 0.7), 0.055)
    for y in (-1.35, 0.2):
        box("woodlight", (-0.2, y, 0.4), (4.0, 0.3, 0.07))
        for x in (-1.9, 0, 1.6):
            box("bark", (x, y, 0.22), (0.1, 0.24, 0.32))
    # Seven dishes. Someone counted.
    pie(-1.85, -0.55, 0.8, 0.26)
    pie(-0.7, -0.7, 0.8, 0.2, "orange")
    cone("dark", (-0.15, -0.5, 0.98), 0.22, 0.32, 0.34, n=10)
    disc("orange", (-0.15, -0.5, 1.12), 0.27, 0.04, 10)
    ball("copper", (0.65, -0.6, 0.95), (0.33, 0.2, 0.17))
    for s in (-1, 1):
        limb("copper", (0.65 + 0.2 * s, -0.75, 0.9), (0.65 + 0.33 * s, -0.8, 1.05), 0.05, 0.03)
    for i in range(3):
        disc("thatch", (1.25, -0.5, 0.83 + i * 0.09), 0.22 - i * 0.05, 0.08, 10)
    ball("red", (1.25, -0.5, 1.08), 0.05, sub=1)
    for x, m in ((-1.3, "leaf"), (-1.17, "red"), (-1.24, "orange")):
        ball(m, (x, -0.45 + (x + 1.2), 0.88), 0.09, sub=1)
    for x, y in ((-1.5, -0.85), (0.2, -0.85), (1.6, -0.75), (-0.45, -0.3)):
        cone("wood", (x, y, 0.88), 0.055, 0.065, 0.14, n=7)
    place(bench_halfling, (-0.95, 0.35, 0.1), 0.0, 0.8, "wine")
    place(bench_halfling, (0.35, 0.35, 0.1), 0.15, 0.8, "teal", "orange")
    place(bench_halfling, (-1.3, -1.45, 0.1), PI - 0.2, 0.8, "canvas", "thatch")
    barrel(-2.55, 0.45, 0.05, 0.27, 0.65)
    barrel(-2.65, -0.15, 0.05, 0.23, 0.55)
    # The dinner bell.
    path("wood", [(2.35, -0.6, 0.05), (2.35, -0.6, 1.7), (1.95, -0.6, 1.8)], 0.05)
    cone("gold", (1.97, -0.6, 1.55), 0.17, 0.07, 0.24, n=9)


# --- Thistledown

def ears(x, y, z, k=1.0, turn=0.0, fur="rabbit"):
    """The top of a rabbit looking out of something."""
    def one():
        ball(fur, (0, 0, 0), (0.24, 0.23, 0.22))
        path(fur, [(0.09, 0.03, 0.15), (0.14, 0.06, 0.4), (0.18, 0.1, 0.62)], 0.075, 0.04, mir=True)
        eyes("black", 0.1, -0.21, 0.05, 0.035)
        ball("pink", (0, -0.24, -0.02), 0.03, sub=1)
    place(one, (x, y, z), turn, k)


def spade(x, y, z):
    limb("woodlight", (x, y, z), (x, y + 0.08, z + 0.75), 0.025, n=5)
    box("steel", (x, y - 0.02, z - 0.02), (0.18, 0.03, 0.26), top=1.15)


def worker_rabbit(body="moss"):
    rabbit("rabbit", body, "bark", (0.32, -0.25, 0.75), (-0.36, -0.2, 0.85))
    limb("woodlight", (-0.38, -0.22, 0.2), (-0.36, -0.2, 1.35), 0.03, n=5)
    box("steel", (-0.36, -0.2, 1.45), (0.2, 0.03, 0.28), top=0.8)


@model(3.3)
def thistledown_hiring_burrow():
    disc("grass", (0, 0.2, 0.05), 2.75, 0.1, 13)
    ball("moss", (0.2, 0.9, 0), (2.0, 1.5, 2.1))
    ball("grass", (-1.45, 0.75, 0), (1.05, 1.0, 1.15))
    ball("moss", (1.75, 0.6, 0), (0.85, 0.85, 0.95))
    # A shop hatch with a counter in the side of the hill.
    box("bark", (0.15, -0.5, 0.95), (2.0, 0.5, 1.45), top=0.93)
    box("black", (0.15, -0.77, 1.1), (1.55, 0.05, 0.8))
    box("woodlight", (0.15, -0.95, 0.68), (1.95, 0.5, 0.1))
    box("wood", (0.15, -0.88, 0.38), (1.75, 0.3, 0.55))
    box("side_color", (0.15, -1.0, 1.72), (2.1, 0.75, 0.07), rot=(0.4, 0, 0))
    for x in (-0.78, 1.08):
        limb("wood", (x, -1.12, 0.68), (x, -1.18, 1.55), 0.035)
    ears(-0.2, -0.85, 0.95, 0.85, 0.2)
    limb("gold", (0.65, -0.95, 0.74), (0.65, -0.95, 0.8), 0.11, n=9)
    ball("gold", (0.65, -0.95, 0.83), 0.085, sub=1)
    # The board: one row of pegs per rabbit out on loan.
    for x in (1.42, 2.28):
        limb("wood", (x, -0.85, 0.05), (x, -0.85, 1.65), 0.05)
    box("wood", (1.85, -0.88, 1.2), (1.0, 0.07, 0.75))
    for i in range(3):
        for j in range(4):
            box("paper" if (i * 4 + j) % 5 else "red", (1.5 + j * 0.23, -0.94, 1.42 - i * 0.22), (0.15, 0.02, 0.16), rot=(0, 0.06 * ((i + j) % 3 - 1), 0))
    for i in range(4):
        spade(1.35 + i * 0.26, -1.3 - 0.03 * i, 0.22)
    limb("wood", (1.2, -1.22, 0.62), (2.3, -1.3, 0.62), 0.03)
    # Holes everywhere, most of them occupied.
    for x, y, z, r in ((-1.5, -0.2, 0.55, 0.3), (0.95, -0.25, 1.62, 0.22), (-0.45, -0.1, 1.72, 0.2), (0.3, 0.2, 2.03, 0.18)):
        limb("bark", (x, y + 0.2, z), (x, y - 0.03, z), r * 1.2, n=11)
        limb("black", (x, y, z), (x, y - 0.05, z), r * 0.95, n=11)
    ears(-1.52, -0.32, 0.45, 0.8, 0.1, "furlight")
    ears(0.95, -0.32, 1.55, 0.62, -0.1)
    ears(-0.45, -0.2, 1.65, 0.58, 0.2, "white")
    # Clover: the wages.
    for x, y, z in ((-2.05, -0.7, 0.1), (-1.5, -0.95, 0.1), (-1.8, -0.8, 0.45)):
        box("leaf", (x, y, z + 0.17), (0.55, 0.4, 0.34), rot=(0, 0, 0.15))
        for s in (-0.13, 0.13):
            box("thatch", (x + s, y, z + 0.17), (0.04, 0.42, 0.36), rot=(0, 0, 0.15))
    limb("wood", (-0.05, 1.0, 1.9), (-0.05, 1.0, 3.3), 0.04)
    for a in range(4):
        t = a * PI / 2 + PI / 4
        limb("leaf", (-0.05 + 0.17 * C(t), 0.96, 3.3 + 0.17 * SN(t)), (-0.05 + 0.17 * C(t), 1.0, 3.3 + 0.17 * SN(t)), 0.16, n=8)
    ball("leafdark", (-0.05, 0.95, 3.3), 0.07, sub=1)
    place(worker_rabbit, (-0.55, -1.75, 0.08), PI - 0.45, 0.75, "wine")
    place(worker_rabbit, (0.35, -1.95, 0.08), PI - 0.2, 0.68, "teal")
    place(worker_rabbit, (-1.35, -1.85, 0.08), PI - 0.9, 0.62, "canvas")


# --- Diorama

def pine(k=1.0):
    limb("bark", (0, 0, 0), (0, 0, 0.8), 0.1, 0.07)
    for z, r in ((0.95, 0.6), (1.45, 0.46), (1.9, 0.3)):
        cone("leafdark", (0, 0, z), r, 0.04, 0.8, n=8)


def halt():
    box("stone", (0, 0, 0.14), (3.4, 1.1, 0.28))
    box("wood", (0, 0.3, 0.85), (1.9, 0.5, 1.15))
    box("side_color", (0, 0.1, 1.6), (2.7, 1.35, 0.14), rot=(0.14, 0, 0))
    for x in (-1.2, 1.2):
        limb("bark", (x, -0.4, 0.25), (x, -0.4, 1.5), 0.05)
    for x in (-0.5, 0.5):
        win(x, 0.03, 0.95, 0.34, 0.4)
    box("wood", (0, 0.0, 0.48), (1.5, 0.25, 0.06))


def signal(up=True):
    limb("dark", (0, 0, 0), (0, 0, 2.7), 0.06)
    box("red", (0.32, -0.04, 2.5), (0.7, 0.05, 0.18), rot=(0, 0.45 if up else 0, 0))
    ball("glow_green", (0, -0.1, 2.25), 0.09, sub=1)


def factory():
    """A Metal Factory beside the Halt, at full heat because a train has just called."""
    box("stonedark", (0, 0, 0.08), (2.3, 1.9, 0.16))
    box("brick", (0, 0.1, 0.85), (1.9, 1.4, 1.5))
    prism("dark", (0, 0.1, 1.6), 2.1, 1.6, 0.6, PI / 2)
    door(-0.62, 0.75, 1.15, "stonelight", z=0.12, inside="glow_red")
    for x in (-0.65, 0.65):
        win(x, -0.63, 0.95, 0.26, 0.4)
    for x in (-0.55, 0.45):
        limb("stone", (x, 0.45, 1.6), (x, 0.45, 2.9), 0.19, 0.15, n=8)
        for dx, z, r in ((0.02, 3.1, 0.18), (0.2, 3.4, 0.26), (0.5, 3.7, 0.33)):
            ball("grey", (x + dx, 0.45, z), (r * 1.1, r, r * 0.85), sub=1)


@scene
def ratline_on_the_whistle():
    ground("grass", 14.0, 10.0, 11)
    # Track bed along the front, slightly turned.
    def line():
        box("earth", (0, 0, 0.02), (13.0, 1.6, 0.09))
        place(rails, (0, 0, 0.06), 0, 1.0, 13.0)
        place(engine, (-4.0, 0, 0.08), 0, 1.15)
        for i, w in enumerate(("coal", "crates", "rats", "logs")):
            place(wagon, (-1.85 + i * 1.72, 0, 0.08), 0, 1.12, w)
    place(line, (0, -1.35, 0), 0.06)
    # Goods yard at the back left.
    box("stonedark", (-3.4, 1.55, 0.06), (5.4, 3.6, 0.12))
    box("stone", (-3.4, 0.75, 0.2), (5.2, 1.3, 0.3))
    place(goods_shed, (-3.1, 1.5, 0.12), 0, 1.1, 3.8)
    place(crane, (-0.75, 0.75, 0.12), 0.3, 1.1, 1.75)
    place(yard_clock, (-5.75, 0.45, 0.3), 0.2, 1.0, 2.7)
    crate(-2.0, 0.55, 0.35, 0.46, 0.2)
    crate(-1.5, 0.7, 0.35, 0.4, -0.2, "woodlight")
    crate(-1.8, 0.6, 0.81, 0.36, 0.5)
    barrel(-4.1, 0.6, 0.35, 0.22, 0.55)
    barrel(-4.55, 0.7, 0.35, 0.22, 0.55)
    # Halt and hot factory at the back right.
    place(halt, (3.2, 0.6, 0.02), 0.06, 1.0)
    place(factory, (4.6, 3.0, 0.0), -0.1, 1.1)
    place(signal, (1.05, 0.15, 0.0), 0, 1.0)
    # Rats at work: whistle, carriers, passengers.
    place(figure_rat, (-4.9, 0.35, 0.35), 0.1, 0.68, "navy", True, (0.42, -0.3, 1.65), (-0.4, -0.2, 0.9))
    place(figure_rat, (-3.1, 0.35, 0.35), 0.2, 0.66, "brown", True, (0.3, -0.35, 1.05), (-0.3, -0.35, 1.05), True)
    place(figure_rat, (-2.55, -2.95, 0.02), 1.9, 0.66, "rust", True, (0.3, -0.35, 1.05), (-0.3, -0.35, 1.05), True)
    place(figure_rat, (2.5, 0.25, 0.3), 0.3, 0.66, "rust")
    place(figure_rat, (3.1, 0.2, 0.3), -0.2, 0.66, "wine")
    place(figure_rat, (3.75, 0.3, 0.3), 0.1, 0.62, "brown")
    def late():
        figure_rat("teal", True, (0.5, -0.45, 1.5), (-0.5, 0.3, 1.2))
        crate(0.55, -0.1, 0.55, 0.3)
    place(late, (4.95, -2.9, 0.02), -2.4, 0.68)
    # A rival's Cart waits at the crossing. The rails belong to nobody's feet.
    def cart():
        box("woodlight", (0, 0, 0.5), (0.8, 1.2, 0.1))
        for s in (-1, 1):
            box("wood", (0.38 * s, 0, 0.68), (0.06, 1.2, 0.3))
            limb("bark", (0.42 * s, 0.05, 0.36), (0.5 * s, 0.05, 0.36), 0.36, n=12)
            limb("wood", (0.28 * s, 0.6, 0.5), (0.25 * s, 1.5, 0.6), 0.035)
        heap("ore", 0, 0, 0.58, 0.35, 6, 8, 0.12)
    place(cart, (0.35, -3.7, 0.02), 0.1, 1.0)
    place(lambda: human("skin", "canvas", "bark", (0.35, 0.25, 0.8), (-0.35, 0.25, 0.8), head=0.17), (0.2, -2.55, 0.02), 0.1, 0.68)
    # The timetable, for everyone to read.
    def board():
        for x in (-0.62, 0.62):
            limb("wood", (x, 0, 0), (x, 0, 1.65), 0.05)
        box("dark", (0, -0.02, 1.15), (1.45, 0.07, 0.9))
        box("side_color", (0, -0.04, 1.68), (1.55, 0.1, 0.16))
        for i in range(4):
            box("paper", (-0.25, -0.07, 1.43 - i * 0.18), (0.75, 0.02, 0.07))
            box("glow_amber" if i == 0 else "paper", (0.48, -0.07, 1.43 - i * 0.18), (0.25, 0.02, 0.07))
    place(board, (2.75, -3.3, 0.0), -0.15, 1.0)
    for x, y, k in ((-6.0, 3.9, 1.25), (-5.0, 4.3, 1.0), (0.6, 4.1, 1.35), (1.7, 3.6, 1.0), (6.1, 1.4, 1.05), (2.5, 4.35, 1.1)):
        place(pine, (x, y, 0), k, k)
    for x, y, r in ((-6.1, -3.2, 0.32), (5.9, -3.3, 0.36), (-3.4, -3.2, 0.22), (6.2, -0.1, 0.25), (-1.4, -4.2, 0.18)):
        ball("stone", (x, y, r * 0.3), (r, r * 0.8, r * 0.6), rot=(0, 0, x), sub=1)
    heap("coal", 1.0, 1.5, 0.0, 0.6, 9, 12, 0.17)


run(__file__)
