"""Signature economy buildings for faction-economies-2.md, plus one diorama."""
import random
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from kit import circle, C, SN
from mathutils import Euler, Matrix

colour("scorch", "2a2524")
colour("sand", "a88a5c")
colour("snow", "b9bfc0")
colour("dirt", "4a4238")
colour("dirtlight", "5d5346")
colour("brass", "8c6d3a")
colour("hide", "8d7653")
colour("murk", "2c4a55")
colour("crys", "4c8aa3")
colour("crysdark", "35637a")
GHOST["clearice"] = "9fc3cf"


def put(fn, loc=(0, 0, 0), turn=0.0, k=1.0, tilt=(0, 0)):
    """Runs fn and moves everything it made. Keeps the head rule of the generator away from buildings."""
    before = set(bpy.data.objects)
    fn()
    bpy.context.view_layer.update()
    m = Matrix.Translation(loc) @ Euler((tilt[0], tilt[1], turn)).to_matrix().to_4x4() @ Matrix.Scale(k, 4)
    for o in set(bpy.data.objects) - before:
        o.matrix_world = m @ o.matrix_world
    kit._necks.clear()


def ground(m, rx, ry, seed=1, h=0.16, n=16, edge=None):
    """An uneven slab, higher at some corners than others."""
    rnd = random.Random(seed)
    pts = [(rx * C(t) * rnd.uniform(0.9, 1.05), ry * SN(t) * rnd.uniform(0.9, 1.05), h * rnd.uniform(0.6, 1.0))
           for t in (i * 2 * PI / n for i in range(n))]
    v = [(0, 0, h)] + pts + [(x * 1.06, y * 1.06, 0) for x, y, _ in pts]
    f = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    f += [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)]
    me = bpy.data.meshes.new("ground")
    me.from_pydata([Vector(p) for p in v], [], f)
    o = bpy.data.objects.new("ground", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def rocks(m, pts):
    for i, (x, y, r) in enumerate(pts):
        ball(m, (x, y, r * 0.45), (r, r * 0.85, r * 0.75), rot=(i, i * 0.7, i * 1.3), sub=1)


def crate(x, y, z, s=0.5, turn=0.0, m="woodlight", mark=None):
    def fn():
        box(m, (0, 0, s / 2), (s, s, s))
        for sx in (-1, 1):
            box("bark", (sx * s * 0.42, -s * 0.51, s / 2), (s * 0.13, 0.03, s * 1.02))
        for z0 in (0.09, 0.91):
            box("bark", (0, -s * 0.52, s * z0), (s * 1.02, 0.03, s * 0.13))
        if mark:
            box(mark, (0, -s * 0.52, s / 2), (s * 0.34, 0.03, s * 0.34), rot=(0, PI / 4, 0))
    put(fn, (x, y, z), turn)


def coins(x, y, z, n, r=0.13):
    for i in range(n):
        cone("gold", (x + 0.015 * (i % 3 - 1), y + 0.012 * (i % 2), z + 0.03 + i * 0.06), r, r, 0.05, n=9)


def sack(x, y, z, k=1.0, m="cloth"):
    ball(m, (x, y, z + 0.2 * k), (0.22 * k, 0.2 * k, 0.23 * k), sub=1)
    cone(m, (x, y, z + 0.45 * k), 0.06 * k, 0.11 * k, 0.12 * k, n=6)


def valve(loc, r=0.2, m="red"):
    ring(m, loc, r, 0.03, (PI / 2, 0, 0), 10)
    x, y, z = loc
    limb("dark", (x - r, y, z), (x + r, y, z), 0.02, n=4)
    limb("dark", (x, y, z - r), (x, y, z + r), 0.02, n=4)


# --- Brineguard ---------------------------------------------------------------

def pilot():
    """An octopus in a plain suit."""
    for s in (1, -1):
        limb("steel", (0.17 * s, 0, 0.55), (0.2 * s, 0, 0.1), 0.12, 0.1)
        box("dark", (0.2 * s, -0.05, 0.06), (0.24, 0.4, 0.12))
        path("steel", [(0.35 * s, 0, 0.95), (0.55 * s, -0.08, 0.7), (0.5 * s, -0.35, 0.65)], 0.1, 0.08)
    ball("teal", (0, 0, 0.8), (0.38, 0.33, 0.36))
    ring("gold", (0, 0, 1.08), 0.3, 0.05, n=12)
    ball("glass", (0, 0, 1.28), 0.32)
    ball("octo", (0, 0.02, 1.28), (0.2, 0.2, 0.22))
    eyes("white", 0.08, -0.16, 1.28, 0.05)


@model(None)
def brineguard_long_arm_tank():
    ground("stonedark", 2.75, 2.0, 3)
    for x, y, z in ((0, 0.2, 0.3),):
        cone("steel", (x, y, z), 1.05, 0.95, 0.4, n=12)
        cone("dark", (x, y, 0.52), 1.0, 1.0, 0.08, n=12)
    # The front is left open, because two panes of glass hide the operator.
    for i in range(6):
        a, b = i * PI / 6, (i + 1) * PI / 6
        sheet("murk", *[(0.86 * C(t), 0.2 + 0.86 * SN(t), z) for t, z in ((a, 0.55), (b, 0.55), (b, 2.42), (a, 2.42))])
    cone("water", (0, 0.2, 0.62), 0.84, 0.84, 0.14, n=12)
    for x, z in ((0.45, 2.1), (0.52, 1.85), (0.4, 2.3), (-0.5, 1.2)):
        ball("ice", (x, -0.2, z), 0.05, sub=1)
    for t in range(6):
        a = t * PI / 3 + PI / 6
        limb("brass", (0.88 * C(a), 0.2 + 0.88 * SN(a), 0.5), (0.88 * C(a), 0.2 + 0.88 * SN(a), 2.45), 0.06)
    cone("brass", (0, 0.2, 2.5), 1.0, 0.95, 0.16, n=12)
    ball("steel", (0, 0.2, 2.52), (0.86, 0.86, 0.5))
    valve((0, -0.42, 2.92), 0.2)
    limb("dark", (0, -0.2, 2.8), (0, -0.44, 2.92), 0.04)
    # the operator
    ball("octo", (0, 0.1, 1.8), (0.5, 0.44, 0.52))
    ball("octo", (0, 0.05, 1.28), (0.3, 0.28, 0.25))
    eyes("white", 0.19, -0.33, 1.68, 0.17)
    eyes("black", 0.19, -0.41, 1.68, 0.1)
    for s in (1, -1):
        for z in (1.0, 1.5):
            path("octo", [(0.2 * s, 0.1, 1.25), (0.5 * s, 0.05, z - 0.12), (0.8 * s, 0.1, z)], 0.1, 0.09)
            limb("brass", (0.78 * s, 0.1, z), (1.25 * s, 0.1, z), 0.16, n=9)
            limb("dark", (1.22 * s, 0.1, z), (1.3 * s, 0.1, z), 0.19, n=9)
    # left machine: a press that stamps suit plates
    box("dark", (-2.0, 0.35, 0.35), (1.0, 1.1, 0.45))
    for y in (0.0, 0.75):
        limb("steel", (-2.4, y, 0.5), (-2.4, y, 1.9), 0.07)
        limb("steel", (-1.65, y, 0.5), (-1.65, y, 1.9), 0.07)
    box("rust", (-2.02, 0.37, 1.95), (1.05, 1.05, 0.25))
    limb("steel", (-2.02, 0.37, 1.85), (-2.02, 0.37, 1.2), 0.13)
    box("dark", (-2.02, 0.37, 1.12), (0.65, 0.75, 0.2))
    box("steel", (-2.02, 0.3, 0.63), (0.6, 0.65, 0.09))
    path("octo", [(-1.28, 0.1, 1.5), (-1.45, -0.35, 1.75), (-1.8, -0.4, 1.5)], 0.09, 0.05)
    limb("red", (-1.95, -0.42, 1.35), (-1.7, -0.42, 1.65), 0.05)
    path("octo", [(-1.28, 0.1, 1.0), (-1.5, -0.55, 0.95), (-1.85, -0.75, 0.75)], 0.09, 0.04)
    box("steel", (-1.95, -0.85, 0.68), (0.45, 0.4, 0.07), rot=(0.2, 0.15, 0.2))
    # right machine: a brine boiler
    cone("rust", (2.0, 0.4, 1.0), 0.55, 0.55, 1.5, n=10)
    ball("rust", (2.0, 0.4, 1.75), (0.55, 0.55, 0.3))
    cone("dark", (2.0, 0.4, 0.3), 0.65, 0.6, 0.35, n=10)
    limb("dark", (2.15, 0.6, 1.8), (2.15, 0.6, 2.7), 0.12, n=8)
    ring("brass", (2.0, 0.4, 1.35), 0.56, 0.05, n=12)
    limb("brass", (2.0, -0.12, 1.55), (2.0, -0.22, 1.55), 0.15, n=9)
    box("glow_blue", (1.95, -0.13, 0.82), (0.32, 0.05, 0.28))
    valve((1.55, -0.45, 1.2), 0.17)
    limb("dark", (1.7, 0.1, 1.2), (1.55, -0.43, 1.2), 0.04)
    path("octo", [(1.28, 0.1, 1.5), (1.3, -0.4, 1.65), (1.5, -0.52, 1.38)], 0.09, 0.05)
    path("octo", [(1.28, 0.1, 1.0), (1.25, -0.6, 0.85), (1.1, -0.95, 0.55)], 0.09, 0.05)
    for x in (0.85, 1.2):
        cone("steel", (x, -1.15, 0.4), 0.15, 0.17, 0.45, n=8)
        cone("glow_blue", (x, -1.15, 0.63), 0.13, 0.13, 0.03, n=8)
    box("side_color", (0, -0.72, 0.72), (0.75, 0.06, 0.4))
    box("side_color", (-2.02, -0.17, 1.95), (0.7, 0.05, 0.18))
    put(pilot, (-0.85, -1.45, 0.1), 0.2, 0.62)


# --- Echoveil -----------------------------------------------------------------

def hanging_bat():
    """Head down from z 0."""
    limb("bat", (0.06, 0, 0), (0.08, 0, -0.18), 0.03, mir=True)
    ball("bat", (0, 0, -0.4), (0.17, 0.14, 0.26), sub=1)
    sheet("purple", (0.05, -0.12, -0.18), (0.28, -0.06, -0.3), (0.16, -0.1, -0.68), (0.0, -0.17, -0.55))
    sheet("wine", (-0.05, -0.12, -0.18), (-0.28, -0.06, -0.3), (-0.16, -0.1, -0.68), (0.0, -0.17, -0.55))
    ball("bat", (0, -0.03, -0.72), 0.13, sub=1)
    cone("bat", (0.09, 0, -0.93), 0.0, 0.07, 0.26, rot=(0, 0.3, 0), n=4, mir=True)


def horn():
    """A bat's ear in metal: a stem that opens into a tall pointed mouth towards -Y."""
    n = 14
    def section(w, h, y, z, tip):
        out = []
        for i in range(n):
            t = i * 2 * PI / n + PI / 2
            up = max(0, SN(t)) ** 3 * tip
            out.append((w * C(t), y, z + h * SN(t) + up))
        return out
    def loft(m, k, flip):
        rows = [section(0.13 * k, 0.13 * k, 0.1, 0.0, 0), section(0.26 * k, 0.3 * k, -0.12, 0.3, 0.1 * k),
                section(0.46 * k, 0.6 * k, -0.42, 0.75, 0.45 * k), section(0.62 * k, 0.8 * k, -0.7, 0.95, 0.85 * k)]
        v = [Vector(p) for row in rows for p in row]
        f = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(3) for i in range(n)]
        me = bpy.data.meshes.new("horn")
        me.from_pydata(v, [], [q[::-1] if flip else q for q in f])
        o = bpy.data.objects.new("horn", me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(m))
        return rows
    rows = loft("brass", 1.0, False)
    loft("purple", 0.94, True)
    edge = rows[-1]
    path("brass", edge + edge[:1], 0.055, n=5)
    for i in (3, 11, 7):
        limb("wine", tuple(Vector(rows[1][i]) * 0.9), tuple(Vector(rows[3][i]) * 0.97), 0.03, n=4)


