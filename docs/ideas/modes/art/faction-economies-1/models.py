"""Signature economy buildings of the first eleven Factions, and one diorama."""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Matrix

colour("plaster", "9c927c")
colour("earth", "54443a")
colour("earthdark", "3b312c")
colour("rockface", "8a7663")
colour("sap", "a8702a")
colour("slate", "2f3a4c")
R90 = PI / 2


def at(loc, fn, *a, turn=0.0, k=1.0, neck=None, **kw):
    """Builds something at the origin, then moves, turns and scales it. `neck` shrinks a figure's head."""
    before = set(bpy.data.objects)
    fn(*a, **kw)
    new = [o for o in bpy.data.objects if o not in before]
    kit._necks.clear()
    kit._depth = 0
    if neck:
        z0, s = neck
        for o in new:
            c = o.matrix_basis @ (sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices))
            if c.z > z0 and abs(c.x) < 0.75 and abs(c.y) < 0.6:
                o.matrix_basis = Matrix.Translation((0, 0, z0)) @ Matrix.Scale(s, 4) @ Matrix.Translation((0, 0, -z0)) @ o.matrix_basis
    m = Matrix.Translation(loc) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(k, 4)
    for o in new:
        o.matrix_basis = m @ o.matrix_basis


def person(loc, turn=0.0, body="navy", skin="skin", hair="brown", left=(0.35, -0.3, 1.0), right=(-0.35, -0.3, 1.0), k=0.72, robe=False):
    def f():
        human(skin, body, "brown", left, right, robe=robe)
        ball(hair, (0, 0.07, 1.74), (0.21, 0.2, 0.2), sub=1)
    at(loc, f, turn=turn, k=k, neck=(1.45, 0.85))


def gob(loc, turn=0.0, body="brown", left=(0.4, -0.3, 0.75), right=(-0.4, -0.3, 0.75), k=0.62):
    at(loc, goblin, body, "dark", left, right, turn=turn, k=k, neck=(0.92, 0.8))


def crate(loc, s=0.4, m="wood", turn=0.0):
    x, y, z = loc
    box(m, (x, y, z + s / 2), (s, s, s), rot=(0, 0, turn))
    box("bark", (x, y, z + s * 0.85), (s * 1.06, s * 1.06, s * 0.12), rot=(0, 0, turn))
    box("bark", (x, y, z + s * 0.15), (s * 1.06, s * 1.06, s * 0.12), rot=(0, 0, turn))


def barrel(loc, r=0.17, h=0.45, m="wood"):
    x, y, z = loc
    cone(m, (x, y, z + h / 4), r * 0.85, r, h / 2, n=9)
    cone(m, (x, y, z + h * 0.75), r, r * 0.85, h / 2, n=9)
    for f in (0.2, 0.8):
        cone("dark", (x, y, z + h * f), r * 0.98, r * 0.98, 0.035, n=9)


def sack(loc, r=0.2, m="cloth"):
    x, y, z = loc
    ball(m, (x, y, z + r * 0.8), (r, r * 0.85, r), sub=1)
    cone(m, (x, y, z + r * 1.8), r * 0.3, r * 0.5, r * 0.4, n=6)


def logs(loc, n=3, r=0.13, l=1.1, axis="x"):
    x, y, z = loc
    for row in range(n):
        for i in range(n - row):
            o = (i - (n - row - 1) / 2) * r * 2.05
            h = z + r + row * r * 1.75
            for m, e, rr in (("bark", l / 2, r), ("woodlight", l / 2 + 0.02, r * 0.8)):
                a, b = ((x - e, y + o, h), (x + e, y + o, h)) if axis == "x" else ((x + o, y - e, h), (x + o, y + e, h))
                limb(m, a, b, rr, n=8)


def wheel(m, loc, r, axis="y", spokes=3, hub="dark", t=0.05):
    x, y, z = loc
    ring(m, loc, r, t, (R90, 0, 0) if axis == "y" else (0, R90, 0), 14)
    for i in range(spokes):
        a = i * PI / spokes
        c, s = r * C(a), r * SN(a)
        p, q = ((x + c, y, z + s), (x - c, y, z - s)) if axis == "y" else ((x, y + c, z + s), (x, y - c, z - s))
        limb(m, p, q, t * 0.6, n=4)
    p, q = ((x, y - 0.09, z), (x, y + 0.09, z)) if axis == "y" else ((x - 0.09, y, z), (x + 0.09, y, z))
    limb(hub, p, q, r * 0.22, n=8)


def rocks(pts, m="stone"):
    for x, y, r in pts:
        ball(m, (x, y, r * 0.55), (r, r * 0.9, r * 0.8), rot=(x, y, x * 3), sub=1)


# --- Clankers

def cart_robot(load):
    box("dark", (0, 0, 0.27), (1.0, 0.56, 0.16))
    for x in (-0.32, 0.32):
        limb("dark", (x, -0.36, 0.16), (x, 0.36, 0.16), 0.16, n=10)
        limb("steel", (x, -0.38, 0.16), (x, -0.36, 0.16), 0.08, n=8)
    box("steel", (-0.42, 0, 0.5), (0.24, 0.5, 0.32), top=0.8)
    box("glow_blue", (-0.545, 0, 0.53), (0.03, 0.3, 0.08))
    box("side_color", (0.1, -0.29, 0.29), (0.6, 0.02, 0.12))
    if load == "metal":
        for i in range(3):
            for j in range(2):
                box("grey", (0.12, -0.17 + i * 0.17, 0.41 + j * 0.11), (0.6, 0.13, 0.09), top=0.85)
    else:
        crate((0.12, 0, 0.35), 0.42, "rust")


@model(5.0)
def clankers_dispatch_tower():
    box("dark", (0, 0.45, 0.1), (3.3, 2.5, 0.2))
    box("stonedark", (0, -1.35, 0.07), (4.8, 1.0, 0.14))
    for x in (-1.9, -0.95, 0, 0.95, 1.9):
        box("bee", (x, -1.35, 0.145), (0.45, 0.06, 0.015))
    box("grey", (0.1, 0.6, 0.85), (2.1, 1.6, 1.3), top=0.92)
    box("stonedark", (0.1, 0.6, 1.53), (2.1, 1.65, 0.14))
    box("steel", (0.62, -0.2, 0.75), (0.62, 0.1, 1.1))
    box("black", (0.62, -0.25, 0.7), (0.46, 0.04, 0.95))
    box("glow_blue", (0.62, -0.28, 1.36), (0.5, 0.05, 0.07))
    box("stonedark", (0, 0.7, 2.6), (0.75, 0.75, 2.0))
    for x in (-0.62, 0.62):
        for y in (0.08, 1.32):
            limb("steel", (x * 1.15, y, 1.55), (x, y, 3.6), 0.06)
        limb("steel", (x, 0.08, 2.7), (-x, 0.08, 3.5), 0.03, n=4)
        limb("steel", (-0.67, 0.7 + x, 1.7), (-0.63, 0.7 - x, 2.6), 0.03, n=4)
        limb("steel", (-0.67, 0.7 + x, 2.6), (-0.63, 0.7 - x, 3.5), 0.03, n=4)
    box("dark", (0, -0.12, 2.25), (1.75, 0.14, 1.1))   # the departure board
    box("side_color", (0, -0.12, 2.88), (1.85, 0.2, 0.16))
    for i in range(4):
        z = 2.62 - i * 0.24
        box("glow_blue" if i != 2 else "glow_red", (-0.68, -0.21, z), (0.14, 0.03, 0.12))
        box("glow_amber", (-0.12 - 0.06 * (i % 2), -0.21, z), (0.7 - 0.12 * (i % 2), 0.03, 0.07))
        box("white", (0.6, -0.21, z), (0.28, 0.03, 0.09))
    box("steel", (0, 0.6, 3.68), (2.0, 1.95, 0.16))
    box("grey", (0, 0.6, 4.1), (1.7, 1.65, 0.72))
    box("glow_blue", (0, -0.24, 4.18), (1.45, 0.05, 0.36))
    box("glow_blue", (-0.86, 0.6, 4.18), (0.05, 1.4, 0.36))
    for i in (-0.5, 0, 0.5):
        box("dark", (i * 0.98, -0.26, 4.18), (0.07, 0.06, 0.4))
        box("dark", (-0.88, 0.6 + i, 4.18), (0.06, 0.07, 0.4))
    box("dark", (0, 0.6, 4.53), (2.05, 2.0, 0.14))
    box("side_color", (0, -0.41, 4.53), (2.07, 0.05, 0.1))
    limb("steel", (0.6, 1.1, 4.6), (0.6, 1.1, 5.7), 0.035)
    limb("steel", (0.4, 1.1, 5.3), (0.8, 1.1, 5.3), 0.02, n=4)
    ball("glow_red", (0.6, 1.1, 5.72), 0.07, sub=1)
    limb("grey", (-0.45, 0.6, 4.6), (-0.45, 0.6, 4.85), 0.06)
    cone("steel", (-0.5, 0.45, 5.0), 0.08, 0.36, 0.2, rot=(1.0, 0, -0.4), n=10)
    for i in range(9):
        limb("steel", (0.85, 0.35, 1.7 + i * 0.22), (0.85, 0.65, 1.7 + i * 0.22), 0.018, n=4)
    for y in (0.35, 0.65):
        limb("steel", (0.85, y, 1.55), (0.85, y, 3.65), 0.025, n=4)
    limb("dark", (-1.4, -0.6, 0.15), (-1.4, -0.6, 2.9), 0.06)   # semaphore
    box("side_color", (-1.08, -0.68, 2.7), (0.75, 0.05, 0.18), rot=(0, -0.5, 0))
    box("red", (-1.07, -0.68, 2.2), (0.7, 0.05, 0.18))
    ball("glow_green", (-1.4, -0.68, 2.6), 0.08, sub=1)
    ball("glow_red", (-1.4, -0.68, 2.2), 0.08, sub=1)
    at((-1.25, -1.35, 0.14), cart_robot, "metal")
    at((0.75, -1.35, 0.14), cart_robot, "crate")


