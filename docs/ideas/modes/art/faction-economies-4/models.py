import sys
from contextlib import contextmanager
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Euler, Matrix

colour("grass", "6d7d45")
colour("dirt", "8a6a48")
colour("ink", "23212c")
colour("sack", "b59a6b")


@contextmanager
def at(x=0, y=0, z=0, turn=0.0, k=1.0, tilt=(0, 0)):
    """Moves, turns and scales everything made inside it."""
    old = set(bpy.data.objects)
    yield
    bpy.context.view_layer.update()
    m = Matrix.Translation((x, y, z)) @ Euler((tilt[0], tilt[1], turn)).to_matrix().to_4x4() @ Matrix.Scale(k, 4)
    for o in set(bpy.data.objects) - old:
        o.data.transform(m @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    kit._necks.clear()


def person(x, y, body, z=0, turn=0.0, k=0.62, left=(0.42, -0.35, 1.0), right=(-0.42, -0.35, 1.0), skin="skin", hair="brown", legs="brown"):
    with at(x, y, z, turn, k):
        human(skin, body, legs, left, right, head=0.24)
        ball(hair, (0, 0.06, 1.8), (0.25, 0.24, 0.2), sub=1)


def golem(x, y, z=0, turn=0.0, k=1.0, m="clay", left=(0.55, -0.2, 0.7), right=(-0.55, -0.2, 0.7)):
    with at(x, y, z, turn, k):
        box("claydark", (0.2, 0, 0.27), (0.27, 0.3, 0.54), top=0.85, mir=True)
        box(m, (0, 0, 0.92), (0.72, 0.44, 0.78), top=1.2)
        box("claylight", (0, -0.03, 1.5), (0.44, 0.4, 0.4), top=0.9)
        eyes("glow_amber", 0.1, -0.23, 1.54, 0.05)
        for h in (left, right):
            s = 1 if h[0] > 0 else -1
            path(m, [(0.44 * s, 0, 1.2), (0.6 * s, h[1] / 2, (1.2 + h[2]) / 2), h], 0.13, 0.12)
            ball("claydark", h, 0.16, sub=1)


def cube(m, x, y, z, s, seed=0):
    r = random.Random(seed)
    box(m, (x, y, z), (s, s, s), rot=(r.uniform(-.5, .5), r.uniform(-.5, .5), r.uniform(0, 1.5)))


def crate(x, y, z, s=0.4, turn=0.0, m="wood"):
    with at(x, y, z, turn):
        box(m, (0, 0, s / 2), (s, s, s))
        for sz in (0.08, 0.92):
            box("bark", (0, 0, s * sz), (s * 1.06, s * 1.06, s * 0.12))


def wheel(m, x, y, r, d=0.1, z=None, spokes=True):
    """A wheel that rolls along X."""
    z = r if z is None else z
    ring(m, (x, y, z), r - 0.05, 0.055, (PI / 2, 0, 0), 12)
    limb(m, (x, y - d / 2, z), (x, y + d / 2, z), 0.08, n=8)
    for a in range(3 if spokes else 0):
        t = a * PI / 3
        limb(m, (x - r * .9 * C(t), y, z - r * .9 * SN(t)), (x + r * .9 * C(t), y, z + r * .9 * SN(t)), 0.028, n=4)


def cart(x, y, turn=0.0, k=1.0, wood="wood", dark="bark", load="crates", side="side_color"):
    """A two-wheeled Cart about 2 long; its shafts point to -X."""
    with at(x, y, 0, turn, k):
        box(wood, (0.1, 0, 0.55), (1.5, 0.85, 0.1))
        box(wood, (0.1, -0.42, 0.75), (1.5, 0.06, 0.32))
        box(wood, (0.1, 0.42, 0.75), (1.5, 0.06, 0.32))
        box(side, (0.1, -0.46, 0.76), (0.7, 0.03, 0.2))
        for yy in (-0.55, 0.55):
            wheel(dark, 0.2, yy, 0.45)
            limb(dark, (-0.6, yy * 0.7, 0.6), (-1.6, yy * 0.6, 0.72), 0.045)
        if load == "crates":
            crate(-0.2, 0, 0.6, 0.55, 0.1); crate(0.45, 0.05, 0.6, 0.48, -0.15); crate(0.1, 0, 1.12, 0.38, 0.4)
        elif load == "logs":
            for yy, z in ((-0.25, 0.75), (0.02, 0.75), (0.28, 0.75), (-0.12, 0.98), (0.15, 0.98)):
                limb("bark", (-0.7, yy, z), (0.95, yy, z), 0.14, n=7)
                limb("woodlight", (-0.72, yy, z), (-0.7, yy, z), 0.11, n=7)
        elif load:
            box(load, (0.1, 0, 0.85), (1.0, 0.6, 0.5))


def pine(x, y, h=3.0, m="leafdark"):
    limb("bark", (x, y, 0), (x, y, h * 0.4), h * 0.045)
    for i in range(3):
        cone(m, (x, y, h * (0.4 + i * 0.22)), h * (0.24 - i * 0.05), 0.02, h * 0.36, rot=(0, 0, i + x), n=7)


@model(3.3)
def kilnborn_mould_yard():
    disc("claydark", (0, 0, 0.07), 2.5, 0.14, 11)
    disc("clay", (0, -0.1, 0.17), 1.5, 0.1, 10)
    # The mould: two halves standing open like a book, the shape of a golem hollow in each.
    for s in (1, -1):
        with at(0.12 * s, 0.75, 0.2, -0.5 * s):
            box("stonelight", (0.68 * s, 0, 1.15), (1.36, 0.42, 2.3))
            for z in (0.3, 2.0):
                box("dark", (0.68 * s, 0, z), (1.42, 0.48, 0.13))
            for loc, size in (((0.68, 1.9), (0.42, 0.34)), ((0.68, 1.3), (0.72, 0.72)), ((0.24, 1.2), (0.2, 0.75)), ((1.12, 1.2), (0.2, 0.75)), ((0.5, 0.6), (0.27, 0.66)), ((0.86, 0.6), (0.27, 0.66))):
                box("bark", (loc[0] * s, -0.215, loc[1]), (size[0], 0.05, size[1]))
    golem(-0.35, -0.8, 0.2, -0.15, 0.92, left=(0.72, -0.3, 1.15), right=(-0.6, -0.35, 0.65))
    # Gantry with a wheel that closes the mould.
    for x in (-1.75, 1.75):
        limb("bark", (x, 1.35, 0), (x * 0.86, 1.1, 3.1), 0.12)
        limb("bark", (x, 0.5, 0), (x * 0.86, 1.05, 3.0), 0.09)
    limb("wood", (-1.95, 1.08, 3.1), (1.95, 1.08, 3.1), 0.13)
    box("side_color", (0, 0.92, 2.98), (1.2, 0.05, 0.42))
    wheel("woodlight", -1.25, 0.9, 0.42, z=3.1)
    for x in (-0.95, 0.95):
        limb("cloth", (x, 1.08, 3.0), (x, 0.3, 2.45), 0.03, n=4)
    # Shelf of spare parts.
    with at(1.45, -0.85, 0.14, -0.35, 0.9):
        for x in (-0.55, 0.55):
            box("bark", (x, 0, 0.65), (0.09, 0.45, 1.3))
        for z in (0.32, 0.82, 1.3):
            box("wood", (0, 0, z), (1.25, 0.5, 0.07))
        for x in (-0.35, 0.02, 0.37):
            box("claylight", (x, 0, 1.47), (0.26, 0.26, 0.26), top=0.9)
            ball("black", (x + 0.06, -0.13, 1.5), 0.03, sub=1); ball("black", (x - 0.06, -0.13, 1.5), 0.03, sub=1)
            limb("clay", (x, 0.12, 0.93), (x + 0.05, -0.26, 0.96), 0.09)
            box("claydark", (x, -0.02, 0.5), (0.2, 0.22, 0.3))
    # Tub of wet Old Clay.
    cone("wood", (-1.6, -0.85, 0.4), 0.55, 0.62, 0.6, n=11)
    ring("side_color", (-1.6, -0.85, 0.52), 0.61, 0.045, n=12)
    ball("clay", (-1.6, -0.85, 0.68), (0.5, 0.5, 0.26))
    limb("woodlight", (-1.5, -0.8, 0.7), (-1.15, -0.65, 1.55), 0.04)


@model(3.4)
def lingering_lost_property():
    disc("stonedark", (0, 0, 0.07), 2.2, 0.14, 9)
    disc("bark", (0, 0, 0.17), 1.85, 0.1, 9)
    with at(0, 0.5, 0.2, 0, 1, (0, 0.07)):
        box("bark", (0, 0, 1.5), (2.5, 0.9, 3.0))
        for i in range(5):
            box("wood", (-1.2 + i * 0.6, -0.43, 1.55), (0.09, 0.12, 2.9))
        for i in range(5):
            box("wood", (0, -0.43, 0.75 + i * 0.55), (2.5, 0.12, 0.08))
        for c in range(4):
            for r in range(4):
                x, z = -0.9 + c * 0.6, 1.02 + r * 0.55
                box("black", (x, -0.44, z), (0.5, 0.03, 0.46))
                n = (c * 3 + r * 5) % 8
                if n == 0: crate(x, -0.5, z - 0.22, 0.3, 0.3)
                elif n == 1: ball("rust", (x, -0.5, z - 0.05), 0.16, sub=1)
                elif n == 2: cone("steel", (x, -0.5, z - 0.08), 0.12, 0.16, 0.26, n=8)
                elif n == 3: box("wine", (x, -0.5, z - 0.1), (0.34, 0.2, 0.18)); box("paper", (x, -0.5, z + 0.03), (0.3, 0.18, 0.07))
                elif n == 4: ball("glow_green", (x + 0.08, -0.48, z + 0.02), 0.045, sub=1); ball("glow_green", (x - 0.08, -0.48, z + 0.02), 0.045, sub=1)
                elif n == 5: cone("dark", (x, -0.5, z - 0.1), 0.17, 0.12, 0.22, n=9)
                elif n == 6: limb("woodlight", (x - 0.18, -0.52, z - 0.18), (x + 0.16, -0.52, z + 0.16), 0.04); box("steel", (x + 0.15, -0.52, z + 0.14), (0.2, 0.08, 0.13), rot=(0, 0.78, 0))
                else: ring("gold", (x, -0.52, z - 0.02), 0.13, 0.03, (PI / 2, 0, 0), 10)
        prism("dark", (0, -0.05, 3.0), 1.4, 2.95, 0.7, PI / 2)
        box("dark", (0.85, 0.05, 3.6), (0.3, 0.3, 0.7))
        box("side_color", (0, -0.78, 2.9), (1.7, 0.06, 0.36))
        ball("paper", (-0.45, -0.84, 2.9), (0.1, 0.03, 0.1), sub=1); limb("paper", (-0.2, -0.83, 2.9), (0.6, -0.83, 2.9), 0.035)
    # Counter with a bell, and its clerk.
    box("wood", (0, -1.0, 0.95), (2.3, 0.55, 0.1))
    box("bark", (0, -0.95, 0.55), (2.1, 0.35, 0.72))
    for x in (-0.7, 0, 0.7):
        box("wood", (x, -1.14, 0.55), (0.5, 0.04, 0.5))
    ball("gold", (0.72, -1.05, 1.04), (0.14, 0.14, 0.12), sub=2)
    ball("gold", (0.72, -1.05, 1.18), 0.03, sub=1)
    box("paper", (0.15, -1.08, 1.02), (0.42, 0.3, 0.04), rot=(0, 0, 0.1))
    with at(-0.5, -0.55, 0.55, 0.0, 0.95):
        cone("spirit", (0, 0, 0.5), 0.12, 0.3, 0.9, n=8)
        ball("spirit", (0, -0.02, 1.2), (0.26, 0.25, 0.3))
        eyes("black", 0.09, -0.26, 1.24, 0.045)
        path("spirit", [(0.27, 0, 0.85), (0.5, -0.25, 0.75), (0.62, -0.5, 0.62)], 0.08, 0.06)
        path("spirit", [(-0.27, 0, 0.85), (-0.45, -0.2, 0.95), (-0.35, -0.42, 1.15)], 0.08, 0.06)
        cone("dark", (0, 0, 1.5), 0.27, 0.22, 0.14, n=9)
    # Things still on their way in.
    with at(-1.75, -0.5, 1.75, 0.4, 1, (0.3, 0.5)):
        wheel("wood", 0, 0, 0.42)
    with at(1.75, -0.75, 1.55, -0.6, 1, (0.2, -0.4)):
        box("wood", (0, 0, 0.35), (0.42, 0.42, 0.06)); box("wood", (0, 0.19, 0.68), (0.42, 0.05, 0.6))
        for a in (-.17, .17):
            limb("bark", (a, -.17, 0), (a, -.17, .35), 0.03); limb("bark", (a, .17, 0), (a, .17, .35), 0.03)
    crate(-1.65, -1.05, 0.55, 0.36, 0.5)
    for x, y, z in ((-1.75, -0.5, 1.2), (1.75, -0.75, 1.2), (-1.65, -1.05, 0.35)):
        ring("spirit", (x, y, z), 0.32, 0.035, (0.15, 0.1, 0), 12)


@model(3.7)
def somnari_dream_catcher():
    for x, y, r in ((0, 0.1, 1.2), (1.3, 0, 0.85), (-1.3, 0.1, 0.9), (0.7, -0.8, 0.8), (-0.75, -0.75, 0.85), (1.0, 0.8, 0.75), (-0.9, 0.85, 0.75)):
        ball("silk", (x, y, 0.12), (r, r * 0.8, 0.34))
    for s in (1, -1):
        path("bark", [(1.75 * s, 0.35, 0.1), (1.95 * s, 0.35, 1.8), (1.6 * s, 0.3, 3.3), (0.75 * s, 0.3, 4.1)], 0.13, 0.07)
        ball("glow_amber", (1.96 * s, 0.1, 1.75), 0.11, sub=1)
        limb("cloth", (0.75 * s, 0.3, 4.05), (0.6 * s, 0.2, 3.65), 0.02, n=4)
    cz, R = 2.5, 1.3
    ring("wood", (0, 0.2, cz), R, 0.09, (PI / 2, 0, 0), 20)
    inner = 0.33
    for i in range(10):
        a, b, c2 = i * PI / 5, (i + 1) * PI / 5, (i + 0.5) * PI / 5
        p = lambda r, t: (r * C(t), 0.2, cz + r * SN(t))
        limb("silk", p(R, a), p(0.95, c2), 0.022, n=4); limb("silk", p(0.95, c2), p(R, b), 0.022, n=4)
        limb("silk", p(0.95, c2), p(0.62, b), 0.02, n=4); limb("silk", p(0.62, b), p(0.95, c2 + PI / 5), 0.02, n=4)
        limb("silk", p(0.62, b), p(inner, c2), 0.018, n=4); limb("silk", p(0.62, a), p(inner, c2), 0.018, n=4)
    ring("gold", (0, 0.2, cz), inner, 0.04, (PI / 2, 0, 0), 12)
    # Dreams caught in the web.
    for x, z, k in ((-0.7, 2.95, 0.27), (0.55, 2.1, 0.24), (0.6, 3.1, 0.2)):
        ball("dream", (x, 0.02, z), (k, k * 0.7, k * 1.1)); path("dream", [(x, 0.1, z - k * .6), (x + 0.15, 0.3, z - k * 1.6), (x + 0.02, 0.4, z - k * 2.2)], k * 0.5, 0.02)
        for s in (-1, 1): ball("ink", (x + s * k * .35, 0.02 - k * 0.68, z + k * .2), 0.035, sub=1)
    # Feathers in the Side's colour, dripping into jars.
    for x in (-0.75, 0, 0.75):
        zt = cz - math.sqrt(R * R - x * x)
        limb("cloth", (x, 0.2, zt), (x, 0.05, 0.98 + 0.2), 0.015, n=4)
        ball("side_color", (x, 0.12, max(1.3, zt - 0.12)), (0.1, 0.035, 0.24), sub=1)
    box("wood", (0, -0.25, 0.6), (2.1, 0.6, 0.09))
    for x in (-0.9, 0.9):
        box("bark", (x, -0.25, 0.4), (0.1, 0.5, 0.4))
    for x, h in ((-0.75, 0.3), (0, 0.42), (0.75, 0.2)):
        cone("glow_violet", (x, -0.25, 0.65 + h / 2), 0.15, 0.15, h, n=9)
        cone("glass", (x, -0.25, 0.9), 0.19, 0.19, 0.5, n=9)
        ring("wood", (x, -0.25, 1.15), 0.15, 0.035, n=9)
    # A small dream carrying a full jar away.
    with at(-1.75, -0.85, 0.3, -0.3, 0.8):
        cone("dream", (0, 0, 0.4), 0.05, 0.28, 0.8, n=8); ball("dream", (0, 0, 1.0), 0.27)
        eyes("ink", 0.09, -0.25, 1.03, 0.04)
        path("dream", [(0.2, 0, 0.7), (0.32, -0.3, 0.62)], 0.07); path("dream", [(-0.2, 0, 0.7), (-0.02, -0.38, 0.62)], 0.07)
        cone("glow_violet", (0.15, -0.45, 0.72), 0.13, 0.13, 0.3, n=8)
    ball("purple", (1.45, -0.75, 0.55), (0.5, 0.32, 0.17)); ball("side_color", (1.4, -0.7, 0.78), (0.42, 0.28, 0.14))


@model(3.2)
def greyfall_grey_mill():
    rnd = random.Random(4)
    disc("dark", (0, 0, 0.06), 2.35, 0.12, 9)
    # Two towers of blocks hold the rollers.
    for s in (1, -1):
        for i in range(6):
            for j in range(2):
                z = 0.34 + i * 0.44
                box(rnd.choice(("nano", "stonedark", "stone")), (s * (1.35 + rnd.uniform(-.05, .05)), -0.3 + j * 0.62, z), (0.62, 0.6, 0.43), rot=(0, 0, rnd.uniform(-.05, .05)))
        box("side_color", (s * 1.35, -0.62, 1.72), (0.66, 0.06, 0.2))
        box("glow_blue", (s * 1.35, -0.63, 1.05), (0.12, 0.05, 0.42))
    for y, z in ((-0.32, 1.7), (0.42, 1.7)):
        limb("dark", (-1.1, y, z), (1.1, y, z), 0.3, n=10)
        for i in range(7):
            for a in range(5):
                t = a * 2 * PI / 5 + i * 0.5
                cone("steel", (-0.93 + i * 0.31, y + 0.36 * C(t), z + 0.36 * SN(t)), 0.09, 0.0, 0.22, rot=(t - PI / 2, 0, 0), n=4)
    # Hopper lips, and what goes in: a tree and a boulder.
    for y, r in ((-0.85, 0.55), (0.95, -0.55)):
        box("nano", (0, y, 2.25), (2.1, 0.12, 0.75), rot=(r, 0, 0))
    limb("bark", (-0.35, 0.05, 1.9), (-0.75, 0.15, 3.35), 0.17, 0.12, n=7)
    for x, y, z, r in ((-0.85, 0.2, 3.65, 0.5), (-0.5, 0.0, 3.4, 0.36), (-1.1, 0.0, 3.35, 0.34)):
        ball("leafdark", (x, y, z), (r, r, r * 0.8), sub=1)
    ball("stonelight", (0.5, 0.05, 2.35), (0.42, 0.4, 0.38), sub=1)
    ball("clay", (0.9, 0.1, 2.75), 0.17, sub=1)
    # Mass pours out below and starts to be something.
    box("black", (0, -0.35, 0.75), (1.9, 0.5, 1.1))
    for i in range(46):
        t = i / 45
        cube(rnd.choice(("nano", "stone", "steel", "stonedark")), rnd.uniform(-.75, .75) * (0.8 + t * 0.7), -0.65 - t * 1.25, max(0.12, 0.95 * (1 - t) ** 1.5 + rnd.uniform(-.05, .3) * (1 - t * .6)), rnd.uniform(0.14, 0.26), i)
    for i in range(5):
        cube("glow_blue", rnd.uniform(-.8, .8), -0.95 - i * 0.14, 0.6 - i * 0.07, 0.11, 60 + i)
    # A shape forming out of the flow: a Shardling with a crate.
    with at(1.75, -1.3, 0.12, 0.1, 1.25):
        for i, (x, y, z, s) in enumerate(((-.14, 0, .1, .17), (.14, 0, .1, .17), (-.12, 0, .3, .17), (.12, 0, .3, .17), (0, 0, .52, .3), (0, 0, .75, .26), (0, -.03, 1.0, .22), (.26, -.12, .62, .14), (-.26, -.12, .62, .14))):
            cube("stone" if i % 2 else "nano", x, y, z, s, i)
        box("glow_blue", (0, -0.17, 1.03), (0.2, 0.05, 0.06))
    for i in range(6):
        cube("nano", 1.35 + rnd.uniform(-.3, .3), rnd.uniform(-.4, .4), 3.05 + i * 0.13, 0.13, 90 + i)


@model(3.0)
def gambit_chess_clock():
    for i in range(6):
        for j in range(5):
            box("bone" if (i + j) % 2 else "black", (-1.75 + i * 0.7, -1.4 + j * 0.7, 0.07), (0.69, 0.69, 0.14))
    box("wood", (0, 0, 0.0), (4.45, 3.7, 0.1))
    # Case.
    box("black", (0, 0.45, 1.25), (3.5, 1.1, 2.2), top=0.94)
    box("bark", (0, 0.42, 0.25), (3.75, 1.35, 0.24))
    box("bark", (0, 0.45, 2.38), (3.5, 1.2, 0.14))
    for s, h in ((1, 0.8), (-1, -0.5)):
        x = 0.85 * s
        limb("bone", (x, -0.12, 1.5), (x, -0.16, 1.5), 0.66, n=20)
        ring("gold", (x, -0.15, 1.5), 0.68, 0.06, (PI / 2, 0, 0), 20)
        for a in range(12):
            t = a * PI / 6
            box("dark", (x + 0.54 * SN(t), -0.18, 1.5 + 0.54 * C(t)), (0.05, 0.03, 0.12), rot=(0, t, 0))
        limb("dark", (x, -0.2, 1.5), (x + 0.42 * SN(h), -0.2, 1.5 + 0.42 * C(h)), 0.035, 0.015)
        limb("dark", (x, -0.2, 1.5), (x + 0.3 * SN(h * 4), -0.2, 1.5 + 0.3 * C(h * 4)), 0.045, 0.02)
        ball("gold", (x, -0.21, 1.5), 0.07, sub=1)
        up = s > 0
        limb("steel", (x, 0.45, 2.4), (x, 0.45, 2.95 if up else 2.62), 0.1, n=8)
        limb("bone" if up else "ink", (x, 0.45, 2.95 if up else 2.6), (x, 0.45, 3.13 if up else 2.78), 0.36, 0.33, n=12)
        limb("side_color", (x, 0.45, 2.93 if up else 2.58), (x, 0.45, 2.98 if up else 2.63), 0.38, n=12)
    box("red", (0.85, -0.24, 2.02), (0.16, 0.03, 0.12)); limb("dark", (0.76, -0.22, 1.9), (0.76, -0.22, 2.1), 0.02)
    box("side_color", (0, -0.12, 1.45), (0.16, 0.06, 1.4))
    door(-0.2, 0.5, 0.75, "gold", z=0.32, t=0.05)

    def pawn(x, y, m, k=1.0):
        with at(x, y, 0.14, 0, k):
            disc("side_color", (0, 0, 0.05), 0.24, 0.05, 10); disc(m, (0, 0, 0.11), 0.24, 0.12, 10)
            cone(m, (0, 0, 0.4), 0.18, 0.08, 0.5, n=9); disc(m, (0, 0, 0.64), 0.15, 0.05, 9); ball(m, (0, 0, 0.8), 0.15)
    pawn(0.7, -1.4, "bone"); pawn(1.4, -0.7, "ink"); pawn(0, -1.4, "ink")
    # A knight on the pressed side.
    with at(-1.4, -1.4, 0.14, 0.5, 1.15):
        disc("side_color", (0, 0, 0.05), 0.26, 0.05, 10); disc("bone", (0, 0, 0.12), 0.26, 0.12, 10)
        cone("bone", (0, 0, 0.32), 0.2, 0.13, 0.35, n=9)
        box("bone", (0, 0.03, 0.62), (0.17, 0.26, 0.45), rot=(0.25, 0, 0), top=0.8)
        box("bone", (0, -0.14, 0.85), (0.15, 0.4, 0.17), rot=(0.35, 0, 0), top=0.8)
        cone("bone", (0.05, 0.08, 1.0), 0.04, 0, 0.14, n=4, mir=True)
        ball("black", (0.08, -0.12, 0.9), 0.025, sub=1, mir=True)


@model(3.4)
def fablefolk_story_press():
    disc("moss", (0, 0, 0.06), 2.6, 0.12, 11)
    # Stands on two big books.
    box("wine", (0, 0.35, 0.3), (2.6, 1.9, 0.42)); box("paper", (0.03, 0.31, 0.3), (2.56, 1.9, 0.32))
    box("navy", (0.05, 0.4, 0.65), (2.3, 1.6, 0.3), rot=(0, 0, 0.06)); box("paper", (0.08, 0.36, 0.65), (2.26, 1.6, 0.21), rot=(0, 0, 0.06))
    for x in (-0.95, 0.95):
        box("wood", (x, 0.4, 2.1), (0.26, 0.36, 2.7)); box("bark", (x, 0.4, 0.95), (0.4, 0.8, 0.3))
    box("bark", (0, 0.4, 3.3), (2.5, 0.5, 0.34)); box("bark", (0, 0.4, 2.62), (1.9, 0.4, 0.22))
    limb("woodlight", (0, 0.4, 1.7), (0, 0.4, 3.75), 0.15, n=10)
    for i in range(7):
        ring("bark", (0, 0.4, 2.0 + i * 0.09 if i < 5 else 2.85 + (i - 5) * 0.13), 0.16, 0.025, (0.12, 0, 0), 10)
    limb("wood", (-0.95, 0.0, 3.62), (0.95, 0.8, 3.62), 0.065); ball("side_color", (-0.95, 0.0, 3.62), 0.11, sub=1); ball("side_color", (0.95, 0.8, 3.62), 0.11, sub=1)
    box("dark", (0, 0.3, 1.66), (1.5, 1.05, 0.2)); box("bark", (0, 0.3, 0.98), (1.55, 1.2, 0.22))
    box("ink", (0, 0.3, 1.15), (1.35, 1.0, 0.1))
    # The page comes out as a long strip with pictures, over the front.
    pts = [(0.3, 1.24), (-0.55, 1.24), (-0.95, 1.05), (-1.15, 0.65), (-1.5, 0.28), (-2.35, 0.2)]
    for (y0, z0), (y1, z1) in zip(pts, pts[1:]):
        sheet("paper", (-0.55, y0, z0), (0.55, y0, z0), (0.55, y1, z1), (-0.55, y1, z1))
    for i in range(3):  # A wood of three trees, a house and some lines of text.
        x = -0.35 + i * 0.2
        sheet("leafdark", (x - 0.09, -1.68, 0.29), (x + 0.09, -1.68, 0.29), (x, -1.45, 0.36))
    sheet("wine", (0.18, -1.68, 0.285), (0.42, -1.68, 0.285), (0.42, -1.55, 0.31), (0.3, -1.45, 0.37), (0.18, -1.55, 0.31))
    for i in range(3):
        box("ink", (0.0, -1.85 - i * 0.14, 0.255 - i * 0.012), (0.8 - i * 0.1, 0.05, 0.02))
    # Pop-up trees, ink barrels, dried tales on a line.
    for x, y, h in ((-2.0, 0.7, 1.7), (-1.75, 1.25, 2.2), (2.0, 0.9, 1.9)):
        pine(x, y, h)
    for x, y in ((1.55, -0.75), (2.0, -0.35)):
        cone("bark", (x, y, 0.42), 0.3, 0.3, 0.6, n=10); ring("dark", (x, y, 0.3), 0.3, 0.03, n=10); ring("side_color", (x, y, 0.6), 0.3, 0.035, n=10); disc("ink", (x, y, 0.73), 0.25, 0.04, 10)
    limb("cloth", (-0.95, 0.15, 2.3), (-2.0, -0.6, 2.2), 0.015, n=4); limb("bark", (-2.0, -0.6, 0), (-2.0, -0.6, 2.3), 0.05)
    for t in (0.3, 0.68):
        x, y = -0.95 - 1.05 * t, 0.15 - 0.75 * t
        sheet("paper", (x + .16, y + .11, 2.27), (x - .16, y - .11, 2.24), (x - .16, y - .11, 1.75), (x + .16, y + .11, 1.78))
    person(-1.35, -1.15, "wine", 0.1, 0.5, 0.62, left=(0.45, -0.4, 1.2), right=(-0.4, -0.4, 1.1))


@model(3.2)
def monoliths_second_stomach():
    disc("stonedark", (0, 0, 0.1), 2.3, 0.2, 9)
    for a in range(7):
        t = a * 2 * PI / 7 + 0.5
        path("fleshdark", [(0.8 * C(t), 0.8 * SN(t) + .3, 0.6), (1.5 * C(t), 1.4 * SN(t) + .2, 0.4), (2.1 * C(t + .2), 1.9 * SN(t + .2), 0.18)], 0.2, 0.05)
    # The bag: a big sack lying over, a throat above and an exit below.
    ball("flesh", (-0.25, 0.4, 1.45), (1.25, 0.95, 1.1), rot=(0, 0.35, 0))
    ball("flesh", (0.75, 0.3, 0.95), (0.85, 0.72, 0.65), rot=(0, 0.5, 0))
    for x, r, tl in ((-0.85, 0.86, 0.15), (-0.2, 1.03, 0.3), (0.42, 0.86, 0.5)):
        ring("fleshdark", (x, 0.4, 1.42 - (x + .25) * .3), r, 0.075, (0, PI / 2 + tl, 0), 14)
    path("flesh", [(-0.75, 0.4, 2.2), (-0.95, 0.35, 2.75), (-0.8, 0.3, 3.2)], 0.38, 0.42, n=9)
    cone("fleshdark", (-0.74, 0.28, 3.42), 0.42, 0.78, 0.5, rot=(0, 0.12, 0), n=10)
    disc("ink", (-0.7, 0.28, 3.66), 0.66, 0.05, 10)
    for i in range(10):
        t = i * PI / 5
        cone("bone", (-0.71 + 0.72 * C(t), 0.28 + 0.72 * SN(t), 3.78), 0.09, 0, 0.32, n=5)
    # A window of light where it digests.
    ball("glow_red", (-0.55, -0.55, 1.35), (0.32, 0.12, 0.34)); ring("bone", (-0.55, -0.6, 1.35), 0.35, 0.08, (PI / 2 - .1, 0, 0), 11)
    ring("side_color", (-0.93, 0.35, 2.72), 0.43, 0.07, (0, 0, 0), 12)
    # Stone plates like the Cradle's, in the Side's colour.
    for x, z, h in ((0.1, 2.35, 1.0), (0.55, 2.0, 0.8), (0.95, 1.6, 0.6)):
        box("stone", (x, 0.45, z), (0.3, 0.5, h), rot=(0, 0.3, 0), top=0.6); box("side_color", (x - 0.02, 0.16, z), (0.15, 0.06, h * 0.6), rot=(0, 0.3, 0))
    # Exit with a bone lip, and a trough of sorted Goods.
    path("fleshdark", [(1.15, 0.0, 0.85), (1.25, -0.5, 0.95), (1.15, -0.85, 0.75)], 0.27, 0.2, n=8)
    ring("bone", (1.13, -0.93, 0.68), 0.2, 0.06, (PI / 2 - .6, 0, 0), 9)
    box("bone", (0.75, -1.35, 0.3), (1.7, 0.62, 0.12))
    for y in (-1.05, -1.65):
        box("bone", (0.75, y, 0.42), (1.7, 0.08, 0.26))
    for i in range(3):
        box("steel", (1.2, -1.35, 0.42 + i * 0.1), (0.42, 0.42 - i * .08, 0.09), rot=(0, 0, 0.08 * i))
    for y, z in ((-1.5, 0.45), (-1.28, 0.45), (-1.38, 0.6)):
        limb("woodlight", (0.1, y, z), (0.75, y, z), 0.09, n=6)
    # An Antibody at work.
    with at(-1.35, -1.25, 0.18, -0.3, 0.8):
        ball("pink", (0, 0, 0.45), (0.33, 0.4, 0.3)); ball("glow_amber", (0, -0.36, 0.52), 0.12, sub=1); ball("black", (0, -0.46, 0.53), 0.045, sub=1)
        for sy in (-0.2, 0.2):
            path("fleshdark", [(0.2, sy, 0.45), (0.5, sy * 1.6, 0.6), (0.6, sy * 2, 0.02)], 0.06, 0.03, mir=True)
        ball("stonelight", (0, 0.05, 0.88), (0.3, 0.28, 0.24), sub=1)


@model(3.2)
def signal_switchboard():
    disc("stonedark", (0, 0, 0.08), 2.4, 0.16, 9)
    box("stone", (0, 0.35, 0.22), (3.6, 2.1, 0.14))
    # A room with its front wall missing.
    box("cloth", (0, 1.25, 1.55), (3.3, 0.14, 2.6)); box("cloth", (1.62, 0.55, 1.55), (0.14, 1.5, 2.6)); box("cloth", (-1.62, 0.9, 1.55), (0.14, 0.8, 2.6))
    box("dark", (0, 0.65, 2.95), (3.7, 1.75, 0.2)); box("side_color", (0, -0.26, 2.95), (1.5, 0.06, 0.24))
    for x in (-1.6, 1.6):
        limb("dark", (x, -0.12, 0.3), (x, -0.12, 2.9), 0.07)
    # The board.
    box("bark", (0, 0.95, 1.65), (2.7, 0.5, 2.1)); box("ink", (0, 0.69, 1.75), (2.5, 0.06, 1.75))
    rnd = random.Random(8)
    pos = {}
    for c in range(9):
        for r in range(5):
            x, z = -1.08 + c * 0.27, 1.05 + r * 0.33
            pos[c, r] = x, z
            on = (c * 7 + r * 3) % 5 == 0
            limb("steel", (x, 0.67, z), (x, 0.63, z), 0.075, n=8)
            ball("glow_blue" if on else "black", (x, 0.62, z), 0.05, sub=1)
            if on: ball("glow_amber", (x, 0.64, z + 0.14), 0.035, sub=1)
    for i, (a, b) in enumerate((((0, 4), (3, 1)), ((2, 3), (6, 4)), ((5, 1), (8, 3)), ((1, 0), (4, 2)), ((7, 0), (8, 4)))):
        (x0, z0), (x1, z1) = pos[a], pos[b]
        q = [(x0 + (x1 - x0) * t, 0.6 - 0.42 * SN(PI * t), z0 + (z1 - z0) * t - 0.42 * SN(PI * t)) for t in (0, .2, .4, .6, .8, 1)]
        path("side_color" if i % 2 == 0 else "cloth" if i == 1 else "wine", q, 0.032, n=5)
    # Desk, operator, headset.
    box("wood", (0, 0.3, 0.92), (2.6, 0.5, 0.09)); box("bark", (1.15, 0.3, 0.6), (0.12, 0.45, 0.6), mir=True)
    box("dark", (0.75, 0.25, 1.03), (0.45, 0.3, 0.14)); limb("steel", (0.75, 0.2, 1.1), (0.75, 0.1, 1.35), 0.03); ball("dark", (0.75, 0.08, 1.38), 0.07, sub=1)
    box("bark", (-0.45, -0.4, 0.62), (0.42, 0.42, 0.08)); limb("bark", (-0.45, -0.4, 0.28), (-0.45, -0.4, 0.6), 0.06)
    with at(-0.45, -0.4, 0.66, PI + 0.25, 0.72):  # A Hollow: a coat with nobody much in it.
        box("grey", (0, 0, 0.36), (0.44, 0.3, 0.7), top=1.2); ball("stonelight", (0, 0, 0.98), (0.22, 0.22, 0.26)); ring("glow_blue", (0, 0, 1.0), 0.26, 0.03, (0, 0, 0), 12)
        limb("dark", (0.24, 0, 0.98), (0.3, 0, 0.98), 0.1, n=8, mir=True)
        path("grey", [(0.27, 0, 0.62), (0.42, -0.35, 0.55), (0.3, -0.72, 0.75)], 0.09, 0.06); path("grey", [(-0.27, 0, 0.62), (-0.42, -0.35, 0.65), (-0.35, -0.8, 1.05)], 0.09, 0.06)
        box("dark", (0.12, -0.22, 0.03), (0.17, 0.5, 0.15), mir=True)
    # Three horns on the roof, each listening to another base.
    for x, t, k in ((-1.15, 0.9, 1.0), (0.05, 0.1, 1.2), (1.2, -0.8, 0.95)):
        with at(x, 0.65, 3.05, t, k):
            limb("dark", (0, 0, 0), (0, 0, 0.45), 0.06); limb("steel", (0, 0.3, 0.45), (0, -0.15, 0.6), 0.08, 0.12, n=10); limb("nano", (0, -0.15, 0.6), (0, -0.6, 0.76), 0.12, 0.42, n=12); limb("ink", (0, -0.6, 0.76), (0, -0.61, 0.765), 0.36, n=12)
            ring("glow_blue", (0, -0.78, 0.83), 0.4, 0.018, (1.23, 0, 0), 14)
    path("side_color", [(1.4, -0.05, 0.34), (1.45, -0.75, 0.34), (1.6, -0.95, 0.21), (1.75, -1.3, 0.2)], 0.04); path("wine", [(1.1, -0.05, 0.34), (1.0, -0.75, 0.34), (1.05, -0.95, 0.21), (0.8, -1.9, 0.2)], 0.04)


@model(3.8)
def afterimage_metronome():
    disc("stonedark", (0, 0, 0.1), 2.35, 0.2, 10); disc("stone", (0, 0.45, 0.24), 1.55, 0.12, 10)
    # Four-sided case, open in front.
    b, tp, h, y0 = 1.15, 0.42, 3.9, 0.45
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb("steel", (sx * b, y0 + sy * b * .8, 0.3), (sx * tp, y0 + sy * tp * .8, h), 0.1, 0.08)
    sheet("navy", (-b, y0 + b * .8, 0.3), (b, y0 + b * .8, 0.3), (tp, y0 + tp * .8, h), (-tp, y0 + tp * .8, h))
    for s in (-1, 1):
        sheet("navy", (s * b, y0 - b * .8, 0.3), (s * b, y0 + b * .8, 0.3), (s * tp, y0 + tp * .8, h), (s * tp, y0 - tp * .8, h))
    zz = 1.05; w = b - (b - tp) * zz / h
    box("navy", (0, y0 - 0.02, 0.68), (2.15, 1.75, 0.82), top=0.87)
    box("steel", (0, y0, 1.12), (2.0, 1.62, 0.09))
    cone("steel", (0, y0, h + 0.1), 0.68, 0.5, 0.2, rot=(0, 0, PI / 4), n=4); cone("gold", (0, y0, h + 0.4), 0.3, 0, 0.5, rot=(0, 0, PI / 4), n=4)
    # Scale of beats on the back plate.
    for i in range(7):
        z = 1.5 + i * 0.3
        box("side_color" if i % 3 == 0 else "gold", (0, y0 + 0.86 - z * 0.142, z), (0.5 - i * 0.035, 0.05, 0.05))
    # The pendulum, and where it was.
    for m_, t in (("gold", 0.42), ("ghost", 0.12), ("ghost", -0.2), ("ghost", -0.48)):
        L, yy = 2.95, -0.55
        p = lambda d: (d * SN(t), yy, 1.05 + d * C(t))
        limb(m_, p(0), p(L), 0.055, 0.035)
        with at(*p(1.95), 0, 1, (0, t)):
            box("gold" if m_ == "gold" else "ghost", (0, 0, 0), (0.46, 0.2, 0.42), top=0.7)
            if m_ == "gold": box("side_color", (0, -0.11, 0), (0.22, 0.03, 0.2))
    ball("steel", (0, -0.52, 1.05), 0.16, sub=1)
    door(-0.52, 0.55, 0.72, "steel", z=0.25, t=0.05, inside="glow_blue")
    # One real handcart and the same handcart a moment ago, twice.
    for i, m_ in enumerate((None, "ghost", "ghost")):
        x = -1.55 + i * 1.2
        with at(x, -1.45 + 0.05 * i, 0.2, 0, 0.52):
            box(m_ or "wood", (0, 0, 0.5), (1.2, 0.7, 0.35))
            wheel(m_ or "bark", 0.1, -0.42, 0.36); limb(m_ or "bark", (-0.6, -0.25, 0.55), (-1.2, -0.25, 0.75), 0.05)
            box(m_ or "glow_blue", (0, 0, 0.78), (0.8, 0.45, 0.25))
            if not m_: box("side_color", (0, -0.37, 0.5), (0.6, 0.03, 0.2))


@model(4.2)
def registry_filing_tower():
    box("stonedark", (0, 0, 0.12), (3.6, 3.0, 0.24)); box("black", (0, 0.1, 0.32), (3.2, 2.6, 0.18))
    steps("stonedark", -1.4, 1.2, 2, 0.22, 0.12)
    rnd = random.Random(3)
    H = 4
    for f in range(H):
        w, z = 2.5 - f * 0.22, 0.42 + f * 1.05
        box("wine" if f % 2 == 0 else "bark", (0, 0.2, z + 0.5), (w, w * 0.8, 1.0))
        box("stonedark", (0, 0.2, z + 1.02), (w + 0.2, w * 0.8 + 0.2, 0.1))
        yf = 0.2 - w * 0.4
        for s in (-1, 1):
            limb("stonelight", (s * (w / 2), yf - 0.02, z), (s * (w / 2), yf - 0.02, z + 0.98), 0.1, 0.085, n=7)
        cols = 4 if f < 2 else 3
        for c in range(cols):
            for r in range(3):
                dw = (w - 0.3) / cols
                x, zz = -(w - 0.3) / 2 + dw * (c + .5), z + 0.19 + r * 0.31
                if f == 0 and abs(x) < 0.5: continue
                out = 0.42 if (f, c, r) in ((1, 0, 1), (1, 3, 2), (2, 1, 0), (3, 2, 1), (3, 0, 2), (2, 2, 2)) else 0.03
                box("wood" if f % 2 == 0 else "woodlight", (x, yf - out / 2, zz), (dw * 0.88, out + 0.04, 0.26))
                box("gold", (x, yf - out - 0.03, zz), (0.12, 0.04, 0.05))
                if out > 0.1:
                    box("paper", (x, yf - out / 2 - 0.01, zz + 0.12), (dw * 0.7, out * 0.8, 0.13)); box("paper", (x + 0.05, yf - out / 2, zz + 0.2), (dw * 0.6, 0.02, 0.2), rot=(0.3, 0, 0.1))
        for r in range(3):  # Drawers on the side the camera sees.
            for c in range(2):
                y, zz = 0.2 + (c - .5) * w * 0.38, z + 0.19 + r * 0.31
                box("wood" if f % 2 == 0 else "woodlight", (-w / 2 - 0.02, y, zz), (0.05, w * 0.33, 0.26)); box("gold", (-w / 2 - 0.06, y, zz), (0.04, 0.12, 0.05))
    door(-0.84, 0.72, 0.98, "stonelight", z=0.42, t=0.08, inside="glow_red")
    top = 0.42 + H * 1.05
    prism("black", (0, 0.2, top), 2.15, 1.75, 0.7, 0)
    path("bone", [(0.75, 0.2, top + 0.1), (1.3, 0.1, top + 0.45), (1.15, 0.05, top + 1.05)], 0.15, 0.02, mir=True)
    ring("side_color", (0, -0.7, top + 0.28), 0.17, 0.045, (PI / 2, 0, 0), 5); ball("glow_red", (0, -0.7, top + 0.28), 0.08, sub=1)
    # The longest contract, hung down the front.
    sheet("paper", (-0.2, -0.85, top - 0.1), (0.2, -0.85, top - 0.1), (0.24, -1.12, top - 1.75), (-0.16, -1.12, top - 1.75))
    for i in range(8):
        z = top - 0.3 - i * 0.17
        box("ink", (0.02, -0.9 - i * 0.028, z), (0.26 - 0.07 * (i % 3), 0.02, 0.03), rot=(0.16, 0, 0))
    ball("side_color", (0.03, -1.14, top - 1.66), (0.08, 0.03, 0.08), sub=1)
    # Ladder with an Imp, and unfiled paper.
    for x in (-1.0, -0.66):
        limb("woodlight", (x, -1.7, 0.24), (x + 0.12, -0.92, 3.1), 0.045)
    for i in range(9):
        t = 0.08 + i * 0.1
        limb("woodlight", (-1.0 + .12 * t, -1.7 + .78 * t, 0.24 + 2.86 * t), (-0.66 + .12 * t, -1.7 + .78 * t, 0.24 + 2.86 * t), 0.03)

    def imp(x, y, z, turn, k, left, right):
        with at(x, y, z, turn, k):
            limb("demon", (0.12, 0, 0.4), (0.15, 0, 0.05), 0.08, 0.06, mir=True); ball("demon", (0, 0, 0.6), (0.24, 0.2, 0.3)); ball("demon", (0, -0.03, 1.0), (0.24, 0.22, 0.22))
            box("dark", (0, -0.15, 0.5), (0.34, 0.1, 0.3)); cone("bone", (0.13, 0, 1.27), 0.06, 0, 0.24, rot=(0, 0.35, 0), n=5, mir=True); eyes("glow_amber", 0.09, -0.23, 1.04, 0.035)
            for h in (left, right): limb("demon", (0.2 if h[0] > 0 else -0.2, 0, 0.75), h, 0.065, 0.055)
            path("demon", [(0, 0.18, 0.4), (0.15, 0.45, 0.35), (0.3, 0.5, 0.65)], 0.05, 0.02)
    imp(-0.78, -1.42, 1.62, PI + 0.4, 0.8, (0.3, -0.35, 1.05), (-0.45, -0.2, 0.95))
    box("paper", (-1.0, -1.5, 2.5), (0.3, 0.22, 0.12), rot=(0, 0.1, 0.4))
    imp(1.15, -1.75, 0.0, 0.2, 0.85, (0.3, -0.35, 0.75), (-0.3, -0.35, 0.75))
    for i in range(7):
        box("paper" if i % 3 else "cloth", (1.08 + 0.02 * (i % 2), -2.08, 0.5 + i * 0.07), (0.4, 0.32, 0.06), rot=(0, 0, 0.2 + 0.15 * (i % 3)))
    for i in range(6):
        box("paper" if i % 3 else "cloth", (1.55 + 0.02 * (i % 2), -1.15, 0.27 + i * 0.07), (0.36, 0.44, 0.06), rot=(0, 0, 0.2 * (i % 3)))
        box("paper" if i % 2 else "cloth", (-1.55, -1.1 + 0.02 * (i % 2), 0.27 + i * 0.07), (0.36, 0.44, 0.06), rot=(0, 0, 0.25 * (i % 3)))


@scene
def strider_sits_down():
    """The Strider lies across a rival's road. The Carts wait. Somebody offers it a basket."""
    with at(0, 0, 0.6):  # The build flattens everything below zero.
        rnd = random.Random(11)
        box("dirt", (0, 0, -0.35), (14, 10, 0.5), top=1.0)
        box("grass", (0, 0, -0.05), (14, 10, 0.12))
        for i in range(26):  # Uneven ground.
            x, y = rnd.uniform(-6.3, 6.3), rnd.choice((rnd.uniform(-4.4, -2.6), rnd.uniform(0.9, 4.4)))
            ball(rnd.choice(("grass", "moss", "grass")), (x, y, 0.0), (rnd.uniform(.5, 1.1), rnd.uniform(.4, .8), rnd.uniform(.04, .1)), sub=1)
        # Paved road along X, and cobbles.
        box("stonedark", (0, -1.0, 0.03), (14, 2.3, 0.08))
        for i in range(20):
            for j in range(4):
                box(rnd.choice(("stone", "stone", "stonelight")), (-6.65 + i * 0.7 + (j % 2) * 0.2 - 0.1, -1.83 + j * 0.55, 0.08), (0.6, 0.48, 0.06), rot=(0, 0, rnd.uniform(-.06, .06)))
        # The Strider, folded up on the road like a cat on a newspaper.
        with at(2.3, -0.6, 0, -0.75, 1.0):
            ball("flesh", (0, 0, 0.72), (1.15, 1.6, 0.72)); ball("fleshdark", (0, 0.05, 0.4), (1.2, 1.5, 0.42))
            for y, h in ((-0.75, 0.85), (-0.15, 1.2), (0.45, 1.0), (0.95, 0.65)):
                box("stone", (0, y, 1.3 + h / 3), (0.5, 0.32, h), rot=(-0.15, 0, 0), top=0.6)
                box("side_color", (0, y - 0.18, 1.3 + h / 3), (0.2, 0.05, h * 0.55), rot=(-0.15, 0, 0))
                box("stonedark", (0.55, y + 0.05, 1.2), (0.28, 0.28, h * 0.6), rot=(0, 0.35, 0), top=0.6, mir=True)
            for sy, ky, fy in ((-0.6, -1.0, -1.9), (0.7, 1.1, 0.3)):
                path("fleshdark", [(0.85, sy, 0.8), (1.75, ky, 2.35), (2.05, fy, 0.12)], 0.24, 0.12, mir=True)
                ball("bone", (1.75, ky, 2.4), 0.23, sub=1, mir=True); cone("bone", (2.05, fy, 0.14), 0.24, 0.1, 0.28, n=6, mir=True)
            limb("flesh", (0, -1.2, 0.8), (0, -2.0, 0.55), 0.45, 0.34, n=8)
            ball("fleshdark", (0, -2.25, 0.5), (0.45, 0.5, 0.38))
            box("fleshdark", (0, -2.62, 0.74), (0.34, 0.12, 0.09), rot=(0.5, 0, 0))  # A shut middle eye.
            ball("glow_amber", (0.29, -2.55, 0.62), 0.085, sub=1); box("fleshdark", (-0.29, -2.57, 0.64), (0.2, 0.1, 0.07))
            path("bone", [(0.24, -2.5, 0.3), (0.36, -2.85, 0.2), (0.14, -3.0, 0.12)], 0.09, 0.02, mir=True)
        # The queue of Carts, coming from the left.
        cart(-2.6, -1.0, PI, 1.0, load="logs", side="navy")
        cart(-5.4, -0.85, PI + 0.06, 1.0, load="crates", side="navy")
        person(-0.75, -1.25, "navy", 0.1, 1.35, 0.8, left=(0.5, -0.1, 1.05), right=(-0.45, 0.05, 1.1))
        person(-3.75, -1.95, "cloth", 0.1, 1.9, 0.8, left=(0.4, -0.25, 1.95), right=(-0.35, -0.2, 0.85), hair="dark")
        # Somebody offers it a basket of Berries.
        person(-0.35, -2.75, "wine", 0.05, 1.2, 0.8, left=(0.25, -0.62, 1.05), right=(-0.25, -0.62, 1.05), hair="orange")
        with at(-0.35, -2.75, 0.05, 1.2, 0.8):
            cone("woodlight", (0, -0.75, 1.0), 0.18, 0.28, 0.26, n=10); ring("bark", (0, -0.75, 1.13), 0.27, 0.035, n=10)
            for a in range(6): ball("wine", (0.14 * C(a), -0.75 + 0.14 * SN(a), 1.17), 0.09, sub=1)
            ball("wine", (0, -0.75, 1.24), 0.09, sub=1)
        # The rival's Sawmill, with a full yard it can't empty.
        with at(-3.3, 2.6, 0, 0.0):
            box("stonedark", (0, 0, 0.12), (4.2, 2.6, 0.24)); box("wood", (0.6, 0.2, 1.2), (2.6, 1.9, 2.0)); prism("navy", (0.6, 0.2, 2.2), 3.0, 2.5, 1.1, PI / 2)
            for x in (-0.6, 0.6, 1.8): box("bark", (x, -0.78, 1.2), (0.12, 0.08, 2.0))
            with at(1.15, 0, 0.0): door(-0.8, 0.8, 1.5, "bark", z=0.22)
            win(0.05, -0.79, 1.35); box("dark", (1.5, 0.6, 3.1), (0.4, 0.4, 1.2))
            for x in (-1.9, -0.75):
                limb("bark", (x, -0.9, 0.2), (x, -0.9, 1.7), 0.07); limb("bark", (x, 0.9, 0.2), (x, 0.9, 1.95), 0.07)
            box("navy", (-1.35, 0, 1.88), (1.5, 2.2, 0.08), rot=(0.12, 0, 0))
            limb("steel", (-1.3, -0.45, 0.95), (-1.3, -0.4, 0.95), 0.45, n=14); box("bark", (-1.3, -0.4, 0.6), (1.1, 0.5, 0.12))
        for r, n in enumerate((5, 4, 3)):
            for i in range(n):
                box("woodlight" if (i + r) % 2 else "wood", (0.15 + (i + r / 2) * 0.32, 1.75, 0.16 + r * 0.2), (0.28, 1.6, 0.18))
        for x, y, h in ((-6.2, 3.7, 3.6), (-0.1, 4.2, 3.4), (1.4, 3.9, 4.2), (3.2, 4.3, 3.7), (4.9, 3.6, 4.3), (6.2, 4.2, 3.5), (6.1, 2.3, 3.2), (-6.4, 1.6, 2.7)):
            pine(x, y, h)
        for x, y, r in ((5.6, -3.4, 0.45), (-5.9, -3.6, 0.35), (4.9, -3.9, 0.25), (-1.9, -4.1, 0.25)):
            ball("stone", (x, y, r * 0.4), (r, r * 0.8, r * 0.7), sub=1)
        # A dropped crate under one foot.
        crate(4.9, 0.6, 0.05, 0.6, 0.4)


run(__file__)