@model(None)
def echoveil_ear_trumpet():
    ground("stonedark", 2.8, 1.9, 5)
    cone("stonedark", (0.35, 0.45, 0.95), 1.25, 0.95, 1.7, n=8)
    cone("stone", (0.35, 0.45, 1.85), 1.12, 1.12, 0.16, n=8)
    put(lambda: door(0, 0.7, 1.25, "bark", z=0.1), (0.75, -0.72, 0.05), 0.12)
    # two metal ears on a turning head
    limb("dark", (0.35, 0.45, 1.9), (0.35, 0.45, 2.3), 0.42, 0.36, n=10)
    for i in range(10):
        box("brass", (0.35 + 0.44 * C(i * PI / 5), 0.45 + 0.44 * SN(i * PI / 5), 2.02), (0.13, 0.13, 0.12), rot=(0, 0, i * PI / 5))
    ball("stonedark", (0.35, 0.4, 2.45), (0.5, 0.45, 0.38))
    for side in (1, -1):
        put(horn, (0.35 + 0.24 * side, 0.3, 2.55), -0.35 + 0.42 * side, 1.0, (0.12, 0.3 * side))
    ball("glow_violet", (0.2, -0.02, 2.5), (0.12, 0.08, 0.12), sub=1)
    # listeners on a beam
    limb("bark", (2.35, 0.2, 0.1), (2.35, 0.2, 2.75), 0.09)
    limb("bark", (1.3, 0.2, 2.6), (2.75, 0.2, 2.7), 0.07)
    for i, x in enumerate((1.75, 2.62)):
        put(hanging_bat, (x, 0.1, 2.6), -0.3, 1.35)
        path("brass", [(0.95, 0.2, 2.0), (1.45 + 0.5 * i, -0.15, 1.35 - 0.1 * i), (x - 0.05, -0.12, 1.35)], 0.04, 0.035)
        cone("brass", (x - 0.02, -0.08, 1.42), 0.04, 0.13, 0.16, n=7)
    flag(0.0, -0.62, 1.65, 0.42, 0.95)
    # scribe's desk with the chart
    box("bark", (1.6, -1.0, 0.5), (0.75, 0.5, 0.08), rot=(0.25, 0, 0))
    for x in (1.3, 1.9):
        limb("bark", (x, -1.0, 0.05), (x, -1.0, 0.45), 0.04)
    box("paper", (1.6, -1.02, 0.55), (0.6, 0.38, 0.02), rot=(0.25, 0, 0))
    path("red", [(1.38, -1.12, 0.55), (1.5, -1.0, 0.6), (1.63, -1.1, 0.57), (1.8, -0.93, 0.62)], 0.015)
    shard("glow_violet", (0.35, -1.25, 0.35), 0.13, 0.5, (0.1, 0.2, 0))
    shard("glow_violet", (0.6, -1.4, 0.25), 0.09, 0.32, (0.2, -0.3, 0))
    rocks("stone", ((-1.6, 0.7, 0.4), (-1.2, 1.1, 0.3), (1.8, 0.9, 0.35)))


# --- Facetborn ----------------------------------------------------------------

def crystal_person(m="glow_blue"):
    shard("crys", (0, 0, 0.75), 0.24, 1.0, n=5)
    box("side_color", (0, -0.2, 0.85), (0.16, 0.05, 0.3), rot=(-0.1, 0, 0))
    shard("white", (0, 0, 1.42), 0.15, 0.42, n=5)
    for s in (1, -1):
        shard("crysdark", (0.38 * s, -0.05, 0.85), 0.1, 0.6, (0, 0.25 * s, 0), 4)
        shard("crysdark", (0.17 * s, 0.05, 0.3), 0.11, 0.55, n=4)
    eyes("glow_blue", 0.05, -0.13, 1.42, 0.03)