# --- Elarans

@model(4.3)
def elarans_trades_hall():
    box("stonedark", (0, 0.1, 0.08), (4.4, 3.0, 0.16))
    box("stone", (0, 0.4, 0.8), (3.4, 2.0, 1.4))
    box("plaster", (0, 0.4, 2.05), (3.5, 2.1, 1.1))
    for x in (-1.72, -0.6, 0.6, 1.72):
        box("wood", (x, -0.66, 2.05), (0.12, 0.08, 1.1))
    for z in (1.55, 2.58):
        box("wood", (0, -0.67, z), (3.6, 0.1, 0.13))
        box("wood", (-1.77, 0.4, z), (0.1, 2.15, 0.13))
    for y in (-0.6, 0.4, 1.4):
        box("wood", (-1.77, y, 2.05), (0.08, 0.12, 1.1))
    for x in (-1.16, 1.16):
        limb("wood", (x - 0.45, -0.67, 1.65), (x + 0.45, -0.67, 2.5), 0.045, n=4)
    win(0, -0.68, 2.08, 0.5, 0.55)
    win(-1.78, -0.1, 2.08, 0.36, 0.45, side=True)
    win(-1.78, 0.9, 2.08, 0.36, 0.45, side=True)
    prism("slate", (0, 0.4, 2.6), 2.75, 4.0, 1.15, R90)
    box("wood", (0, 0.4, 3.72), (4.1, 0.12, 0.1))
    door(-0.63, 0.85, 1.35, "wood", z=0.16)
    # the bell that calls a change of shift
    box("wood", (-0.9, 0.4, 3.75), (0.62, 0.62, 0.7))
    for x in (-1.15, -0.65):
        for y in (0.15, 0.65):
            limb("wood", (x, y, 4.0), (x, y, 4.6), 0.045)
    cone("gold", (-0.9, 0.4, 4.32), 0.2, 0.09, 0.3, n=9)
    cone("side_color", (-0.9, 0.4, 4.8), 0.58, 0.02, 0.5, n=4, rot=(0, 0, PI / 4))
    # one rack per trade
    for i, x in enumerate((-1.45, -0.95, 0.95, 1.45)):
        box("wood", (x, -0.66, 0.85), (0.4, 0.06, 1.0))
        box(("side_color", "red", "sap", "purple")[i], (x, -0.7, 1.2), (0.3, 0.03, 0.22))
        limb("woodlight", (x, -0.75, 0.3), (x, -0.75, 1.02), 0.025, n=5)
        if i == 0:
            box("steel", (x, -0.75, 1.02), (0.26, 0.1, 0.12))
        elif i == 1:
            path("steel", [(x - 0.2, -0.75, 0.9), (x, -0.75, 1.04), (x + 0.2, -0.75, 0.9)], 0.035, 0.03)
        elif i == 2:
            path("steel", [(x, -0.75, 1.0), (x + 0.17, -0.75, 1.02), (x + 0.2, -0.75, 0.8)], 0.03, 0.01)
        else:
            shard("glow_violet", (x, -0.75, 1.05), 0.06, 0.26)
    # the jobs board, with today's empty pegs
    for x in (-2.2, -1.2):
        limb("bark", (x, -1.35, 0.1), (x, -1.35, 1.45), 0.05)
    box("wood", (-1.7, -1.35, 1.05), (1.05, 0.08, 0.7))
    prism("side_color", (-1.7, -1.35, 1.42), 0.36, 1.25, 0.2, R90)
    for r in range(3):
        for c in range(4):
            if (r * 4 + c) not in (5, 10):
                box(("paper", "side_color", "red", "sap")[(c + r) % 4], (-2.05 + c * 0.24, -1.4, 1.26 - r * 0.2), (0.15, 0.02, 0.13))
    for x, z in ((1.0, 0.16), (1.45, 0.16)):
        barrel((x + 0.4, -1.05, z), 0.17, 0.42)
    crate((1.15, -1.25, 0.16), 0.36)
    sack((1.15, -1.25, 0.52), 0.15)
    person((-0.95, -1.75, 0), turn=2.6, body="brown", right=(-0.35, -0.45, 1.35))
    person((0.35, -1.5, 0), turn=0.4, body="side_color", hair="bark")


# --- Tailwrights

def finishing_chair():
    disc("woodlight", (0, 0, 0.3), 1.0, 0.16, 14)
    for x in (-0.55, 0.55):
        limb("clay", (x, -0.85, 0.38), (x, -0.85, 1.45), 0.11, 0.09, n=8)
        ball("clay", (x, -0.85, 0.85), 0.15, sub=1)
        box("clay", (x, -0.42, 1.5), (0.16, 1.0, 0.12))
        limb("clay", (x, -0.95, 1.5), (x, -0.8, 1.5), 0.14, n=8)
        limb("clay", (x, 0.05, 0.38), (x, 0.1, 2.75), 0.1, 0.08, n=8)
        ball("clay", (x, 0.1, 2.82), 0.13, sub=1)
    box("clay", (0, -0.42, 0.98), (1.2, 1.0, 0.14))
    box("side_color", (0, -0.44, 1.07), (0.95, 0.8, 0.08))
    box("clay", (0, 0.09, 1.85), (1.0, 0.1, 1.4))
    ring("woodlight", (0, 0.02, 2.0), 0.32, 0.05, (R90, 0, 0), 12)
    for a in range(6):
        t = a * PI / 3
        ball("woodlight", (0.17 * C(t), 0.02, 2.0 + 0.17 * SN(t)), (0.08, 0.04, 0.08), sub=1)
    cone("clay", (0, 0.09, 2.72), 0.5, 0.1, 0.35, n=4, rot=(0, 0, 0))


@model(4.0)
def tailwrights_finishing_hall():
    box("bark", (0.35, 0.3, 0.09), (3.6, 3.4, 0.18))
    for i in range(6):
        box("wood", (0.35 - 1.5 + i * 0.6, 0.3, 0.2), (0.56, 3.3, 0.05))
    for x in (-1.25, 1.95):
        for y in (-1.15, 0.4, 1.75):
            limb("bark", (x, y, 0.1), (x, y, 2.9), 0.12, 0.1, n=8)
        limb("wood", (x, -1.4, 2.9), (x, 1.95, 2.9), 0.1, n=8)
    for y in (-1.15, 1.75):
        limb("wood", (-1.6, y, 2.95), (2.3, y, 2.95), 0.1, n=8)
        limb("wood", (0.35, y, 2.9), (0.35, y, 4.0), 0.08)
    for s in (-1, 1):   # the roof slopes stay open at the front
        box("side_color", (0.35 + s * 1.05, 0.3, 3.5), (2.5, 3.7, 0.1), rot=(0, s * 0.5, 0))
        limb("woodlight", (0.35, -1.6, 4.13), (0.35 + s * 2.2, -1.6, 2.92), 0.07)
    limb("bark", (0.35, -1.75, 4.12), (0.35, 2.3, 4.12), 0.09)
    box("wood", (0.35, 1.8, 1.5), (3.1, 0.1, 2.6))
    # the chair: too big, not finished, and it has been like that for a while
    at((0.1, -0.15, 0), finishing_chair, turn=-0.42)
    for x, y, r in ((-0.6, -1.25, 0), (0.2, -1.38, 1), (1.2, -1.2, 2), (0.75, -1.4, 0.5)):
        ring("woodlight", (x, y, 0.26), 0.07, 0.02, (r, 0.5, 0), 8)
    # the canal slip and its raft
    box("bark", (-2.25, -0.2, 0.08), (1.6, 3.6, 0.16))
    box("water", (-2.25, -0.2, 0.165), (1.25, 3.5, 0.03))
    for y in (-1.9, -1.0, -0.1, 0.8, 1.5):
        limb("wood", (-2.98, y, 0), (-2.98, y, 0.42), 0.09, n=7)
    for i in range(5):
        limb("wood", (-2.65 + i * 0.2, -1.6, 0.24), (-2.65 + i * 0.2, -0.3, 0.24), 0.1, n=7)
    for i in range(4):
        box("woodlight", (-2.25, -0.85, 0.38 + i * 0.09), (0.75 - 0.04 * i, 0.9, 0.075), rot=(0, 0, 0.05 * (i % 2)))
    limb("bark", (-1.25, -0.6, 2.9), (-2.4, -0.6, 2.95), 0.08)
    limb("dark", (-2.25, -0.6, 2.9), (-2.25, -0.6, 1.2), 0.018, n=4)
    for i in range(3):
        box("woodlight", (-2.25, -0.6, 0.95 + i * 0.09), (0.3, 1.0, 0.075))
    for x in (0.95, 1.25):   # ladder for the carver
        limb("wood", (x + 0.25, -1.35, 0.2), (x + 0.15, -0.75, 1.6), 0.03, n=5)
    at((1.35, -1.55, 0.2), beaver, turn=0.4, k=0.72, neck=(1.0, 0.82), left=(0.45, -0.4, 1.0))
    at((-1.05, 0.35, 0.2), beaver, turn=-1.3, k=0.72, neck=(1.0, 0.82), right=(-0.4, -0.45, 1.0), left=(0.4, -0.45, 1.0))