@model(None)
def facetborn_cutting_wheel():
    ground("stonedark", 2.6, 1.9, 7)
    # crystal A-frames
    for y in (-0.38, 0.62):
        for s in (1, -1):
            limb("ice", (0.95 * s, y, 0.05), (0.12 * s, y, 1.85), 0.2, 0.1, n=5)
    limb("dark", (0, -0.62, 1.72), (0, 0.85, 1.72), 0.13, n=8)
    # wheel
    limb("stonelight", (0, -0.12, 1.72), (0, 0.36, 1.72), 1.32, n=20)
    limb("stone", (0, -0.14, 1.72), (0, -0.12, 1.72), 1.05, n=20)
    limb("stonelight", (0, -0.17, 1.72), (0, -0.14, 1.72), 0.55, n=12)
    for i in range(8):
        t = i * PI / 4
        shard("glow_blue", (0.8 * C(t), -0.15, 1.72 + 0.8 * SN(t)), 0.08, 0.32, (0, PI / 2 - t, 0), 4)
    ring("side_color", (0, -0.12, 1.72), 1.1, 0.05, (PI / 2, 0, 0), 20)
    # a rough crystal held to the rim by two crystal claws
    shard("crys", (1.55, 0.1, 2.75), 0.55, 1.9, (0, -0.85, 0.2), 6)
    shard("ice", (1.2, 0.25, 3.05), 0.26, 0.9, (0, -0.5, 0.4), 5)
    path("ice", [(2.15, 0.35, 0.1), (2.3, 0.35, 1.5), (1.95, 0.25, 2.55)], 0.2, 0.1, n=5)
    path("ice", [(2.1, -0.15, 0.1), (2.2, -0.3, 1.4), (1.8, -0.35, 2.4)], 0.15, 0.07, n=5)
    for x, y, z in ((0.75, -0.35, 3.05), (0.5, -0.45, 2.95), (0.3, -0.3, 3.3), (0.95, -0.5, 2.7)):
        shard("glow_blue", (x, y, z), 0.045, 0.18, (x, y, z), 4)
    # dust trough
    box("stone", (-1.75, -0.4, 0.32), (1.1, 1.0, 0.42), top=1.12)
    box("crys", (-1.75, -0.4, 0.55), (1.0, 0.9, 0.06))
    ball("ice", (-1.7, -0.3, 0.57), (0.42, 0.35, 0.22), sub=1)
    # cut pieces, sorted by shape
    for i, x in enumerate((0.0, 0.42, 0.84)):
        box("stone", (x, -1.35, 0.22), (0.32, 0.36, 0.2))
        if i == 0:
            shard("glow_blue", (x, -1.35, 0.52), 0.13, 0.45, n=4)
        elif i == 1:
            cone("ice", (x, -1.35, 0.47), 0.17, 0.0, 0.32, n=3)
        else:
            box("glow_blue", (x, -1.35, 0.45), (0.2, 0.2, 0.2), rot=(0, 0, 0.6))
    put(crystal_person, (-0.95, -1.3, 0.1), -0.1, 0.9)
    for x, y, h in ((-2.0, 0.75, 1.3), (-1.75, 1.05, 0.9), (-2.25, 0.35, 0.7), (1.7, 1.1, 1.0)):
        shard("ice", (x, y, h * 0.3), 0.18, h, (0.1, -0.15, 0), 5)


# --- Cogwick ------------------------------------------------------------------

def worker_gnome():
    gnome("teal", (0.35, -0.4, 0.75), (-0.35, -0.4, 0.75))


@model(None)
def cogwick_walking_works():
    ground("dirt", 2.7, 2.2, 9, h=0.1)
    # four bent legs
    for sx, sy, lift in ((-1, -1, 0), (1, -1, 0), (-1, 1, 0), (1, 1, 0.2)):
        hip = (0.85 * sx, 0.65 * sy + 0.2, 1.55)
        knee = (1.6 * sx, 1.0 * sy + 0.2, 1.75 + lift)
        foot = (1.45 * sx, 1.05 * sy + 0.2, 0.25 + lift)
        limb("steel", hip, knee, 0.15, 0.12, n=8)
        limb("steel", knee, foot, 0.13, 0.1, n=8)
        limb("brass", (knee[0], knee[1] - 0.12, knee[2]), (knee[0], knee[1] + 0.12, knee[2]), 0.22, n=10)
        box("dark", (foot[0], foot[1] - 0.05, foot[2] - 0.08), (0.5, 0.62, 0.2), top=0.75)
    # hull
    box("wood", (0, 0.2, 1.65), (2.1, 1.7, 0.42), top=1.08)
    box("bark", (0, 0.2, 1.9), (2.45, 2.0, 0.1))
    gearwheel("brass", (-0.55, -0.72, 1.6), 0.3)
    gearwheel("steel", (0.0, -0.72, 1.55), 0.22, 0.2)
    # engine house
    box("cloth", (0.35, 0.55, 2.5), (1.35, 1.1, 1.1))
    for x in (-0.3, 1.0):
        box("bark", (x, 0.0, 2.5), (0.1, 0.08, 1.1))
    prism("side_color", (0.35, 0.55, 3.05), 1.75, 1.45, 0.75)
    win(0.1, -0.02, 2.6, 0.3, 0.36)
    put(lambda: door(0, 0.4, 0.75, "bark"), (0.68, -0.02, 1.95))
    limb("dark", (0.85, 0.8, 3.2), (0.95, 0.8, 4.15), 0.15, n=8)
    cone("rust", (0.95, 0.8, 4.2), 0.2, 0.24, 0.16, n=8)
    ball("cloud", (1.05, 0.85, 4.55), (0.25, 0.22, 0.18), sub=1)
    ball("cloud", (1.35, 0.95, 4.85), (0.33, 0.28, 0.22), sub=1)
    # slot 1: the saw, with a log on the rollers
    limb("dark", (-0.95, 0.35, 2.05), (-1.3, 0.35, 2.55), 0.1)
    limb("steel", (-1.35, 0.3, 2.55), (-1.35, 0.4, 2.55), 0.62, n=18)
    for i in range(14):
        t = i * PI / 7
        box("steel", (-1.35 + 0.64 * C(t), 0.35, 2.55 + 0.64 * SN(t)), (0.13, 0.05, 0.13), rot=(0, -t + 0.4, 0))
    limb("brass", (-1.35, 0.25, 2.55), (-1.35, 0.2, 2.55), 0.16, n=10)
    limb("bark", (-2.35, 0.36, 2.1), (-0.75, 0.36, 2.1), 0.2, n=9)
    limb("woodlight", (-2.38, 0.36, 2.1), (-2.35, 0.36, 2.1), 0.17, n=9)
    limb("steel", (-1.05, 0.2, 1.75), (-2.3, 0.2, 1.8), 0.07)
    # slot 2: a crane that lowers planks
    limb("wood", (1.05, -0.35, 1.95), (1.05, -0.35, 2.75), 0.1)
    limb("wood", (0.95, -0.3, 2.7), (2.15, -0.75, 3.25), 0.08)
    limb("dark", (2.1, -0.73, 3.2), (2.1, -0.73, 1.45), 0.018, n=4)
    for i in range(3):
        box("woodlight", (2.1, -0.73, 1.35 - i * 0.09), (0.95, 0.4, 0.07), rot=(0, 0, 0.1 * i))
    # slot 3: empty, open for a module
    box("dark", (0.62, -0.72, 1.66), (0.55, 0.12, 0.34))
    for x in (0.42, 0.82):
        limb("brass", (x, -0.72, 1.66), (x, -0.88, 1.66), 0.05)
    # crew
    put(worker_gnome, (-0.55, -0.4, 1.95), -0.2, 0.6)
    ring("wood", (-0.62, -0.72, 2.42), 0.22, 0.03, (PI / 2 - 0.5, 0, 0), 10)
    limb("dark", (-0.62, -0.68, 1.95), (-0.62, -0.7, 2.4), 0.03)
    put(worker_gnome, (0.15, -1.5, 0.08), 0.4, 0.6)
    for i in range(4):
        box("woodlight", (0.95, -1.45, 0.14 + i * 0.08), (0.95, 0.36, 0.07), rot=(0, 0, 0.05 * i))
    cone("bark", (-1.9, -0.9, 0.2), 0.24, 0.2, 0.3, n=9)
    cone("woodlight", (-1.9, -0.9, 0.36), 0.19, 0.19, 0.02, n=9)


# --- Gorrakai -----------------------------------------------------------------

def ringer():
    orc("brown", "dark", (0.5, -0.45, 1.35), (0.35, -0.5, 1.05))
    limb("wood", (0.2, -0.45, 0.75), (0.75, -0.5, 1.75), 0.05)
    limb("cloth", (0.63, -0.5, 1.7), (0.95, -0.5, 1.9), 0.2, n=8)


@model(None)
def gorrakai_delivery_gong():
    ground("dirt", 2.75, 2.0, 11)
    for s in (1, -1):
        box("stonedark", (1.35 * s, 0.45, 0.45), (0.75, 0.75, 0.8), top=0.8)
        path("bone", [(1.35 * s, 0.45, 0.7), (1.7 * s, 0.45, 1.7), (1.55 * s, 0.42, 2.8), (0.95 * s, 0.4, 3.55)], 0.24, 0.05, n=7)
        ring("red", (1.68 * s, 0.45, 1.75), 0.24, 0.05, n=9)
    limb("wood", (-1.85, 0.45, 3.0), (1.85, 0.45, 3.0), 0.13, n=7)
    for s in (1, -1):
        limb("cloth", (0.55 * s, 0.4, 3.0), (0.55 * s, 0.35, 2.6), 0.03, n=4)
    # gong
    limb("brass", (0, 0.3, 1.85), (0, 0.42, 1.85), 1.05, n=20)
    ring("bark", (0, 0.35, 1.85), 1.05, 0.08, (PI / 2, 0, 0), 20)
    limb("gold", (0, 0.24, 1.85), (0, 0.3, 1.85), 0.72, 0.8, n=16)
    ball("brass", (0, 0.24, 1.85), (0.3, 0.14, 0.3))
    for i in range(5):  # kept Oaths are notched into the rim
        t = PI * (0.15 + i * 0.12)
        box("red", (0.9 * C(t), 0.27, 1.85 + 0.9 * SN(t)), (0.05, 0.05, 0.17), rot=(0, PI / 2 - t, 0))
    ball("bone", (0, 0.35, 3.25), (0.22, 0.24, 0.24), sub=1)
    eyes("black", 0.08, 0.14, 3.27, 0.06)
    # the Oath, on a hide
    for x in (1.75, 2.45):
        limb("wood", (x, -0.45, 0.05), (x, -0.4, 1.65), 0.05)
    sheet("hide", (1.75, -0.48, 1.55), (2.45, -0.48, 1.6), (2.4, -0.5, 0.65), (2.1, -0.52, 0.52), (1.8, -0.5, 0.68))
    for i in range(4):
        limb("red" if i < 3 else "dark", (1.9 + i * 0.13, -0.54, 0.95), (1.93 + i * 0.13, -0.54, 1.3), 0.022, n=4)
    # what was promised
    crate(-0.15, -1.15, 0.12, 0.5, 0.1)
    crate(0.42, -1.1, 0.12, 0.45, -0.15)
    crate(0.1, -1.1, 0.6, 0.4, 0.3)
    sack(-0.6, -1.3, 0.12, 1.1)
    sack(0.85, -1.35, 0.1, 1.0)
    put(ringer, (-1.35, -0.85, 0.12), 0.65, 0.78)
    flag(-2.2, 0.35, 1.9, 0.45, 0.9, 0.05)
    cone("dark", (2.15, 0.7, 0.45), 0.12, 0.25, 0.6, n=7)
    flames(2.15, 0.7, 0.72, 0.6)
    rocks("stone", ((-2.0, 1.0, 0.3), (0.3, 1.4, 0.35), (-1.0, 1.35, 0.25)))


# --- Blackquill ---------------------------------------------------------------

def clerk():
    crow()
    wing("feather", 1, ((0.6, -0.3, 0.75), (0.6, -0.2, 0.55), (0.5, -0.1, 0.42)))
    wing("feather", -1, ((0.45, -0.35, 0.95), (0.5, -0.25, 0.7), (0.45, -0.1, 0.45)))
    box("side_color", (0, 0.03, 0.8), (0.7, 0.6, 0.2), top=0.9)
    cone("black", (0, 0, 1.5), 0.3, 0.3, 0.04, n=9)
    cone("black", (0, 0, 1.6), 0.2, 0.17, 0.2, n=9)


@model(None)
def blackquill_dry_wharf():
    ground("dirtlight", 3.0, 2.1, 13)
    for x in (-2.2, -0.9, 0.5, 1.9):
        for y in (-0.95, 1.05):
            limb("bark", (x, y, 0), (x, y, 1.15 if y > 0 else 1.45), 0.13, 0.11, n=7)
    for i in range(11):
        box("wood" if i % 3 else "woodlight", (-2.35 + i * 0.45, 0.05, 1.02), (0.42, 2.15 + 0.12 * (i % 3), 0.1), rot=(0, 0, 0.015 * (i % 4 - 1)))
    for y in (-0.9, 1.0):
        limb("bark", (-2.5, y, 0.9), (2.4, y, 0.9), 0.08)
    # office made from a stern cabin
    box("bark", (1.35, 0.45, 1.75), (1.4, 1.05, 1.4), top=1.12)
    box("wood", (1.35, 0.42, 2.5), (1.8, 1.35, 0.12))
    prism("black", (1.35, 0.45, 2.55), 1.75, 1.3, 0.6)
    win(1.0, -0.13, 1.95, 0.34, 0.36)
    put(lambda: door(0, 0.5, 0.95, "wood"), (1.65, -0.12, 1.07))
    box("side_color", (1.35, -0.28, 2.42), (1.2, 0.05, 0.26))
    limb("dark", (0.6, -0.12, 2.2), (0.42, -0.35, 2.2), 0.025)
    ball("glow_amber", (0.42, -0.36, 2.05), 0.1, sub=1)
    # crane
    limb("bark", (-1.0, 0.6, 1.0), (-1.0, 0.6, 3.6), 0.13, 0.1)
    limb("bark", (-0.6, 0.6, 2.4), (-2.5, -0.35, 3.75), 0.09, 0.07)
    limb("dark", (-1.0, 0.6, 3.55), (-2.45, -0.33, 3.7), 0.02, n=4)
    limb("dark", (-2.42, -0.3, 3.7), (-2.42, -0.3, 2.55), 0.022, n=4)
    path("steel", [(-2.42, -0.3, 2.55), (-2.34, -0.3, 2.42), (-2.45, -0.3, 2.35)], 0.04, 0.03)
    crate(-2.42, -0.3, 1.78, 0.52, 0.25, mark="glow_blue")
    limb("wood", (-1.2, 0.35, 1.35), (-0.8, 0.35, 1.35), 0.16, n=8)
    # everyone else's Goods, with everyone else's marks
    crate(-0.35, -0.35, 1.07, 0.55, 0.1, mark="glow_red")
    crate(0.22, -0.3, 1.07, 0.48, -0.2, mark="leaf")
    crate(-0.08, -0.38, 1.6, 0.42, 0.35, mark="bee")
    limb("rust", (-0.95, -0.55, 1.07), (-0.95, -0.55, 1.6), 0.2, n=9)
    ring("dark", (-0.95, -0.55, 1.34), 0.21, 0.025, n=10)
    crate(0.15, 0.55, 1.07, 0.6, 0.0)
    # an anchor, waiting
    limb("dark", (-1.55, -1.45, 0.2), (-1.0, -1.15, 0.95), 0.055)
    path("dark", [(-1.95, -1.25, 0.45), (-1.75, -1.5, 0.2), (-1.5, -1.5, 0.15), (-1.2, -1.65, 0.3)], 0.06, 0.04)
    ring("dark", (-0.96, -1.13, 1.03), 0.1, 0.03, (PI / 2, 0, 0.5), 9)
    # ladder and clerk
    for x in (1.25, 1.65):
        limb("wood", (x, -1.5, 0.1), (x, -1.0, 1.1), 0.04)
    for i in range(4):
        limb("wood", (1.25, -1.42 + i * 0.12, 0.28 + i * 0.23), (1.65, -1.42 + i * 0.12, 0.28 + i * 0.23), 0.028)
    put(clerk, (0.85, -0.62, 1.07), -0.35, 0.66)
    limb("bark", (2.45, 0.1, 1.0), (2.45, 0.1, 3.4), 0.05)
    sheet("side_color", (2.45, 0.08, 3.35), (3.05, 0.02, 3.2), (2.45, 0.08, 2.95))


# --- Gilded Mire --------------------------------------------------------------

def teller():
    toad()
    box("side_color", (0.22, -0.33, 0.5), (0.24, 0.12, 0.4), rot=(0, 0.15, 0), mir=True)
    tophat("black", "gold", 1.3, 0.15)