# --- Sylvaren

def tree(x, y, h, r, tr=0.3, seed=1, bands=1):
    rnd = random.Random(seed)
    limb("bark", (x, y, 0), (x, y, h * 0.62), tr * 1.25, tr * 0.7, n=9)
    for a in range(6):
        t = a * PI / 3 + seed
        path("bark", [(x + tr * C(t), y + tr * SN(t), tr * 1.3), (x + tr * 2.0 * C(t), y + tr * 2.0 * SN(t), tr * 0.45), (x + tr * 3.0 * C(t + 0.2), y + tr * 3.0 * SN(t + 0.2), 0.06)], tr * 0.36, 0.04)
    for a in range(4):
        t = a * R90 + seed
        limb("bark", (x, y, h * 0.52), (x + r * 0.6 * C(t), y + r * 0.6 * SN(t), h * 0.76), tr * 0.4, tr * 0.2)
    ball("leaf", (x, y, h - r * 0.55), (r * 0.85, r * 0.85, r * 0.6))
    for a in range(5):
        t = a * 2 * PI / 5 + seed
        k = rnd.uniform(0.5, 0.68)
        ball("leafdark" if a % 2 else "leaf", (x + r * 0.62 * C(t), y + r * 0.62 * SN(t), h - r * rnd.uniform(0.65, 0.95)), (r * k, r * k, r * k * 0.75))
    for b in range(bands):
        ring("side_color", (x, y, h * 0.36 + b * 0.16), tr * 1.0, 0.045, n=12)


@model(4.9)
def sylvaren_sap_court():
    cone("moss", (0, 0, 0.06), 2.75, 2.6, 0.14, n=16)
    for i, (x, y, t) in enumerate(circle(16, 2.45, 0.1)):
        if i % 3:
            box("stonelight" if i % 2 else "stone", (x, y, 0.14), (0.45, 0.24, 0.2), rot=(0, 0, t + R90), top=0.85)
    tree(0.55, 1.15, 4.9, 1.55, 0.58, 2, bands=3)      # Ancient
    tree(-1.75, 0.55, 3.0, 0.88, 0.27, 5, bands=1)      # Grown
    limb("bark", (1.95, -0.65, 0), (1.95, -0.65, 0.95), 0.07, 0.04)   # Sapling
    for z, r in ((0.95, 0.34), (1.25, 0.24)):
        ball("leaf", (1.95, -0.65, z), (r, r, r * 0.8), sub=1)
    limb("woodlight", (2.2, -0.75, 0), (2.2, -0.75, 1.0), 0.03)
    ring("side_color", (1.95, -0.65, 0.45), 0.1, 0.03, n=8)
    # the bowl that gathers the Sap
    cone("stone", (0, -0.75, 0.25), 0.55, 0.75, 0.4, n=12)
    ring("stonelight", (0, -0.75, 0.46), 0.74, 0.08, n=14)
    cone("sap", (0, -0.75, 0.46), 0.68, 0.68, 0.05, n=12)
    cone("glow_amber", (0, -0.75, 0.475), 0.4, 0.4, 0.05, n=10)
    # wooden gutters, from spouts in the bark
    for p, q in (((0.25, 0.55, 1.45), (0.1, -0.35, 0.62)), ((-1.55, 0.35, 1.0), (-0.45, -0.5, 0.62))):
        limb("woodlight", p, q, 0.075, n=5)
        limb("sap", (p[0], p[1], p[2] + 0.06), (q[0], q[1], q[2] + 0.06), 0.04, n=4)
        ball("sap", (q[0], q[1] - 0.05, q[2] - 0.08), (0.05, 0.05, 0.12), sub=1)
    for x, y, z in ((-0.1, 0.62, 1.75), (0.95, 0.5, 1.6), (0.6, 0.45, 2.05), (-1.95, 0.25, 1.15)):
        limb("woodlight", (x, y + 0.12, z + 0.3), (x, y - 0.12, z + 0.26), 0.03, n=5)
        cone("wood", (x, y - 0.12, z), 0.1, 0.13, 0.24, n=8)
        cone("glow_amber", (x, y - 0.12, z + 0.115), 0.11, 0.11, 0.03, n=8)
    for x, y in ((1.0, -1.35), (1.35, -1.1), (1.3, -1.6)):
        cone("sap", (x, y, 0.3), 0.14, 0.1, 0.32, n=8)
        cone("cloth", (x, y, 0.49), 0.12, 0.05, 0.08, n=8)
    def elf():
        human("skin", "leafdark", "bark", (0.4, -0.45, 1.15), (-0.35, -0.4, 1.0), robe=True)
        cone("skin", (0.24, 0.02, 1.76), 0.05, 0, 0.26, rot=(0, 1.0, 0), n=4, mir=True)
        ball("silk", (0, 0.06, 1.76), (0.2, 0.18, 0.2), sub=1)
        box("silk", (0, 0.15, 1.45), (0.26, 0.08, 0.5))
        cone("wood", (0.02, -0.5, 1.05), 0.1, 0.14, 0.22, n=8)
    at((-0.95, -1.35, 0.1), elf, turn=0.9, k=0.78, neck=(1.45, 0.86))


# --- Underkarn

@model(5.2)
def underkarn_deepworks():
    """A cut through the ground: one winch house on top, three Depths below it."""
    rnd = random.Random(4)
    L = (0.0, 1.2, 2.4, 3.6)
    for i, z in enumerate(L):
        m = ("stonedark", "stonedark", "earthdark", "earth")[i]
        box(m, (0, 0.55, z + 0.1), (4.3, 2.3, 0.22))
        if i:
            for x in range(6):
                r = rnd.uniform(0.16, 0.3)
                ball(m, (-2.0 + x * 0.8, -0.55, z + 0.06), (r * 1.4, r * 0.8, r * 0.7), sub=1)
    for i, m in enumerate(("stonedark", "earthdark", "earth")):
        z = L[i] + 0.7
        box(m, (0, 1.5, z), (4.3, 0.4, 1.0))
        box(m, (-1.98, 0.6, z), (0.34, 2.1, 1.0))
        box(m, (1.98, 0.6, z), (0.34, 2.1, 1.0))
        box("rockface", (-0.6, 1.27, z), (2.5, 0.08, 1.0))
        box("rockface", (0.62, 0.75, z), (0.06, 1.5, 1.0))
        ball("glow_amber", (-0.75, 0.9, z + 0.28), 0.12, sub=1)
        box(m, (0.75, 0.75, z), (0.22, 1.6, 1.0))
        for s in range(3):
            ball(m, (-2.08, rnd.uniform(-0.3, 1.4), z + rnd.uniform(-0.35, 0.35)), (0.16, rnd.uniform(0.2, 0.45), rnd.uniform(0.12, 0.3)), rot=(s, 0, 0), sub=1)
        for x in (-1.72, 0.58):   # props
            box("wood", (x, -0.4, z), (0.14, 0.14, 1.0))
        box("wood", (-0.57, -0.4, z + 0.43), (2.5, 0.16, 0.14))
        box("side_color", (-0.57, -0.5, z + 0.43), (0.5, 0.03, 0.16))
        ball("glow_amber", (0.35, -0.35, z + 0.25), 0.08, sub=1)
    # lift shaft on the right, open through every floor
    box("black", (1.33, -0.62, 1.95), (0.78, 0.05, 3.3))
    for x in (0.95, 1.7):
        limb("steel", (x, -0.72, 0.2), (x, -0.72, 3.9), 0.035, n=5)
    limb("dark", (1.33, -0.74, 2.3), (1.33, -0.74, 4.3), 0.02, n=4)
    box("wood", (1.33, -0.8, 1.42), (0.66, 0.4, 0.08))
    box("wood", (1.33, -0.8, 2.25), (0.66, 0.4, 0.08))
    for x in (1.03, 1.63):
        limb("dark", (x, -0.95, 1.4), (x, -0.95, 2.25), 0.025, n=4)
    for x, y in ((1.18, -0.85), (1.45, -0.8), (1.32, -0.9)):
        ball("rust", (x, y, 1.6), 0.15, sub=1)
    # Depth 3: ore face with a drill
    for x, z, r in ((-1.45, 0.45, 0.24), (-1.5, 0.85, 0.2), (-1.2, 0.3, 0.2)):
        ball("rust", (x, 0.2, z), r, sub=1)
    shard("glow_blue", (-1.3, 0.15, 0.95), 0.1, 0.4, (0.2, 0.7, 0))
    limb("steel", (-1.15, 0.0, 0.62), (-0.7, 0.0, 0.62), 0.03, 0.14, n=8)
    box("dark", (-0.45, 0, 0.6), (0.5, 0.34, 0.34))
    box("stonedark", (-0.4, 0, 0.32), (0.6, 0.5, 0.2))
    # Depth 2: Powder store
    for x, y in ((-1.4, 0.2), (-1.05, 0.3), (-1.25, -0.1)):
        barrel((x, y, L[1] + 0.21), 0.17, 0.44, "wood")
        box("red", (x, y - 0.18, L[1] + 0.43), (0.12, 0.02, 0.12))
    # Depth 1: forge
    box("stone", (-1.2, 0.3, L[2] + 0.5), (0.8, 0.7, 0.6))
    box("glow_red", (-1.2, -0.06, L[2] + 0.42), (0.4, 0.04, 0.26))
    box("steel", (-0.45, 0.0, L[2] + 0.5), (0.4, 0.24, 0.14), top=0.9)
    box("dark", (-0.45, 0.0, L[2] + 0.33), (0.2, 0.18, 0.24))
    dw = dict(k=0.52, neck=(1.05, 0.88))
    at((0.12, -0.12, L[2] + 0.2), dwarf, "side_color", "clay", (0.5, -0.4, 0.9), (-0.6, -0.3, 1.2), turn=-0.6, **dw)
    at((-0.3, -0.12, L[1] + 0.2), dwarf, "brown", "white", (0.35, -0.5, 0.8), (-0.35, -0.5, 0.8), turn=-1.0, **dw)
    at((0.15, -0.1, 0.2), dwarf, "stonedark", "bark", (0.35, -0.5, 0.8), (-0.35, -0.5, 0.8), turn=-1.3, **dw)
    # above ground
    top = L[3] + 0.21
    box("moss", (0, 0.55, top + 0.02), (4.1, 2.2, 0.08))
    box("stone", (1.1, 0.55, top + 0.5), (1.5, 1.3, 0.95), top=0.92)
    box("stonelight", (1.1, 0.55, top + 1.0), (1.65, 1.45, 0.14))
    prism("side_color", (1.1, 0.55, top + 1.06), 1.75, 1.6, 0.5)
    door(top and -0.13, 0.5, 0.75, "stonelight", x=1.1, z=top + 0.02, t=0.06)
    ring("steel", (1.33, -0.55, top + 0.75), 0.24, 0.045, (0, R90, 0), 12)
    limb("dark", (1.05, -0.55, top + 0.75), (1.6, -0.55, top + 0.75), 0.04)
    for x in (1.02, 1.64):
        limb("wood", (x, -0.55, top), (x, -0.55, top + 0.8), 0.05)
    box("stone", (-1.2, 0.8, top + 0.45), (0.36, 0.36, 0.9), top=0.8)
    box("stonelight", (-1.2, 0.8, top + 0.93), (0.4, 0.4, 0.1))
    rocks([], "stone")
    for x, y, r in ((-0.4, 0.2, 0.18), (-1.7, 0.1, 0.22), (-0.15, 1.1, 0.26)):
        ball("stone", (x, y, top + r * 0.5), r, sub=1)
    path("bark", [(-0.75, 0.9, top), (-0.72, 0.9, top + 0.5)], 0.06)
    ball("leafdark", (-0.72, 0.9, top + 0.7), (0.34, 0.32, 0.3), sub=1)


# --- Snaggletooths

def crusher():
    for s in (-1, 1):
        box("rust", (0.78 * s, 0, 0.75), (0.14, 1.2, 1.3), top=0.95)
        box("side_color" if s < 0 else "grey", (0.86 * s, -0.1, 0.85), (0.05, 0.8, 0.6), rot=(0.06, 0, 0))
    box("rust", (0, 0.6, 1.1), (1.6, 0.12, 2.0))
    box("grey", (-0.3, 0.52, 1.75), (0.7, 0.06, 0.6), rot=(0, 0.12, 0))
    box("rust", (0, -0.55, 0.35), (1.5, 0.12, 0.6))
    box("glow_red", (0, -0.62, 0.28), (0.8, 0.03, 0.2))
    for s, z, y in ((1, 1.25, -0.12), (-1, 1.25, 0.32)):   # two toothed rollers
        limb("stonedark", (-0.72, y, z), (0.72, y, z), 0.24, n=10)
        for i in range(5):
            for a in range(6):
                t = a * PI / 3 + i * 0.5
                limb("steel", (-0.56 + i * 0.28, y + 0.2 * C(t), z + 0.2 * SN(t)), (-0.56 + i * 0.28, y + 0.38 * C(t), z + 0.38 * SN(t)), 0.11, 0.03, n=4)
    gearwheel("steel", (-0.05, -0.68, 1.0), 0.32, 0.2)
    gearwheel("grey", (0.52, -0.66, 0.8), 0.2, 0)


@model(4.4)
def snaggletooths_breakers_yard():
    cone("bark", (0.1, 0.2, 0.07), 2.9, 2.75, 0.14, n=13)
    at((-0.95, -0.25, 0.1), crusher, k=1.05)
    # chimney, held up by hope
    path("dark", [(-1.5, 0.7, 1.2), (-1.55, 0.75, 2.3), (-1.3, 0.8, 2.65), (-1.35, 0.8, 3.2)], 0.15)
    cone("rust", (-1.35, 0.8, 3.3), 0.22, 0.17, 0.2, n=8)
    # crane
    for x in (1.0, 1.6):
        for y in (0.75, 1.35):
            limb("rust", (x, y, 0.1), (1.3 + (x - 1.3) * 0.6, 1.05 + (y - 1.05) * 0.6, 3.6), 0.06, n=5)
    for i in range(5):
        z = 0.5 + i * 0.65
        limb("grey", (0.98 + i * 0.02, 0.72, z), (1.58 - i * 0.02, 0.74, z + 0.6), 0.03, n=4)
        limb("grey", (0.98, 0.74, z + 0.6), (0.98, 1.34, z), 0.03, n=4)
    box("wood", (1.3, 0.95, 3.7), (0.95, 0.85, 0.12), rot=(0, 0.04, 0))
    box("side_color", (1.45, 1.05, 4.05), (0.6, 0.6, 0.6), rot=(0, 0.05, 0.1))
    limb("rust", (1.2, 0.8, 3.9), (-0.9, -0.15, 4.5), 0.09, 0.06, n=5)
    limb("grey", (1.2, 0.8, 4.35), (-0.9, -0.15, 4.55), 0.03, n=4)
    limb("dark", (-0.9, -0.15, 4.5), (-0.9, -0.15, 3.35), 0.02, n=4)
    cone("steel", (-0.9, -0.15, 3.3), 0.24, 0.1, 0.18, n=8)
    for a in range(3):
        t = a * 2 * PI / 3 + 0.4
        path("steel", [(-0.9 + 0.2 * C(t), -0.15 + 0.2 * SN(t), 3.25), (-0.9 + 0.5 * C(t), -0.15 + 0.5 * SN(t), 2.95), (-0.9 + 0.4 * C(t), -0.15 + 0.4 * SN(t), 2.6)], 0.045, 0.02)
    # what the claw is holding used to be somebody's front door
    box("plaster", (-0.9, -0.15, 2.55), (0.9, 0.14, 0.75), rot=(0.1, 0.3, 0.2))
    box("wood", (-0.88, -0.25, 2.55), (0.36, 0.08, 0.6), rot=(0.1, 0.3, 0.2))
    box("wood", (-0.98, -0.23, 2.92), (0.95, 0.12, 0.1), rot=(0.1, 0.3, 0.2))
    # sorted heap: the word sorted is doing a lot of work
    rnd = random.Random(3)
    for i in range(20):
        a, r = rnd.uniform(0, 2 * PI), rnd.uniform(0, 0.8)
        box(("rust", "grey", "steel", "dark", "wood", "rust")[i % 6], (1.35 + r * C(a), -0.65 + r * 0.7 * SN(a), 0.2 + (0.85 - r) * 0.75), (rnd.uniform(0.25, 0.6), rnd.uniform(0.08, 0.3), rnd.uniform(0.1, 0.3)), rot=(rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0, 3)))
    wheel("bark", (1.05, -1.2, 0.5), 0.36, "y")
    limb("steel", (-1.95, -0.45, 1.15), (-1.75, -0.45, 1.15), 0.05)   # the Crank
    wheel("steel", (-2.0, -0.45, 1.15), 0.42, "x", 2)
    limb("red", (-2.3, -0.75, 1.42), (-2.0, -0.75, 1.42), 0.05)
    limb("bark", (2.2, -0.3, 0.1), (2.25, -0.3, 1.9), 0.05)
    box("woodlight", (2.2, -0.36, 1.65), (0.75, 0.05, 0.4), rot=(0, -0.12, 0))
    ball("bone", (2.2, -0.36, 2.0), 0.13, sub=1)
    gob((-2.2, -1.1, 0.1), turn=2.7, body="side_color", right=(-0.35, -0.4, 1.0), left=(0.35, -0.4, 1.0))
    gob((0.3, -1.6, 0.1), turn=0.3, body="brown", left=(0.45, -0.2, 1.3))