@model(None)
def gilded_floating_bank():
    disc("water", (0, 0, 0.06), 2.9, 0.12, 18)
    ring("shell", (0, 0, 0.05), 2.9, 0.12, n=18)
    for x, y, r in ((-2.2, -1.1, 0.45), (-1.5, -1.9, 0.35), (2.1, -1.4, 0.4), (2.3, 0.9, 0.5), (-2.3, 0.7, 0.35)):
        disc("leafdark", (x, y, 0.15), r, 0.05, 10)
    ball("pink", (-2.2, -1.1, 0.25), (0.16, 0.16, 0.12), sub=1)
    # barge
    box("bark", (0, 0.15, 0.4), (3.7, 2.5, 0.55), top=1.08)
    box("gold", (0, 0.15, 0.66), (4.05, 2.75, 0.08))
    box("wood", (0, 0.15, 0.74), (3.9, 2.6, 0.08))
    for s in (1, -1):
        path("gold", [(1.95 * s, -0.9, 0.55), (2.3 * s, -1.05, 0.95), (2.15 * s, -1.05, 1.3)], 0.1, 0.05)
        limb("steel", (1.95 * s, 1.3, 0.75), (2.35 * s, 1.75, 0.1), 0.03, n=4)
    # bank
    box("stone", (0, 0.4, 0.88), (3.0, 1.9, 0.2))
    box("cloth", (0, 0.6, 1.65), (2.3, 1.3, 1.4))
    for x in (-1.25, -0.62, 0.62, 1.25):
        cone("cloth", (x, -0.35, 1.68), 0.14, 0.12, 1.4, n=9)
        box("gold", (x, -0.35, 2.37), (0.36, 0.34, 0.1))
        box("gold", (x, -0.35, 1.02), (0.36, 0.34, 0.1))
    box("cloth", (0, 0.3, 2.52), (3.05, 1.95, 0.22))
    prism("side_color", (0, 0.3, 2.62), 3.15, 2.05, 0.62)
    limb("gold", (0, -0.75, 2.82), (0, -0.7, 2.82), 0.2, n=12)
    cone("cloth", (0, 0.75, 3.2), 0.68, 0.62, 0.4, n=12)
    ball("gold", (0, 0.75, 3.4), (0.66, 0.66, 0.5))
    limb("gold", (0, 0.75, 3.85), (0, 0.75, 4.2), 0.05, 0.02)
    # a vault for a door, and tellers' windows
    limb("steel", (0, -0.08, 1.6), (0, -0.02, 1.6), 0.5, n=16)
    ring("gold", (0, -0.08, 1.6), 0.5, 0.05, (PI / 2, 0, 0), 16)
    valve((0, -0.15, 1.6), 0.22, "gold")
    win(-0.92, -0.07, 1.65, 0.3, 0.5, frame="gold")
    win(0.92, -0.07, 1.65, 0.3, 0.5, frame="gold")
    # deposits
    for x, y, n in ((1.55, -0.85, 9), (1.25, -0.95, 6), (1.72, -0.55, 5), (-1.6, -0.8, 4)):
        coins(x, y, 0.78, n)
    crate(-1.62, -0.45, 0.78, 0.42, 0.2, mark="gold")
    # scales that set the rate
    limb("gold", (-0.85, -0.85, 0.78), (-0.85, -0.85, 1.35), 0.035)
    limb("gold", (-1.15, -0.85, 1.28), (-0.55, -0.85, 1.4), 0.025)
    for x, z in ((-1.15, 1.02), (-0.55, 1.15)):
        limb("dark", (x, -0.85, z), (x, -0.85, z + 0.25), 0.01, n=3)
        cone("gold", (x, -0.85, z), 0.05, 0.14, 0.06, n=9)
    shard("glow_blue", (-1.15, -0.85, 1.1), 0.05, 0.16)
    put(teller, (0.45, -0.85, 0.78), 0.15, 0.55)
    # gangway
    box("wood", (0.0, -1.75, 0.45), (0.7, 1.15, 0.07), rot=(0.42, 0, 0))
    box("wine", (0.0, -1.76, 0.5), (0.42, 1.1, 0.03), rot=(0.42, 0, 0))


# --- Aeonshell ----------------------------------------------------------------

def hourglass(z=0.0, full=True):
    """0.8 high, centred."""
    for s in (1, -1):
        cone("wood", (0, 0, z + 0.4 * s), 0.24, 0.24, 0.07, n=8)
    cone("glass", (0, 0, z + 0.19), 0.04, 0.2, 0.36, n=8)
    cone("glass", (0, 0, z - 0.19), 0.2, 0.04, 0.36, n=8)
    if full:
        cone("orange", (0, 0, z + 0.14), 0.03, 0.15, 0.22, n=8)
    else:
        cone("orange", (0, 0, z - 0.3), 0.17, 0.05, 0.16, n=8)
    for i in range(3):
        t = i * 2 * PI / 3 + 0.5
        limb("brass", (0.21 * C(t), 0.21 * SN(t), z - 0.4), (0.21 * C(t), 0.21 * SN(t), z + 0.4), 0.022, n=4)


def keeper():
    tortoise()
    path("tort", [(0.42, -0.05, 1.1), (0.6, -0.3, 1.0), (0.45, -0.55, 1.15)], 0.1, 0.08)
    path("tort", [(-0.42, -0.05, 1.1), (-0.6, -0.3, 1.0), (-0.45, -0.55, 1.15)], 0.1, 0.08)


@model(None)
def aeonshell_sand_wheel():
    ground("stonedark", 2.8, 2.0, 15)
    z0, r0 = 2.05, 1.35
    for y in (-0.42, 0.72):
        for s in (1, -1):
            limb("wood", (1.15 * s, y, 0.1), (0.1 * s, y, z0 + 0.1), 0.12, 0.1)
    limb("dark", (0, -0.6, z0), (0, 0.9, z0), 0.13, n=8)
    limb("brass", (0, -0.62, z0), (0, -0.54, z0), 0.24, n=10)
    for y in (-0.2, 0.5):
        ring("woodlight", (0, y, z0), r0, 0.07, (PI / 2, 0, 0), 24)
        ring("wood", (0, y, z0), r0 * 0.55, 0.05, (PI / 2, 0, 0), 16)
        for i in range(4):
            t = i * PI / 4 + 0.2
            limb("wood", (-r0 * C(t), y, z0 - r0 * SN(t)), (r0 * C(t), y, z0 + r0 * SN(t)), 0.05)
    # eight hourglasses instead of buckets
    for i in range(8):
        t = i * PI / 4 + 0.2
        put(lambda: hourglass(0, C(t) > -0.1), (r0 * C(t), 0.15, z0 + r0 * SN(t)), 0, 0.95, (0, PI / 2 - t))
    # feed chute from the right, under an old shell
    limb("wood", (2.1, 0.15, 0.1), (2.1, 0.15, 2.75), 0.14)
    limb("wood", (2.45, 0.7, 0.1), (2.45, 0.7, 2.8), 0.12)
    cone("wood", (2.15, 0.25, 3.05), 0.28, 0.68, 0.65, n=8)
    cone("sand", (2.15, 0.25, 3.36), 0.62, 0.4, 0.1, n=8)
    box("woodlight", (1.55, 0.18, 2.78), (0.95, 0.4, 0.08), rot=(0, 0.35 - 0.7, 0))
    limb("orange", (1.18, 0.15, 2.65), (1.18, 0.15, 2.45), 0.06, 0.04)
    # heap and tally
    cone("sand", (-1.5, 0.0, 0.42), 0.95, 0.12, 0.75, n=11)
    cone("sand", (-0.9, 0.35, 0.3), 0.6, 0.1, 0.5, n=9)
    ball("shell", (-1.85, 1.05, 0.35), (0.75, 0.6, 0.75))
    for x, y, z in ((-2.0, 0.6, 0.8), (-1.6, 0.62, 0.85), (-2.35, 0.85, 0.55)):
        ball("moss", (x, y, z), (0.18, 0.12, 0.14), sub=1)
    # the ledger: one tablet per loan
    for i, h in enumerate((0.75, 0.62, 0.85)):
        x = 0.75 + i * 0.42
        box("stonelight", (x, -1.2, h / 2 + 0.08), (0.34, 0.12, h), rot=(0, 0, 0.1 * (i - 1)), top=0.9)
        for j in range(3 - i % 2):
            box("dark", (x, -1.28, 0.35 + j * 0.14), (0.2, 0.03, 0.03), rot=(0, 0, 0.1 * (i - 1)))
    box("side_color", (1.17, -1.27, 0.93 - 0.31), (0.1, 0.05, 0.12))
    put(keeper, (-0.55, -1.25, 0.12), 0.35, 0.7)
    limb("wood", (-0.05, -1.55, 0.1), (0.0, -0.75, 1.55), 0.05)
    ball("red", (0.0, -0.75, 1.6), 0.09, sub=1)
    flag(2.12, -0.05, 2.3, 0.45, 0.9)


# --- Cinderhoard --------------------------------------------------------------

def kobold(left=(0.4, -0.38, 0.85), right=(-0.42, -0.35, 0.8), vest="side_color"):
    small("kobold", "brown", "kobold", left, right, w=0.85, head=0.24)
    box("kobold", (0, -0.3, 1.12), (0.22, 0.3, 0.16), top=0.8)
    cone("bone", (0.13, 0.08, 1.43), 0.05, 0, 0.26, rot=(-0.4, 0.3, 0), n=5, mir=True)
    eyes("glow_amber", 0.12, -0.2, 1.26, 0.04)
    path("kobold", [(0, 0.12, 0.45), (0.05, 0.5, 0.25), (0.3, 0.75, 0.3)], 0.1, 0.02)
    box(vest, (0, -0.17, 0.66), (0.3, 0.04, 0.4), top=1.1)


def carrier(load="gold"):
    def fn():
        kobold((0.3, -0.25, 1.62), (-0.3, -0.25, 1.62))
        if load == "sack":
            ball("cloth", (0, -0.15, 1.85), (0.42, 0.32, 0.25), sub=1)
        elif load == "log":
            limb("bark", (-0.7, -0.2, 1.75), (0.7, -0.2, 1.75), 0.14, n=8)
        elif load == "ore":
            box("bark", (0, -0.2, 1.72), (0.6, 0.5, 0.12))
            rocks_at = ((-0.12, -0.2, 0.17), (0.15, -0.25, 0.14), (0.02, -0.1, 0.18))
            for x, y, r in rocks_at:
                ball("rust", (x, y, 1.88), r, sub=1)
        else:
            box("brown", (0, -0.2, 1.82), (0.6, 0.4, 0.34))
            box("gold", (0, -0.42, 1.82), (0.12, 0.05, 0.14))
    return fn


def dragon_head():
    """Asleep, chin on the ground, snout towards -X. The neck goes off to +X."""
    # skull and muzzle
    ball("dragon", (0, 0, 0.72), (0.8, 0.62, 0.62))
    box("dragon", (-0.95, 0, 0.62), (1.25, 0.86, 0.56), rot=(0, 0.06, 0), top=0.8)
    box("dragon", (-0.85, 0, 0.27), (1.3, 0.78, 0.28), top=1.05)
    limb("dark", (-1.55, -0.42, 0.42), (-0.2, -0.52, 0.44), 0.03, n=4)
    ball("dragon", (-1.48, 0, 0.72), (0.28, 0.4, 0.27))
    # nostrils
    for s in (1, -1):
        ball("orange", (-1.62, 0.22 * s, 0.85), (0.16, 0.14, 0.13), sub=1)
        ball("glow_red", (-1.74, 0.22 * s, 0.86), (0.07, 0.08, 0.07), sub=1)
    # closed eyes under heavy brows
    for s in (1, -1):
        ball("orange", (-0.28, 0.5 * s, 0.9), (0.24, 0.13, 0.15), rot=(0, 0.25, 0), sub=2)
        limb("dark", (-0.5, 0.62 * s, 0.84), (-0.08, 0.63 * s, 0.86), 0.028, n=4)
        ball("dragon", (-0.22, 0.46 * s, 1.08), (0.36, 0.17, 0.12), rot=(0, 0.2, 0), sub=1)
        path("bone", [(0.3, 0.35 * s, 1.1), (0.75, 0.5 * s, 1.45), (1.3, 0.52 * s, 1.5)], 0.14, 0.02, n=6)
        for i in range(4):
            cone("bone", (-1.35 + i * 0.27, 0.42 * s, 0.38), 0.045, 0, 0.17, n=4)
    for i in range(4):
        cone("dragon", (-0.75 + i * 0.32, 0, 1.0 + 0.11 * i), 0.09, 0, 0.26, n=4)


def snore_furnace():
    """The breath goes in at +X, the metal comes out at -X."""
    cone("stonedark", (0, 0, 0.75), 0.85, 0.62, 1.5, n=9)
    cone("stone", (0, 0, 1.55), 0.72, 0.72, 0.14, n=9)
    cone("stonedark", (0, 0, 2.1), 0.5, 0.32, 1.0, n=8)
    cone("dark", (0, 0, 2.65), 0.4, 0.4, 0.14, n=8)
    flames(0, 0, 2.65, 0.55)
    limb("dark", (0.6, 0, 0.8), (1.15, 0, 0.85), 0.24, 0.5, n=10)  # the bell mouth
    limb("glow_red", (1.15, 0, 0.85), (1.16, 0, 0.85), 0.4, n=10)
    ring("gold", (1.15, 0, 0.85), 0.5, 0.05, (0, PI / 2, 0), 12)
    put(lambda: door(0, 0.6, 0.75, "stone", inside="glow_red"), (-0.15, -0.82, 0.12), -0.1)
    box("side_color", (-0.1, -0.66, 1.3), (0.5, 0.06, 0.25))


@model(None)
def cinderhoard_snore_forge():
    ground("stonedark", 3.3, 2.1, 17)
    put(dragon_head, (0.95, 0.15, 0.12))
    # the rest of the dragon is inside the hill
    for x, y, r in ((2.35, 0.55, 1.15), (2.9, -0.2, 0.75), (1.7, 1.25, 0.95), (2.6, 1.3, 0.8), (0.7, 1.5, 0.55)):
        ball("stonedark", (x, y, r * 0.55), (r, r * 0.8, r), rot=(x, y, 0), sub=1)
    ball("dragon", (1.75, 0.35, 0.9), (0.8, 0.6, 0.72))
    put(snore_furnace, (-2.0, 0.15, 0.1))
    for i, (x, z) in enumerate(((-0.72, 1.0), (-0.72, 0.8))):
        limb("flame", (x + 0.06, 0.37 - i * 0.44, 0.98), (x - 0.18, 0.2 - i * 0.12, 0.95), 0.05, 0.15, n=6)
    # tapping channel and Hoard-plate
    box("stone", (-2.2, -1.25, 0.22), (0.5, 0.9, 0.16))
    box("glow_red", (-2.2, -1.22, 0.31), (0.14, 0.88, 0.03))
    for i in range(3):
        box("gold" if i else "glow_amber", (-1.65 + i * 0.36, -1.5, 0.22), (0.28, 0.45, 0.14), top=0.8)
    # quiet, please
    limb("wood", (0.25, -1.5, 0.1), (0.25, -1.5, 1.25), 0.05)
    box("woodlight", (0.25, -1.54, 1.15), (0.75, 0.06, 0.45))
    limb("dark", (0.07, -1.59, 1.15), (0.42, -1.59, 1.15), 0.02, n=4)
    for x, z in ((0.0, 1.07), (0.18, 1.23), (0.36, 1.07), (0.5, 1.23)):
        limb("dark", (x - 0.06, -1.59, z), (x + 0.06, -1.59, z), 0.018, n=4)
    put(carrier("ore"), (-0.55, -1.15, 0.13), -1.2, 0.62)
    put(kobold, (1.35, -1.2, 0.13), -0.5, 0.62)
    coins(1.85, -1.1, 0.1, 5)
    coins(2.1, -1.0, 0.1, 3)