# --- Unresting

def dead(left=(0.3, -0.35, 1.1), right=(-0.3, 0.3, 1.0), hat=None, stride=0.3):
    skull(1.55, r=0.19)
    limb("bone", (0, 0, 0.8), (0, 0, 1.4), 0.045)
    for z, w in ((1.32, 0.23), (1.2, 0.25), (1.08, 0.22)):
        ring("bone", (0, -0.02, z), w * 0.75, 0.026, n=8)
    box("bone", (0, 0, 0.8), (0.26, 0.16, 0.12))
    for s in (1, -1):
        path("bone", [(0.09 * s, 0, 0.78), (0.1 * s, -stride * s * 0.8 - 0.05, 0.42), (0.1 * s, -stride * s, 0.05)], 0.045, 0.035)
        h = left if s > 0 else right
        path("bone", [(0.2 * s, 0, 1.34), ((0.2 * s + h[0]) / 2 + 0.06 * s, h[1] / 2, (1.3 + h[2]) / 2 - 0.05), h], 0.04, 0.03)
    if hat:
        cone(hat, (0, -0.02, 1.75), 0.21, 0.24, 0.12, n=9)
        box("black", (0, -0.2, 1.69), (0.3, 0.16, 0.03))
        box(hat, (0, -0.02, 1.1), (0.4, 0.26, 0.5))


@model(4.6)
def unresting_dead_wheel():
    cone("moss", (0, 0.2, 0.05), 2.7, 2.6, 0.1, n=13)
    box("stonedark", (0, 0.25, 0.16), (4.2, 2.6, 0.2))
    # the chapel behind, with the works in it
    box("stone", (0.3, 1.25, 1.3), (3.0, 0.8, 2.2))
    prism("stonedark", (0.3, 1.25, 2.4), 3.3, 1.0, 1.5)
    ring("stonelight", (0.3, 0.72, 3.0), 0.26, 0.05, (R90, 0, 0), 12)
    limb("glow_green", (0.3, 0.76, 3.0), (0.3, 0.72, 3.0), 0.22, n=10)
    # the wheel, open at the front
    cz, R = 2.0, 1.62
    for y in (-0.75, 0.35):
        ring("wood", (0, y, cz), R, 0.07, (R90, 0, 0), 20)
    for i in range(20):
        t = i * PI / 10
        box("woodlight" if i % 3 else "wood", (R * C(t), -0.2, cz + R * SN(t)), (0.06, 1.12, 0.44), rot=(0, -t, 0))
    for i in range(4):
        t = i * PI / 4 + 0.39
        limb("bark", (R * C(t), 0.38, cz + R * SN(t)), (-R * C(t), 0.38, cz - R * SN(t)), 0.06, n=5)
    limb("dark", (0, -0.1, cz), (0, 0.8, cz), 0.13, n=10)
    limb("steel", (0, -0.16, cz), (0, -0.1, cz), 0.17, n=10)
    for x in (-0.95, 0.95):   # cradle
        limb("bark", (x * 2.0, -0.95, 0.25), (x * 1.72, -0.95, 1.1), 0.09)
        limb("bark", (x * 2.0, 0.55, 0.25), (x * 1.75, 0.55, 1.1), 0.09)
        limb("dark", (x * 1.75, -1.0, 1.05), (x * 1.75, 0.55, 1.05), 0.13, n=9)
    # the crew
    at((-0.42, -0.35, 0.54), dead, turn=-R90, k=0.78, hat="navy")
    at((0.35, -0.2, 0.52), dead, turn=-R90, k=0.78)
    # sparks: coils that carry the Power off
    for x in (-1.75, 1.75):
        limb("stonedark", (x, -1.15, 0.2), (x, -1.15, 0.9), 0.14, n=8)
        for i in range(3):
            ring("gold", (x, -1.15, 0.5 + i * 0.13), 0.16, 0.03, n=10)
        ball("glow_green", (x, -1.15, 1.06), 0.14, sub=1)
    path("dark", [(1.75, -1.15, 0.95), (2.1, -0.4, 1.4), (1.75, 0.85, 2.2)], 0.025, n=4)
    flag(-1.0, 0.8, 2.35, 0.36, 0.9)
    flag(1.62, 0.8, 2.35, 0.36, 0.9)
    for x, y, r in ((-2.25, -0.4, 0.1), (2.2, -0.9, -0.1), (2.35, 0.3, 0.05)):
        box("stonelight", (x, y, 0.32), (0.3, 0.12, 0.52), rot=(0.06, r, r * 3), top=0.8)
    # the clock-in table. Nobody has clocked out yet
    box("bark", (0.95, -1.15, 0.55), (0.65, 0.4, 0.07))
    for x in (0.7, 1.2):
        box("bark", (x, -1.15, 0.4), (0.06, 0.34, 0.3))
    box("paper", (0.95, -1.18, 0.6), (0.36, 0.26, 0.04), rot=(0, 0, 0.15))
    limb("bone", (1.17, -1.1, 0.58), (1.17, -1.1, 0.72), 0.03)


# --- Mycelate

@model(3.9)
def mycelate_common_stomach():
    cone("purple", (0, 0, 0.05), 2.8, 2.7, 0.1, n=15)
    for i, (x, y, t) in enumerate(circle(11, 1.5, 0.15)):
        k = 1.65 if i % 2 else 1.8
        path("bone", [(x * 0.5, y * 0.5, 0.5), (x, y, 0.16), (x * k, y * k, 0.06)], 0.13, 0.035)
    ball("pink", (0, 0.15, 1.05), (1.35, 1.25, 1.0), sub=3)
    for i, (x, y, t) in enumerate(circle(9, 1.0, 0.0)):   # ribs that squeeze
        path("cloth", [(x * 1.2, 0.15 + y * 1.1, 0.45), (x * 1.38, 0.15 + y * 1.28, 1.05), (x * 1.05, 0.15 + y * 0.98, 1.75)], 0.07, 0.05)
    cone("cloth", (0, 0.15, 1.95), 0.98, 1.2, 0.35, n=13)
    ring("mush", (0, 0.15, 2.12), 1.17, 0.15, n=15)
    cone("black", (0, 0.15, 2.09), 1.07, 1.07, 0.1, n=13)
    cone("glow_green", (0, 0.15, 2.13), 1.0, 1.0, 0.05, n=13)
    # today's menu, half gone
    crate((-0.5, -0.15, 2.0), 0.44, "wood", 0.5)
    limb("bark", (0.05, 0.1, 2.0), (0.35, -0.2, 2.75), 0.14, n=8)
    limb("woodlight", (0.35, -0.2, 2.75), (0.36, -0.21, 2.77), 0.11, n=8)
    sack((-0.1, -0.5, 2.05), 0.22)
    box("steel", (0.6, 0.25, 2.2), (0.42, 0.18, 0.14), rot=(0.3, -0.6, 0.4))
    ball("rust", (0.05, 0.6, 2.2), 0.2, sub=1)
    wheel("bark", (-0.35, 0.65, 2.35), 0.34, "y")
    # big cap that shades it
    path("cloth", [(1.1, 0.95, 0.2), (1.35, 1.05, 1.8), (0.95, 0.95, 3.0)], 0.3, 0.2, n=9)
    cap("mush", 3.25, 1.15, 0.52, 9, y=0.9, x=0.85)
    # what comes back out: Spores, in bladders on the network
    for x, y, r in ((-1.85, -0.75, 0.36), (-1.2, -1.5, 0.42), (-0.2, -1.75, 0.34)):
        cone("cloth", (x, y, 0.2), r * 0.6, r * 0.45, 0.3, n=8)
        ball("claylight", (x, y, 0.3 + r * 0.8), (r, r, r * 0.9))
        ball("glow_amber", (x - r * 0.35, y - r * 0.75, 0.3 + r * 0.85), (r * 0.35, r * 0.3, r * 0.35), sub=1)
        path("bone", [(x * 0.7, y * 0.7, 0.4), (x, y, 0.15)], 0.09)
    for x, y, h, r in ((1.75, -0.95, 0.75, 0.42), (2.05, -0.3, 0.5, 0.3), (1.3, -1.55, 0.45, 0.28)):
        cone("cloth", (x, y, h / 2), 0.14, 0.1, h, n=8)
        cap("side_color", h, r, r * 0.5, 5, y, x)
    def capling():
        cone("cloth", (0, 0, 0.35), 0.2, 0.16, 0.6, n=8)
        cap("mush", 0.72, 0.38, 0.22, 5)
        eyes("black", 0.08, -0.17, 0.5, 0.04)
        path("cloth", [(0.15, 0, 0.45), (0.35, -0.25, 0.5)], 0.05, mir=True)
        crate((0, -0.36, 0.42), 0.28)
    at((0.65, -1.6, 0.08), capling, turn=0.5)