@scene
def cinderhoard_quiet_shift():
    rnd = random.Random(4)
    ground("stonedark", 7.0, 5.0, 21, h=0.3, n=26)
    Z = 0.26
    # cave wall behind
    for i in range(15):
        x = -6.0 + i * 0.86
        h = 2.2 + 1.5 * SN(i * 0.75 + 0.5) ** 2 + rnd.random() * 0.7
        ball("scorch" if i % 3 == 1 else "stonedark", (x, 4.0 - 0.035 * x * x + rnd.random() * 0.3, h * 0.35), (0.95, 0.8, h * 0.72), rot=(0.1 * rnd.random(), 0.15 * rnd.random(), i), sub=1)
    # the Hoard, with the dragon asleep around it
    ball("gold", (2.0, 1.7, 0.35), (2.4, 1.55, 1.3))
    ball("gold", (3.6, 1.2, 0.3), (1.3, 1.0, 0.75))
    for i in range(46):
        t, r = rnd.random() * 6.28, rnd.random() ** 0.5
        x, y = 2.0 + 2.3 * r * C(t), 1.7 + 1.5 * r * SN(t)
        z = 0.35 + 1.3 * max(0, 1 - r * r) ** 0.5
        cone("bee" if i % 2 else "gold", (x, y, z), 0.13, 0.13, 0.05, rot=(rnd.random(), rnd.random(), 0), n=8)
    for x, y, z, g in ((0.9, 0.75, 1.2, "glow_blue"), (2.9, 0.75, 1.15, "glow_red"), (2.2, 0.5, 0.95, "glow_green"), (1.7, 1.2, 1.7, "glow_violet")):
        shard(g, (x, y, z), 0.16, 0.5, (0.4, 0.3 * x, 0))
    crate(2.6, 1.5, 1.5, 0.55, 0.4, "brown")
    # body, coiled
    pts = [(-0.2, 0.35, 0.95), (1.1, -0.35, 1.0), (2.6, -0.65, 1.05), (4.2, -0.15, 1.1), (5.1, 1.2, 1.1), (4.7, 2.5, 1.0), (3.2, 3.15, 0.8), (1.6, 3.2, 0.6)]
    rad = [0.5, 0.62, 0.78, 0.92, 0.95, 0.8, 0.55, 0.38]
    for (p, r), (q, s) in zip(zip(pts, rad), list(zip(pts, rad))[1:]):
        limb("dragon", (p[0], p[1], r * 0.85 + 0.1), (q[0], q[1], s * 0.85 + 0.1), r, s, n=9)
        ball("dragon", (q[0], q[1], s * 0.85 + 0.1), s * 1.03, sub=1)
    for i in range(14):
        k = i / 13 * 4.6
        j = int(k)
        f = k - j
        p = [pts[j][a] + (pts[j + 1][a] - pts[j][a]) * f for a in range(2)]
        r = rad[j] + (rad[j + 1] - rad[j]) * f
        cone("orange", (p[0], p[1], r * 1.85 + 0.2), 0.13, 0, 0.4, n=4)
    # a folded wing over the back
    sh = (4.0, 0.0, 1.95)
    path("dragon", [sh, (4.9, 1.3, 3.1), (5.7, 2.6, 2.3)], 0.13, 0.05)
    tips = [(3.3, 1.0, 1.7), (3.9, 2.3, 1.55), (4.8, 2.9, 1.5), (5.7, 2.6, 2.3)]
    for p, q in zip([sh] + tips, tips):
        sheet("orange", (4.9, 1.3, 3.1), p, q)
        limb("dragon", (4.9, 1.3, 3.1), q, 0.05, 0.02, n=4)
    # front leg as a pillow
    path("dragon", [(3.4, -0.9, 0.9), (2.5, -1.55, 0.55), (1.5, -1.45, 0.4)], 0.36, 0.2)
    for i in range(3):
        limb("bone", (1.45, -1.62 + i * 0.17, 0.4), (1.15, -1.66 + i * 0.19, 0.32), 0.07, 0.02)
    put(dragon_head, (-0.55, 0.55, Z - 0.05), 0.08, 1.15)
    # the forge at its nose
    put(snore_furnace, (-4.05, 0.55, Z), 0, 1.2)
    for i in (0, 1):
        limb("flame", (-2.62, 0.68 - i * 0.5, 1.2), (-2.78, 0.6 - i * 0.2, 1.22), 0.06, 0.16, n=6)
    box("stone", (-4.4, -1.15, Z + 0.1), (0.6, 1.1, 0.2))
    box("glow_red", (-4.4, -1.15, Z + 0.21), (0.18, 1.08, 0.03))
    for i in range(4):
        box("glow_amber" if i == 0 else "gold", (-5.2 + i * 0.42, -2.05, Z + 0.1), (0.34, 0.5, 0.16), top=0.8)
    for i in range(6):
        box("gold", (-5.6 + 0.36 * (i % 3), -0.7 + 0.03 * i, Z + 0.1 + 0.16 * (i // 3)), (0.32, 0.55, 0.15), top=0.8)
    # the night shift, on its toes
    for i, (x, y, load, turn) in enumerate(((4.7, -2.65, "log", -1.35), (3.2, -2.85, "ore", -1.4), (1.7, -2.75, "sack", -1.45), (0.2, -2.9, "ore", -1.5))):
        put(carrier(load), (x, y, Z), turn, 0.8, (0, 0.05))
    # one has dropped a pot. Everybody looks.
    put(lambda: kobold((0.28, -0.3, 1.3), (-0.28, -0.3, 1.3)), (-1.35, -2.75, Z), -0.5, 0.8)
    for x, y, r in ((-1.75, -3.3, 0.2), (-1.4, -3.45, 0.14), (-1.95, -3.55, 0.12), (-1.55, -3.65, 0.09)):
        cone("clay", (x, y, Z + 0.08), r, r * 0.6, 0.16, rot=(0.5 * x, 0.4, x), n=6)
    cone("sand", (-1.65, -3.42, Z + 0.03), 0.4, 0.2, 0.06, n=8)
    # the foreman and the sign
    put(lambda: kobold((0.35, -0.35, 1.7), (-0.06, -0.52, 1.1), "wine"), (-2.65, -2.0, Z), 0.75, 0.88)
    limb("wood", (-3.6, -3.75, Z), (-3.6, -3.75, 1.3), 0.06)
    box("woodlight", (-3.6, -3.8, 1.15), (1.0, 0.07, 0.6))
    ball("dragon", (-3.65, -3.85, 1.13), (0.24, 0.04, 0.12), sub=1)
    limb("red", (-3.95, -3.86, 0.95), (-3.25, -3.86, 1.35), 0.03, n=4)
    # banners and torches
    for x in (-5.6, -2.3):
        flag(x, 2.6, 2.9, 0.7, 1.5, 0.2)
    for x, y in ((-5.9, 1.4), (6.0, -1.6)):
        limb("wood", (x, y, Z), (x, y, 1.6), 0.06)
        flames(x, y, 1.6, 0.5)
    coins(0.9, -2.2, Z, 4)
    coins(4.0, -2.0, Z, 6)
    coins(5.3, -1.9, Z, 3)
    rocks("stone", ((-6.0, -1.2, 0.45), (5.8, -2.6, 0.4), (-5.3, -3.0, 0.35), (2.6, -3.9, 0.3)))


# --- Rimefolk -----------------------------------------------------------------

def frozen(kind):
    """One clear block, 0.8 wide, with a Good inside. Centred."""
    if kind == "fish":
        for z in (-0.15, 0.12):
            ball("orange", (-0.05, -0.1, z), (0.24, 0.07, 0.1), sub=1)
            cone("orange", (0.23, -0.1, z), 0.02, 0.1, 0.14, rot=(0, PI / 2, 0), n=4)
    elif kind == "meat":
        ball("flesh", (0.05, 0, 0.03), (0.2, 0.14, 0.17), rot=(0, 0.5, 0), sub=1)
        limb("bone", (-0.08, 0, -0.06), (-0.27, 0, -0.18), 0.04)
    elif kind == "bread":
        for x, z in ((-0.12, -0.12), (0.12, -0.12), (0.0, 0.1)):
            ball("furlight", (x, 0, z), (0.15, 0.1, 0.1), sub=1)
    elif kind == "berries":
        for i in range(7):
            ball("wine", (0.13 * C(i * 0.9), 0.05 * (i % 2), 0.13 * SN(i * 0.9)), 0.08, sub=1)
    elif kind == "herbs":
        for i in range(3):
            limb("leafdark", (0, 0, -0.22), (-0.15 + 0.15 * i, 0, 0.2), 0.04, 0.09, n=5)
    else:
        box("wood", (0, -0.05, 0), (0.42, 0.3, 0.36))
    m = mat("clearice").node_tree.nodes["Principled BSDF"]
    m.inputs["Alpha"].default_value = 0.2
    m.inputs["Emission Strength"].default_value = 0.12
    box("clearice", (0, 0, 0), (0.8, 0.72, 0.72))
    for x, z, w, h in ((0, 0.36, 0.86, 0.07), (0, -0.36, 0.86, 0.07), (0.4, 0, 0.07, 0.76), (-0.4, 0, 0.07, 0.76)):
        box("ice", (x, -0.36, z), (w, 0.05, h))


def porter():
    penguin()
    path("feather", [(0.34, 0, 0.95), (0.5, -0.2, 0.8), (0.3, -0.5, 0.85)], 0.1, 0.05, mir=True)
    ball("side_color", (0, -0.03, 1.03), (0.3, 0.29, 0.09), sub=1)


@model(None)
def rimefolk_frozen_larder():
    ground("snow", 3.3, 2.0, 23)
    kinds = [["fish", "meat", "bread"], ["berries", "crate", "fish"], ["bread", "herbs", "meat"]]
    for r in range(3):
        for c in range(3):
            put(lambda: frozen(kinds[r][c]), (-0.88 + c * 0.88, 0.0, 0.62 + r * 0.8))
    for x in (-1.36, 1.36):  # the frame, packed snow
        box("ice", (x, 0.15, 1.42), (0.24, 1.05, 2.6), top=0.95)
    for z in (0.2, 2.68):
        box("snow", (0, 0.15, z), (3.0, 1.1, 0.2))
    box("murk", (0, 0.5, 1.42), (2.7, 0.2, 2.5))
    prism("snow", (0, 0.15, 2.76), 3.4, 1.55, 0.75)
    for x, h in ((-1.4, 0.5), (-0.9, 0.3), (-0.3, 0.38), (0.35, 0.28), (0.85, 0.45), (1.4, 0.36)):
        cone("ice", (x, -0.6, 2.72 - h / 2), 0.0, 0.07, h, n=5)
    box("side_color", (0, -0.66, 2.98), (0.8, 0.05, 0.3))
    limb("wood", (0, 0.2, 3.4), (0, 0.2, 4.1), 0.035)
    sheet("side_color", (0, 0.2, 4.08), (0.65, 0.12, 3.9), (0, 0.2, 3.7))
    # one block is out, on its way down the lane
    pts = [(1.45, 0.05, 1.5), (3.2, -0.7, 0.3)]
    for i, (p, q) in enumerate(zip(pts, pts[1:])):
        d = Vector(q) - Vector(p)
        n = Vector((-d.y, d.x, 0)).normalized() * 0.38
        sheet("ice", tuple(Vector(p) + n), tuple(Vector(q) + n), tuple(Vector(q) - n), tuple(Vector(p) - n))
        for s in (1, -1):
            limb("snow", tuple(Vector(p) + n * s), tuple(Vector(q) + n * s), 0.09, n=5)
        limb("snow", (p[0], p[1], 0.05), (p[0], p[1], p[2] - 0.05), 0.22, 0.14)
    put(lambda: frozen("fish"), (2.4, -0.36, 1.13), -0.4, 0.62, (0, 0.56))
    # hoist
    limb("wood", (-1.7, -0.45, 0.1), (-1.7, -0.45, 3.0), 0.08)
    limb("wood", (-1.95, -0.3, 2.85), (-0.7, -1.0, 2.95), 0.06)
    limb("dark", (-0.85, -0.93, 2.92), (-0.85, -0.93, 1.75), 0.016, n=4)
    path("dark", [(-1.1, -0.93, 1.35), (-1.12, -0.93, 1.6), (-0.85, -0.93, 1.75), (-0.58, -0.93, 1.6), (-0.6, -0.93, 1.35)], 0.03)
    put(lambda: frozen("berries"), (-0.85, -0.93, 1.3), 0.1, 0.62)
    put(porter, (0.35, -1.25, 0.12), 0.25, 0.68)
    put(porter, (-1.75, -1.25, 0.1), 0.6, 0.62)
    for x, y, r in ((-2.2, 0.6, 0.42), (-1.95, 1.05, 0.32), (2.1, 1.0, 0.45)):
        ball("snow", (x, y, r * 0.4), (r, r, r * 0.7), sub=1)


# --- Pyrekin ------------------------------------------------------------------

def spark(up=False):
    """A small flame with legs."""
    limb("flame", (0.1, 0, 0.45), (0.14, 0, 0.0), 0.09, 0.05, mir=True)
    cone("flame", (0, 0, 0.7), 0.17, 0.26, 0.55, n=7)
    ball("flameyellow", (0, -0.03, 1.12), (0.2, 0.19, 0.2), sub=1)
    for x, h, r in ((0, 0.62, 0.17), (0.12, 0.4, 0.1), (-0.12, 0.45, 0.1)):
        cone("flame", (x, 0.05, 1.2 + h / 2), r, 0, h, rot=(0, x, 0), n=6)
    eyes("black", 0.07, -0.18, 1.13, 0.035)
    for s in (1, -1):
        path("flame", [(0.24 * s, 0, 0.9), (0.42 * s, -0.12, 0.95 if up else 0.7), (0.4 * s, -0.4, 1.25 if up else 0.75)], 0.07, 0.04)


@model(None)
def pyrekin_live_crucible():
    ground("scorch", 2.9, 2.0, 25)
    # two stone towers hold the trunnions
    for s in (1, -1):
        box("stonedark", (1.45 * s + 0.2, 0.45, 1.15), (0.62, 0.95, 2.1), top=0.75)
        box("dark", (1.35 * s + 0.2, 0.45, 2.3), (0.5, 0.6, 0.3))
        box("side_color", (1.45 * s + 0.2, -0.05, 1.3), (0.34, 0.05, 0.95), rot=(-0.09, 0, 0))
    limb("steel", (-1.35, 0.45, 2.3), (1.75, 0.45, 2.3), 0.12, n=8)
    # the pot, tipped towards us
    def pot():
        cone("dark", (0, 0, -0.35), 0.55, 0.92, 1.0, n=12)
        ball("dark", (0, 0, -0.85), (0.56, 0.56, 0.3))
        ring("rust", (0, 0, 0.13), 0.92, 0.09, n=14)
        ring("rust", (0, 0, -0.45), 0.77, 0.05, n=14)
        cone("glow_red", (0, 0, 0.17), 0.86, 0.86, 0.05, n=12)
        cone("glow_amber", (0, -0.3, 0.21), 0.55, 0.5, 0.03, n=9)
        box("rust", (0, -0.98, 0.12), (0.4, 0.35, 0.12))
    put(pot, (0.2, 0.45, 2.35), 0, 1.0, (0.55, 0))
    path("glow_amber", [(0.2, -0.55, 1.95), (0.2, -0.72, 1.6), (0.2, -0.77, 0.5)], 0.09, 0.06)
    # moulds
    for i in range(4):
        x = -0.62 + i * 0.55
        box("stone", (x, -0.9, 0.3), (0.48, 0.85, 0.32))
        box("glow_amber" if i == 1 else ("glow_red" if i == 2 else "steel"), (x, -0.9, 0.46), (0.3, 0.66, 0.04))
    # flames that agreed to be fuel
    flames(0.2, 0.55, 0.15, 1.35)
    flames(-0.35, 0.75, 0.15, 0.9)
    flames(0.75, 0.75, 0.15, 0.9)
    put(lambda: spark(True), (-1.95, -0.85, 0.12), 0.7, 0.8)
    put(spark, (1.75, -1.15, 0.12), -0.5, 0.62)
    # stairs up to the fire, and the tilting gear
    for i in range(3):
        box("stonedark", (-1.35 + i * 0.0, -0.35 + i * 0.22, 0.2 + i * 0.12), (0.75, 0.25, 0.25 + i * 0.22))
    gearwheel("rust", (2.25, 0.05, 2.25), 0.42)
    limb("dark", (1.9, 0.45, 2.25), (2.25, 0.05, 2.25), 0.07)
    path("dark", [(2.55, 0.02, 2.0), (2.62, -0.1, 1.2), (2.5, -0.35, 0.1)], 0.03)
    # Ash, and the bricks made from it
    cone("grey", (-2.0, 0.65, 0.35), 0.7, 0.1, 0.6, n=9)
    cone("grey", (-2.35, 0.1, 0.22), 0.4, 0.06, 0.35, n=8)
    for i in range(6):
        box("stonelight", (1.0 + (i % 3) * 0.34, -1.55 + 0.02 * i, 0.2 + 0.15 * (i // 3)), (0.3, 0.22, 0.13))
    path("scorch", [(2.3, 1.05, 0.1), (2.2, 1.15, 1.4), (1.85, 1.1, 2.5)], 0.2, 0.04)
    path("scorch", [(-1.9, 1.15, 0.1), (-1.75, 1.2, 1.5), (-1.35, 1.1, 2.7)], 0.2, 0.04)


run(__file__)