# --- Combhold

@model(4.7)
def combhold_winter_comb():
    r = 0.52
    w, v = r * 3 ** 0.5, r * 1.5
    cone("bark", (0, 0.1, 0.06), 2.8, 2.65, 0.12, n=12)
    fills = {(0, 1): "cap", (0, 3): "logs", (1, 0): "honey", (1, 2): "low", (1, 3): "ore", (2, 1): "honey", (2, 2): "cap", (2, 4): "honey", (3, 0): "cap", (3, 2): "honey", (3, 3): "low", (4, 1): "cap", (4, 0): "honey", (4, 2): "honey"}
    rows = (4, 5, 4, 3, 2)
    for j, n in enumerate((5, 4, 5, 4, 3)):
        for i in range(n):
            x, z = (i - (n - 1) / 2) * w, 0.62 + j * v
            f = fills.get((j, i), ("honey", "cap", "low")[(i + j) % 3])
            cone("bee" if (i + j) % 2 else "clay", (x, 0.15, z), r * 1.02, r * 1.02, 1.1, (R90, 0, 0), 6)
            cone("beedark", (x, -0.4, z), r * 0.98, r * 0.98, 0.06, (R90, 0, 0), 6)
            if f == "cap":     # sealed with wax for the winter
                cone("claylight", (x, -0.46, z), r * 0.8, r * 0.72, 0.1, (R90, 0, 0), 6)
            elif f == "honey":
                cone("glow_amber", (x, -0.44, z), r * 0.78, r * 0.78, 0.04, (R90, 0, 0), 6)
                ball("sap", (x - 0.12, -0.47, z - 0.22), (0.16, 0.03, 0.1), sub=1)
            elif f == "low":
                cone("black", (x, -0.44, z), r * 0.78, r * 0.78, 0.04, (R90, 0, 0), 6)
                k = r * 0.76
                sheet("glow_amber", (x - k * 0.866, -0.475, z - k * 0.12), (x + k * 0.866, -0.475, z - k * 0.12), (x + k * 0.866, -0.475, z - k * 0.5), (x, -0.475, z - k), (x - k * 0.866, -0.475, z - k * 0.5))
            else:
                cone("black", (x, -0.44, z), r * 0.78, r * 0.78, 0.04, (R90, 0, 0), 6)
                for a in range(4):
                    px, pz = x - 0.18 + 0.12 * a, z - 0.2 + 0.13 * (a % 2)
                    if f == "logs":
                        limb("woodlight", (px, -0.38, pz), (px, -0.55, pz), 0.1, n=7)
                    else:
                        ball("rust", (px, -0.47, pz), 0.12, sub=1)
    # thick wax edges, melted where the sun reaches
    for s in (-1, 1):
        path("bee", [(2.5 * s, 0.15, 0.1), (2.62 * s, 0.15, 1.5), (2.15 * s, 0.15, 2.9), (1.45 * s, 0.15, 4.15), (0, 0.15, 4.55)], 0.26, 0.2, n=7)
        for x, z, h in ((2.35, 2.0, 0.5), (1.6, 3.6, 0.45), (0.75, 4.2, 0.4)):
            limb("bee", (x * s, -0.12, z), (x * s, -0.14, z - h), 0.11, 0.03, n=6)
    cone("side_color", (0, 0.15, 4.85), 0.75, 0.05, 0.6, n=6)
    for x in (-1.75, 1.75):
        flag(x, -0.62, 2.55, 0.34, 0.75)
    # the press
    cone("wood", (1.35, -1.25, 0.4), 0.42, 0.42, 0.6, n=10)
    ring("dark", (1.35, -1.25, 0.55), 0.43, 0.03, n=12)
    cone("glow_amber", (1.35, -1.25, 0.71), 0.36, 0.36, 0.04, n=10)
    limb("steel", (1.35, -1.25, 0.7), (1.35, -1.25, 1.45), 0.05)
    limb("bark", (0.95, -1.25, 1.45), (1.75, -1.25, 1.45), 0.05)
    for x, y in ((0.7, -1.35), (0.45, -1.05), (0.8, -0.95)):
        cone("sap", (x, y, 0.26), 0.13, 0.13, 0.28, n=6)
        cone("cloth", (x, y, 0.43), 0.15, 0.1, 0.06, n=6)
    def bee_with_jar():
        bee(1.1, 0.3)
        cone("sap", (0, -0.45, 1.0), 0.13, 0.16, 0.28, n=6)
        path("beedark", [(0.24, -0.05, 1.2), (0.12, -0.42, 1.05)], 0.05, mir=True)
    at((-1.0, -1.35, 0.1), bee_with_jar, turn=0.7, k=0.72, neck=(1.4, 0.84))
    at((-2.3, -0.75, 2.6), bee, 1.0, turn=1.9, k=0.6, neck=(1.1, 0.84))


# --- Windhoof

def horse_person(coat, skin, top, left, right, tail="bark", hair="bark"):
    centaur(coat, skin, top, left, right, tail)
    path(hair, [(0, -0.08, 2.18), (0, 0.12, 2.12), (0, 0.2, 1.8)], 0.11, 0.05)


@model(3.6)
def windhoof_rolling_market():
    box("wood", (0.7, 0, 0.95), (4.4, 1.7, 0.16))
    box("bark", (0.7, 0, 0.82), (4.5, 0.3, 0.14))
    for x in (-0.95, 0.7, 2.35):
        for y in (-0.98, 0.98):
            wheel("bark", (x, y, 0.55), 0.5, "y", 4)
        limb("dark", (x, -0.95, 0.55), (x, 0.95, 0.55), 0.06)
    # counter and shelves on the open side
    box("woodlight", (0.7, -0.72, 1.3), (3.9, 0.3, 0.1))
    box("side_color", (0.7, -0.84, 1.14), (3.9, 0.04, 0.24))
    box("wood", (0.7, 0.75, 1.75), (4.2, 0.1, 1.5))
    for z in (1.6, 2.1):
        box("woodlight", (0.7, 0.6, z), (4.0, 0.3, 0.06))
    for x in (-1.3, 0.05, 1.4, 2.7):
        limb("bark", (x, -0.78, 1.0), (x, -0.78, 2.65), 0.05)
        limb("bark", (x, 0.78, 1.0), (x, 0.78, 2.95), 0.05)
    # striped felt roof
    for i in range(8):
        m = "side_color" if i % 2 else "cloth"
        x0, x1 = -1.5 + i * 0.55, -1.5 + (i + 1) * 0.55
        sheet(m, (x0, 0.95, 2.8), (x1, 0.95, 2.8), (x1, 0.1, 3.3), (x0, 0.1, 3.3))
        sheet(m, (x0, 0.1, 3.3), (x1, 0.1, 3.3), (x1, -1.2, 2.62), (x0, -1.2, 2.62))
        sheet(m, (x0, -1.2, 2.62), (x1, -1.2, 2.62), ((x0 + x1) / 2, -1.22, 2.36))
    limb("bark", (-1.6, 0.1, 3.3), (3.0, 0.1, 3.3), 0.05)
    # Goods from four corners of the Map
    rnd = random.Random(2)
    for i in range(7):
        x = -1.0 + i * 0.58
        m = ("rust", "sap", "leaf", "purple", "red", "grey", "cloth")[i]
        cone("wood", (x, -0.72, 1.42), 0.15, 0.2, 0.16, n=8)
        for k in range(4):
            ball(m, (x + rnd.uniform(-0.1, 0.1), -0.72 + rnd.uniform(-0.08, 0.08), 1.54), 0.085, sub=1)
        for z in (1.63, 2.13):
            if (i + (z > 2)) % 3:
                barrel((x, 0.58, z), 0.12, 0.3)
            else:
                crate((x, 0.58, z), 0.28)
    ball("glow_amber", (-0.65, -0.85, 2.3), 0.1, sub=1)
    ball("glow_amber", (2.05, -0.85, 2.3), 0.1, sub=1)
    # price board
    limb("bark", (2.85, -0.7, 1.0), (2.85, -0.7, 3.5), 0.04)
    box("dark", (3.1, -0.72, 3.15), (0.75, 0.05, 0.5))
    for i in range(3):
        box("white", (3.05 - 0.05 * i, -0.76, 3.29 - i * 0.14), (0.5 - 0.1 * i, 0.02, 0.05))
    at((1.35, 0.05, 1.03), human, "skindark", "sap", "brown", (0.4, -0.45, 1.1), (-0.4, -0.35, 1.05), k=0.72, neck=(1.45, 0.86))
    # the team that pulls it
    for y in (-0.45, 0.45):
        limb("bark", (-1.4, y * 0.6, 0.9), (-3.5, y * 0.5, 0.95), 0.045)
    at((-2.5, -0.5, 0), horse_person, "horse", "skindark", "side_color", (0.35, -0.35, 1.45), (-0.35, -0.35, 1.45), turn=-R90, k=0.85, neck=(1.78, 0.88))
    at((-2.75, 0.5, 0), horse_person, "cloth", "skin", "brown", (0.35, -0.35, 1.45), (-0.35, -0.35, 1.45), "bark", "white", turn=-R90, k=0.85, neck=(1.78, 0.88))
    for y in (-0.5, 0.5):
        ring("brown", (-2.35, y, 1.15), 0.27, 0.04, (0, R90, 0), 10)
    person((0.35, -1.75, 0), turn=2.9, body="navy", right=(-0.3, -0.45, 1.3), k=0.72)


# --- Torrin

def giant(push=True):
    for s, st in ((1, 0.3), (-1, -0.35)):
        box("stonedark", (0.24 * s, st * 0.5, 0.7), (0.32, 0.36, 0.62), rot=(st * 0.7, 0, 0))
        box("stone", (0.25 * s, st, 0.25), (0.36, 0.5, 0.5), top=0.85)
    box("stone", (0, -0.12, 1.5), (0.82, 0.6, 1.2), rot=(0.22, 0, 0), top=1.25)
    box("stonelight", (0.05, -0.5, 1.6), (0.5, 0.12, 0.7), rot=(0.22, 0.08, 0))
    box("moss", (0, -0.22, 2.13), (1.0, 0.7, 0.1), rot=(0.22, 0, 0), top=0.85)
    box("stone", (0, -0.5, 2.3), (0.44, 0.46, 0.55), rot=(0.12, 0, 0), top=0.8)
    box("stonedark", (0, -0.7, 2.44), (0.46, 0.16, 0.12))
    ball("glow_amber", (0.11, -0.74, 2.32), 0.05, sub=1, mir=True)
    for s in (1, -1):
        box("stonedark", (0.62 * s, -0.25, 1.95), (0.36, 0.44, 0.46))
        limb("stone", (0.64 * s, -0.3, 1.85), (0.6 * s, -0.75, 1.42), 0.17, 0.19, n=6)
        ball("stonedark", (0.55 * s, -0.95, 1.35), 0.21, sub=1)
    box("side_color", (0, -0.02, 1.02), (0.9, 0.7, 0.16))
    limb("bark", (0, -0.4, 2.5), (0.05, -0.38, 2.8), 0.04)
    ball("leaf", (0.05, -0.38, 2.95), (0.3, 0.28, 0.22), sub=1)


@model(4.1)
def torrin_slow_mill():
    cone("moss", (0.25, 0.1, 0.06), 3.3, 3.15, 0.12, n=16)
    cone("stonedark", (0, 0, 0.2), 1.95, 1.9, 0.24, n=18)
    ring("stone", (0, 0, 0.36), 1.9, 0.17, n=20)
    cone("rust", (0, 0, 0.335), 1.75, 1.75, 0.05, n=16)
    rnd = random.Random(6)
    for i in range(17):
        t, r = rnd.uniform(0, 2 * PI), rnd.uniform(0.6, 1.55)
        ball(("rust", "sap", "stone", "glow_blue")[i % 4], (r * C(t), r * SN(t), 0.4), rnd.uniform(0.07, 0.15), sub=1)
    cone("stonedark", (0, 0, 0.6), 0.42, 0.34, 0.6, n=9)
    limb("bark", (0, 0, 0.6), (0, 0, 3.3), 0.17, 0.13, n=8)
    ring("side_color", (0, 0, 2.6), 0.17, 0.05, n=10)
    # the runner stone, axis pointing to the post, seen nearly face on
    a = Vector((-0.86, -0.52, 0)).normalized()
    def P(d, z=1.5):
        return (a.x * d, a.y * d, z)
    limb("stone", P(0.88), P(1.42), 1.15, n=16)
    limb("stonelight", P(1.40), P(1.46), 1.0, n=16)
    limb("dark", P(1.44), P(1.56), 0.24, n=8)
    n = Vector((-a.y, a.x, 0))
    for i in range(6):   # grooves
        t = i * PI / 3
        p = Vector(P(1.47)) + n * 0.34 * C(t) + Vector((0, 0, 0.34 * SN(t)))
        q = Vector(P(1.47)) + n * 0.92 * C(t + 0.3) + Vector((0, 0, 0.92 * SN(t + 0.3)))
        limb("stonedark", p, q, 0.045, n=4)
    limb("bark", P(1.6), (-a.x * 3.0, -a.y * 3.0, 1.5), 0.12, n=7)
    # the miller
    g = -a * 2.3 - n * 1.06
    at((g.x, g.y, 0.1), giant, turn=math.atan2(n.y, n.x) + R90, k=1.12)
    # roofless on purpose. Two standing stones and a lintel mark the way in
    for x, h in ((-2.15, 1.9), (-1.35, 2.1)):
        box("stone", (x, 1.7, h / 2), (0.42, 0.36, h), rot=(0, 0.03, 0.2), top=0.85)
    box("stonelight", (-1.75, 1.7, 2.12), (1.5, 0.5, 0.28), rot=(0, -0.05, 0.1), top=0.9)
    # Grist, sold by the sack to people one tenth of the size
    for x, y in ((1.55, -1.95), (1.95, -1.75), (1.8, -2.2)):
        sack((x, y, 0.1), 0.24)
    sack((1.75, -1.95, 0.5), 0.22)
    box("side_color", (1.55, -2.17, 0.32), (0.16, 0.03, 0.16))
    person((1.05, -2.3, 0.05), turn=0.9, body="navy", k=0.72, left=(0.3, -0.45, 1.1), right=(-0.3, -0.45, 1.1))


# --- Diorama: the goblins have bought somebody's bankruptcy

def ground(m, w, d, h=0.4, seed=1, edge="earthdark"):
    rnd = random.Random(seed)
    nx, ny = 22, 15
    v, f = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            e = i in (0, nx) or j in (0, ny)
            v.append(((i / nx - 0.5) * w + (rnd.uniform(-0.18, 0.18) if e else rnd.uniform(-0.1, 0.1)),
                      (j / ny - 0.5) * d + (rnd.uniform(-0.18, 0.18) if e else rnd.uniform(-0.1, 0.1)), h + rnd.uniform(-0.05, 0.04)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            f.append((a, a + 1, a + nx + 2, a + nx + 1))
    def add(name, verts, faces, mm):
        me = bpy.data.meshes.new(name)
        me.from_pydata(verts, [], faces)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(mm))
    add("top", v, f, m)
    loop = [i for i in range(nx + 1)] + [j * (nx + 1) + nx for j in range(1, ny + 1)] + [ny * (nx + 1) + i for i in range(nx - 1, -1, -1)] + [j * (nx + 1) for j in range(ny - 1, 0, -1)]
    ring_v = [v[i] for i in loop] + [(v[i][0] * 0.985, v[i][1] * 0.98, 0) for i in loop]
    k = len(loop)
    add("skirt", ring_v, [(i, i + k, (i + 1) % k + k, (i + 1) % k) for i in range(k)], edge)


def bakery():
    """A closed bakery, on its way to being something else."""
    box("stone", (0, 0, 0.12), (2.0, 1.5, 0.24))
    box("plaster", (0, 0, 0.8), (1.8, 1.3, 1.15))
    for x in (-0.88, 0, 0.88):
        box("wood", (x, -0.67, 0.8), (0.1, 0.06, 1.15))
    for z in (0.3, 1.32):
        box("wood", (0, -0.67, z), (1.9, 0.07, 0.1))
        box("wood", (-0.92, 0, z), (0.07, 1.35, 0.1))
    box("bark", (0.42, -0.68, 0.65), (0.46, 0.04, 0.8))
    box("black", (-0.44, -0.68, 0.85), (0.45, 0.04, 0.45))
    for r in (0.6, -0.6):
        box("woodlight", (-0.44, -0.72, 0.85), (0.65, 0.03, 0.09), rot=(0, r, 0))
    prism("slate", (0, 0, 1.36), 1.75, 2.1, 0.75, R90)
    box("stone", (0.55, 0.3, 1.9), (0.32, 0.32, 0.9))
    box("paper", (0.42, -0.72, 0.8), (0.24, 0.02, 0.3), rot=(0, 0.1, 0))


@scene
def breakers_yard_at_work():
    G = 0.4
    ground("earth", 14, 10, G, 8)
    rnd = random.Random(12)
    for i in range(9):
        x, y = rnd.uniform(-6.3, 6.3), rnd.uniform(-4.5, 4.3)
        ball("moss", (x, y, G), (rnd.uniform(0.5, 1.0), rnd.uniform(0.35, 0.7), 0.07), sub=1)
    # crusher, big
    at((-3.4, 1.4, G), crusher, k=2.0)
    path("dark", [(-4.6, 2.9, G + 1.5), (-4.7, 3.0, G + 4.0), (-4.2, 3.1, G + 4.5), (-4.3, 3.1, G + 5.4)], 0.26)
    cone("rust", (-4.3, 3.1, G + 5.5), 0.36, 0.28, 0.3, n=9)
    for x, z, r in ((-4.3, 6.3, 0.34), (-4.0, 6.85, 0.45), (-3.5, 7.4, 0.55)):
        ball("dark", (x, 3.1, z + G - 0.4), (r, r * 0.9, r * 0.8), sub=1)
    for x in (-3.9, -3.3, -2.8):   # it is Cranked, and it shows
        cone("glow_red", (x, 0.02, G + 0.72), 0.12, 0.0, 0.5, n=5)
    # crane, right back
    cx, cy = 2.6, 2.7
    for x in (-0.65, 0.65):
        for y in (-0.65, 0.65):
            limb("rust", (cx + x, cy + y, G), (cx + x * 0.55, cy + y * 0.55, 6.6), 0.1, 0.08, n=5)
    for i in range(6):
        z, k = G + 0.3 + i * 0.95, 1 - i * 0.07
        limb("grey", (cx - 0.65 * k, cy - 0.65 * k, z), (cx + 0.62 * k, cy - 0.62 * k, z + 0.9), 0.05, n=4)
        limb("grey", (cx - 0.65 * k, cy + 0.62 * k, z), (cx - 0.62 * k, cy - 0.62 * k, z + 0.9), 0.05, n=4)
    box("wood", (cx, cy, 6.7), (1.6, 1.5, 0.16), rot=(0, 0.03, 0))
    box("side_color", (cx + 0.2, cy + 0.1, 7.25), (1.0, 1.0, 1.0), rot=(0, 0.05, 0.1))
    box("black", (cx - 0.1, cy - 0.43, 7.3), (0.5, 0.06, 0.5), rot=(0, 0.05, 0.1))
    tip = Vector((-0.55, 0.35, 7.9))
    limb("rust", (cx - 0.2, cy - 0.3, 7.0), tip, 0.15, 0.1, n=5)
    limb("grey", (cx - 0.2, cy - 0.2, 7.8), tip, 0.05, n=4)
    limb("dark", (cx + 0.6, cy + 0.5, 7.6), (cx + 1.5, cy + 0.9, 7.2), 0.08)
    box("stone", (cx + 1.5, cy + 0.9, 6.9), (0.7, 0.6, 0.7), rot=(0.1, 0.1, 0.3))
    hook = Vector((tip.x, tip.y, 6.7))
    limb("dark", tip, hook, 0.035, n=5)
    cone("steel", (hook.x, hook.y, hook.z), 0.2, 0.1, 0.22, n=8)
    before = set(bpy.data.objects)
    at((hook.x, hook.y, 3.15), bakery, turn=0.35, k=1.05)
    tilt = Matrix.Translation(hook) @ Matrix.Rotation(-0.16, 4, "Y") @ Matrix.Rotation(0.08, 4, "X") @ Matrix.Translation(-hook)
    corners = [Vector((hook.x + x, hook.y + y, 3.25)) for x, y in ((-0.77, -1.13), (1.31, -0.37), (0.77, 1.13), (-1.31, 0.37))]
    for c in corners:
        e = Vector((hook.x + (c.x - hook.x) * 1.12, hook.y + (c.y - hook.y) * 1.04, 4.56))
        path("dark", [hook, e, c], 0.03, n=4)
    for o in set(bpy.data.objects) - before:
        o.matrix_basis = tilt @ o.matrix_basis
    for i in range(6):   # bits that did not wait
        box(("plaster", "wood", "stone")[i % 3], (hook.x + rnd.uniform(-1, 1), hook.y + rnd.uniform(-0.8, 0.3), rnd.uniform(1.2, 2.9)), (0.2, 0.12, 0.14), rot=(i, i * 2, i))
    # where it stood
    box("stonedark", (0.1, -0.9, G + 0.03), (2.7, 2.0, 0.1), rot=(0, 0, 0.35))
    box("earthdark", (0.1, -0.9, G + 0.08), (2.2, 1.55, 0.06), rot=(0, 0, 0.35))
    limb("bark", (1.75, -1.35, G), (1.75, -1.35, G + 1.3), 0.05)
    box("paper", (1.75, -1.42, G + 1.1), (0.95, 0.05, 0.5), rot=(0, 0.06, 0))
    box("red", (1.75, -1.46, G + 1.1), (0.8, 0.03, 0.12), rot=(0, 0.35, 0))
    # Scrap, coming out hot, and the heap
    for i in range(46):
        a, r = rnd.uniform(0, 2 * PI), rnd.uniform(0, 1.7) ** 0.95
        box(("rust", "grey", "steel", "dark", "wood", "rust", "side_color" if i == 6 else "grey")[i % 7], (4.6 + r * C(a), -0.6 + r * 0.8 * SN(a), G + 0.12 + max(0, 1.65 - r) * 0.8), (rnd.uniform(0.4, 1.0), rnd.uniform(0.12, 0.45), rnd.uniform(0.14, 0.45)), rot=(rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0, 3)))
    wheel("bark", (3.6, -1.95, G + 0.55), 0.5, "y", 4)
    gearwheel("steel", (5.4, -1.75, G + 0.5), 0.45, 0.3)
    for x, y, m in ((-3.7, -0.7, "glow_red"), (-3.2, -0.9, "rust"), (-2.7, -0.65, "rust"), (-3.5, -1.2, "grey")):
        box(m, (x, y, G + 0.16), (0.55, 0.4, 0.26), rot=(0, 0, x * 2), top=0.8)
    # the Crank: one turns it, one is asking whether it should be off by now
    limb("steel", (-5.55, 0.7, G + 1.5), (-4.95, 0.7, G + 1.5), 0.08)
    wheel("steel", (-5.6, 0.7, G + 1.5), 0.8, "x", 3)
    limb("red", (-6.15, 0.15, G + 1.6), (-5.6, 0.15, G + 1.6), 0.08)
    gob((-5.95, -0.45, G), turn=2.9, body="side_color", left=(0.35, -0.45, 1.25), right=(-0.35, -0.45, 1.25), k=1.0)
    gob((-5.0, -1.7, G), turn=2.2, body="brown", left=(0.45, -0.1, 1.55), right=(-0.45, -0.1, 1.55), k=1.0)
    gob((-1.5, -2.9, G), turn=2.6, body="purple", left=(0.4, -0.35, 1.5), right=(-0.5, -0.2, 0.8), k=1.0)   # the one directing
    limb("side_color", (-1.95, -2.75, G + 1.4), (-1.9, -2.75, G + 1.9), 0.03)
    def loaded():
        goblin("brown", "dark", (0.35, 0, 1.5), (-0.35, 0, 1.5), 1.0)
        box("grey", (0, 0.05, 1.72), (1.2, 0.5, 0.16), rot=(0, 0.1, 0))
        box("rust", (0.1, 0.05, 1.88), (0.8, 0.4, 0.18), rot=(0, -0.1, 0.3))
    at((2.6, -2.9, G), loaded, turn=1.2, k=1.0, neck=(0.92, 0.8))
    at((3.9, -3.3, G), loaded, turn=1.4, k=0.95, neck=(0.92, 0.8))
    gob((cx + 0.35, cy - 0.35, 6.78), turn=-0.6, body="brown", left=(0.4, -0.3, 1.35), k=0.8)
    # the former baker, with what he was allowed to keep
    person((0.6, -3.7, G), turn=2.9, body="plaster", left=(0.3, -0.4, 1.0), right=(-0.3, -0.4, 1.0), k=0.92)
    sack((1.15, -3.75, G), 0.24)
    crate((1.6, -3.55, G), 0.45)
    logs((-5.3, -3.7, G), 3, 0.2, 1.7)


run(__file__)
