"""Models for the Short Economy page. Run through ../render.sh."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Matrix

kit.EDGED.discard("side_color")   # thin flags get scribbles from the worn edges
colour("rival", "6a3a30")      # the colour of a second Side
colour("rival2", "8a7440")     # and of a third
colour("ground", "5d5a45")
colour("dirt", "6b5a46")
colour("plaster", "8f8873")
colour("canvas", "9a8a6a")
colour("canvasdark", "6e5f48")
colour("slate", "3a4048")
colour("up", "5f8a56")
colour("down", "a04a38")
colour("ember", "4a2c22")


def put(fn, at=(0, 0, 0), turn=0.0, k=1.0):
    """Runs fn and moves, turns and scales everything it made."""
    before = set(bpy.data.objects)
    fn()
    m = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(k, 4)
    for o in set(bpy.data.objects) - before:
        o.matrix_basis = m @ o.matrix_basis
    kit._necks.clear()      # no head shrinking for groups


def person(coat="cloth", legs="dark", hat=None, left=(0.36, -0.12, 0.8), right=(-0.36, -0.12, 0.8), skin="skin", apron=None):
    """A sober figure 1.75 high."""
    limb(legs, (0.11, 0, 0.82), (0.13, 0, 0.1), 0.1, 0.075, mir=True)
    box("dark", (0.13, -0.05, 0.06), (0.14, 0.3, 0.12), mir=True)
    box(coat, (0, 0, 1.08), (0.36, 0.24, 0.6), top=1.18)
    box(coat, (0, 0, 0.76), (0.4, 0.28, 0.18), top=0.9)
    limb(skin, (0, 0, 1.36), (0, 0, 1.48), 0.06)
    ball(skin, (0, -0.02, 1.58), (0.125, 0.13, 0.155))
    ball("bark", (0, 0.03, 1.63), (0.13, 0.13, 0.13), sub=1)
    for h, s in ((left, 1), (right, -1)):
        sh = (0.22 * s, 0, 1.3)
        el = ((sh[0] + h[0]) / 2 + 0.05 * s, (sh[1] + h[1]) / 2 + 0.05, (sh[2] + h[2]) / 2 - 0.05)
        path(coat, [sh, el, h], 0.075, 0.055)
        ball(skin, h, 0.06, sub=1)
    if apron:
        box(apron, (0, -0.15, 0.88), (0.3, 0.04, 0.62))
    if hat == "flat":
        cone("dark", (0, -0.02, 1.7), 0.17, 0.14, 0.08, n=9)
        box("dark", (0, -0.17, 1.67), (0.2, 0.12, 0.025))
    elif hat == "top":
        cone("black", (0, 0, 1.68), 0.21, 0.21, 0.025, n=10)
        cone("black", (0, 0, 1.8), 0.13, 0.14, 0.24, n=10)
    elif hat == "hood":
        cone("dark", (0, 0.02, 1.66), 0.19, 0.03, 0.34, n=8)
        cone("dark", (0, 0.02, 1.42), 0.27, 0.16, 0.2, n=8)
    elif hat:
        cone(hat, (0, 0, 1.68), 0.24, 0.22, 0.03, n=10)
        cone(hat, (0, 0, 1.75), 0.13, 0.11, 0.13, n=9)


def robot(body="steel", left=(0.42, -0.2, 0.7), right=(-0.42, -0.2, 0.7), trim="side_color"):
    """A plain Clanker Worker 1.6 high."""
    box("dark", (0.16, -0.03, 0.07), (0.2, 0.36, 0.14), mir=True)
    limb("dark", (0.16, 0, 0.1), (0.14, 0, 0.6), 0.06, mir=True)
    box(body, (0, 0, 0.92), (0.56, 0.42, 0.66), top=1.1)
    box(trim, (0, -0.22, 0.95), (0.3, 0.05, 0.3))
    box("grey", (0, -0.02, 1.4), (0.36, 0.34, 0.26))
    box("black", (0, -0.2, 1.41), (0.3, 0.03, 0.11))
    box("glow_amber", (0.07, -0.22, 1.41), (0.07, 0.02, 0.06), mir=True)
    limb("dark", (0.12, 0.05, 1.5), (0.12, 0.05, 1.72), 0.015)
    for h, s in ((left, 1), (right, -1)):
        path("grey", [(0.32 * s, 0, 1.15), (0.42 * s, 0.02, 0.92), h], 0.06, 0.05)
        ball("dark", h, 0.08, sub=1)


def crate(x, y, z, s=0.5, m="wood", turn=0.0):
    c, sn = math.cos(turn), math.sin(turn)
    box(m, (x, y, z + s / 2), (s, s, s), rot=(0, 0, turn))
    for zz in (0.08, 0.92):
        box("bark", (x, y, z + s * zz), (s * 1.06, s * 1.06, s * 0.12), rot=(0, 0, turn))
    box("bark", (x + sn * s * 0.52, y - c * s * 0.52, z + s / 2), (s * 0.12, s * 0.05, s * 0.8), rot=(0, 0.6, turn))


def barrel(x, y, z, r=0.24, h=0.62, m="wood"):
    cone(m, (x, y, z + h * 0.25), r * 0.85, r, h * 0.5, n=10)
    cone(m, (x, y, z + h * 0.75), r, r * 0.85, h * 0.5, n=10)
    for q in (0.22, 0.78):
        cone("dark", (x, y, z + h * q), r * 0.98, r * 0.98, h * 0.07, n=10)


def sack(x, y, z, k=1.0, m="canvas"):
    ball(m, (x, y, z + 0.2 * k), (0.23 * k, 0.2 * k, 0.24 * k), sub=1)
    cone(m, (x, y, z + 0.46 * k), 0.06 * k, 0.1 * k, 0.12 * k, n=6)


def lantern(x, y, z, k=1.0, m="glow_amber"):
    box(m, (x, y, z), (0.13 * k, 0.13 * k, 0.2 * k))
    for s in (1, -1):
        box("dark", (x, y, z + 0.12 * k * s), (0.2 * k, 0.2 * k, 0.05 * k))
    for a in (1, -1):
        for b in (1, -1):
            box("dark", (x + 0.075 * k * a, y + 0.075 * k * b, z), (0.025 * k, 0.025 * k, 0.22 * k))


def pole_lamp(x, y, h=2.6, side=1):
    limb("bark", (x, y, 0), (x, y, h), 0.06)
    limb("bark", (x, y, h - 0.1), (x + 0.4 * side, y, h), 0.035)
    lantern(x + 0.4 * side, y, h - 0.22, 1.25)


def planks_floor(m, x0, x1, y0, y1, z, n):
    d = (y1 - y0) / n
    for i in range(n):
        box(m if i % 3 else "bark", ((x0 + x1) / 2 + (0.05 if i % 2 else -0.04), y0 + d * (i + 0.5), z), (x1 - x0, d * 0.94, 0.1))


def slab(w=14.0, d=10.0, m="ground"):
    """The ground of a diorama, with a broken edge."""
    rnd = random.Random(7)
    box("ember", (0, 0, 0.12), (w, d, 0.24))
    box(m, (0, 0, 0.3), (w - 0.1, d - 0.1, 0.16))
    for i in range(20):
        s = 1 if i % 2 else -1
        x = rnd.uniform(-w / 2, w / 2)
        ball("dirt", (x, s * (d / 2 - 0.1), 0.12), (rnd.uniform(0.4, 0.9), 0.3, 0.22), sub=1)
        ball("dirt", (s * (w / 2 - 0.1), rnd.uniform(-d / 2, d / 2), 0.12), (0.3, rnd.uniform(0.4, 0.8), 0.22), sub=1)
    for i in range(12):
        ball(m, (rnd.uniform(-w * 0.45, w * 0.45), rnd.uniform(-d * 0.45, d * 0.45), 0.33), (rnd.uniform(0.6, 1.3), rnd.uniform(0.4, 0.9), 0.09), sub=1)


G = 0.38    # height of the ground of a diorama


# --- buildings

@model(5.4)
def exchange():
    box("stonedark", (0, 0.4, 0.12), (7.4, 4.0, 0.24))
    box("stone", (0, 0.5, 0.36), (6.8, 3.4, 0.24))
    for i in range(3):
        box("stone", (0, -1.4 - i * 0.28, 0.42 - i * 0.14), (4.4 + i * 0.3, 0.32, 0.14))
    box("plaster", (0, 0.8, 2.2), (6.2, 2.5, 3.5))
    # three dark arches, with the price board over them
    for x in (-1.9, 0, 1.9):
        box("black", (x, -0.46, 1.15), (0.95, 0.06, 1.35))
        limb("black", (x, -0.49, 1.8), (x, -0.43, 1.8), 0.475, n=16)
        for s in (-1, 1):
            box("stone", (x + 0.56 * s, -0.5, 1.15), (0.18, 0.2, 1.4))
    for x in (-3.0, -0.95, 0.95, 3.0):
        cone("stonelight", (x, -0.6, 1.4), 0.2, 0.17, 1.9, n=9)
        box("stone", (x, -0.6, 2.4), (0.46, 0.4, 0.14))
    box("slate", (0, -0.62, 3.3), (5.7, 0.16, 1.55))
    box("wood", (0, -0.66, 4.12), (6.0, 0.26, 0.14))
    box("wood", (0, -0.66, 2.52), (6.0, 0.26, 0.12))
    for s in (-1, 1):
        box("wood", (2.92 * s, -0.66, 3.3), (0.16, 0.26, 1.7))
    goods = ("wood", "rust", "glow_blue", "stonelight", "clay", "leaf", "gold", "steel", "canvas")
    heights = (0.35, 0.6, 0.95, 0.3, 0.45, 0.72, 0.5, 0.84, 0.4)
    for i, (g, h) in enumerate(zip(goods, heights)):
        x = -2.4 + i * 0.6
        box(g, (x, -0.73, 2.74), (0.24, 0.08, 0.2))
        box("up" if i % 3 else "down", (x, -0.72, 2.95 + h * 0.5), (0.26, 0.06, h))
        cone("glow_green" if i % 3 else "glow_red", (x, -0.74, 3.05 + h + 0.06), 0.1, 0, 0.14, rot=(0, 0 if i % 3 else PI, 0), n=3)
    # roof and bell
    box("slate", (0, 0.7, 4.12), (6.7, 3.2, 0.2))
    box("slate", (0, 0.8, 4.4), (5.6, 2.4, 0.4), top=0.8)
    for x in (-0.55, 0.55):
        for y in (0.4, 1.3):
            box("stonelight", (x, y, 5.15), (0.16, 0.16, 1.2))
    cone("slate", (0, 0.85, 6.1), 1.05, 0.05, 0.75, rot=(0, 0, PI / 4), n=4)
    cone("gold", (0, 0.85, 5.2), 0.36, 0.17, 0.5, n=10)
    ball("gold", (0, 0.85, 5.45), 0.19, sub=1)
    ball("dark", (0, 0.85, 4.93), 0.08, sub=1)
    # a clerk on a ladder moving a price
    for x in (1.65, 1.97):
        limb("woodlight", (x, -1.75, 0.45), (x, -0.8, 3.0), 0.035)
    for i in range(8):
        t = 0.08 + i * 0.12
        limb("woodlight", (1.63, -1.75 + 0.95 * t, 0.45 + 2.55 * t), (1.99, -1.75 + 0.95 * t, 0.45 + 2.55 * t), 0.022)
    put(lambda: person("wine", hat="flat", left=(0.25, 0.42, 1.75), right=(-0.2, 0.3, 1.3)), (1.8, -1.45, 1.6), PI)
    put(lambda: person("navy", hat="top"), (-1.2, -2.35, 0.0), 0.4)
    put(lambda: person("moss", hat="canvas", left=(0.3, -0.3, 1.2)), (-0.5, -2.5, 0.0), -0.7)
    crate(-3.0, -1.7, 0.0, 0.55, turn=0.2)
    barrel(-2.45, -1.95, 0.0)
    sack(-3.35, -2.2, 0.0)


@model(1.222)
def scheme_tells():
    """What Schemes that hit no building leave behind, side by side: painted crates, straw with a hat in it, and a desk where somebody reads another Side's books."""
    # a pile that is a painted front: two rows of flat boards with crates on them, leaning on props, one fallen over
    for i, (x, z, s) in enumerate(((-2.75, 0.0, 0.62), (-2.05, 0.0, 0.62), (-2.42, 0.64, 0.56))):
        m = "woodlight" if i % 2 else "wood"
        box(m, (x, -0.02 * i, z + s / 2), (s, 0.05, s))
        for zz in (0.08, 0.92):
            box("bark", (x, -0.03 - 0.02 * i, z + s * zz), (s * 1.02, 0.05, s * 0.12))
        limb("bark", (x - s * 0.4, -0.06 - 0.02 * i, z + s * 0.12), (x + s * 0.4, -0.06 - 0.02 * i, z + s * 0.88), 0.03)
    for x in (-2.75, -2.05):
        limb("wood", (x, 0.02, 0.52), (x, 0.48, 0.02), 0.025)
    crate(-1.45, 0.15, 0.0, 0.46, turn=0.35)
    cone("steel", (-1.4, -0.42, 0.09), 0.09, 0.11, 0.18, n=9)
    cone("wine", (-1.4, -0.42, 0.185), 0.095, 0.095, 0.015, n=9)
    limb("woodlight", (-1.47, -0.42, 0.1), (-1.25, -0.42, 0.34), 0.018)
    # straw, trodden down the steps, and the hat it lost
    rnd = random.Random(5)
    ball("gold", (0.0, 0.05, 0.05), (0.42, 0.3, 0.12), sub=2)
    for i in range(46):
        a, r = rnd.uniform(0, 2 * PI), rnd.uniform(0.05, 0.62)
        x, y, b = r * math.cos(a), 0.05 + r * 0.75 * math.sin(a), rnd.uniform(0, 2 * PI)
        z = max(0.02, 0.15 - r * 0.22)
        limb("canvas" if i % 3 else "gold", (x, y, z), (x + 0.2 * math.cos(b), y + 0.2 * math.sin(b), z + rnd.uniform(0.0, 0.1)), 0.012)
    cone("dark", (0.1, -0.02, 0.2), 0.24, 0.22, 0.03, rot=(0.25, 0.1, 0), n=12)
    cone("dark", (0.11, -0.05, 0.31), 0.13, 0.14, 0.22, rot=(0.25, 0.1, 0), n=12)
    cone("wine", (0.105, -0.03, 0.235), 0.138, 0.138, 0.05, rot=(0.25, 0.1, 0), n=12)
    # a reading desk with an open ledger, a lamp over it and more books below
    for x in (1.75, 2.45):
        for y in (-0.2, 0.22):
            limb("bark", (x, y, 0.0), (x, y, 0.62), 0.03)
    box("wood", (2.1, 0.0, 0.66), (0.92, 0.6, 0.07))
    for s in (-1, 1):
        box("paper", (2.03 + 0.15 * s, -0.04, 0.73), (0.29, 0.38, 0.04), rot=(0, -0.12 * s, 0))
    for i, m in enumerate(("wine", "navy", "moss")):
        box(m, (2.1, 0.05, 0.05 + i * 0.09), (0.44 - i * 0.03, 0.32, 0.085), rot=(0, 0, 0.15 * i))
    limb("dark", (2.44, 0.18, 0.7), (2.44, 0.18, 1.12), 0.022)
    limb("dark", (2.44, 0.18, 1.12), (2.28, 0.05, 1.2), 0.022)
    lantern(2.28, 0.05, 1.05, 1.15)


@model(2.75)
def later_tells():
    """What the Schemes on land and paperwork put up, side by side: a forged stake, a toll gate with its keeper, an Inspector, a closed window, a brass plate, lamps for a night shift and bunting over a table with cake."""
    # a stake much like a real one, with a very convincing seal the wrong way round
    limb("woodlight", (-6.9, 0.0, 0.0), (-6.9, 0.0, 2.0), 0.06, 0.05)
    box("canvasdark", (-6.63, 0.0, 1.78), (0.46, 0.03, 0.36), rot=(0, 0.06, 0))
    box("wood", (-6.9, -0.08, 1.15), (0.66, 0.05, 0.46), rot=(0, -0.05, 0))
    box("paper", (-6.9, -0.12, 1.16), (0.5, 0.02, 0.34), rot=(0, -0.05, 0))
    cone("wine", (-6.77, -0.15, 1.08), 0.09, 0.09, 0.03, rot=(PI / 2, 0, 0), n=12)
    for x in (-6.8, -6.74):
        limb("wine", (x, -0.14, 1.03), (x - 0.02, -0.14, 0.9), 0.018)
    for s in (-1, 1):
        limb("bark", (-6.9 + 0.3 * s, -0.12, 0.02), (-6.9 + 0.06 * s, 0.0, 0.42), 0.03)
    # the gate: two posts, a striped arm with a counterweight, and a board with a coin on it
    limb("bark", (-5.2, 0.0, 0.0), (-5.2, 0.0, 1.3), 0.09)
    limb("bark", (-2.75, 0.0, 0.0), (-2.75, 0.0, 1.0), 0.07)
    for i in range(9):
        box("plaster" if i % 2 else "down", (-5.0 + i * 0.28, -0.02, 1.05), (0.285, 0.09, 0.13))
    box("dark", (-5.42, 0.0, 1.05), (0.3, 0.24, 0.3))
    limb("bark", (-5.2, 0.08, 1.2), (-5.2, 0.08, 2.1), 0.05)
    box("woodlight", (-5.2, 0.0, 1.9), (0.62, 0.06, 0.5))
    cone("gold", (-5.2, -0.05, 1.9), 0.16, 0.16, 0.04, rot=(PI / 2, 0, 0), n=14)
    put(lambda: person("navy", hat="flat", left=(0.34, -0.3, 1.2), right=(-0.2, -0.38, 1.05)), (-3.35, -0.42, 0.0), -0.2)
    box("paper", (-3.55, -0.88, 1.08), (0.26, 0.03, 0.34), rot=(-0.4, 0, -0.2))
    # somebody with a very clean hat and a magnifying glass
    def inspector():
        person("slate", hat=None, left=(0.3, -0.42, 1.25), right=(-0.38, -0.05, 0.78))
        cone("plaster", (0, 0, 1.69), 0.22, 0.22, 0.03, n=14)
        cone("plaster", (0, 0, 1.83), 0.14, 0.15, 0.26, n=14)
        cone("wine", (0, 0, 1.735), 0.148, 0.148, 0.06, n=14)
        limb("bark", (0.3, -0.44, 1.2), (0.3, -0.5, 1.38), 0.022)
        ring("gold", (0.3, -0.53, 1.5), 0.11, 0.02, rot=(PI / 2, 0, 0), n=14)
        cone("glass", (0.3, -0.53, 1.5), 0.1, 0.1, 0.015, rot=(PI / 2, 0, 0), n=14)
        box("bark", (-0.38, -0.06, 0.58), (0.14, 0.42, 0.3))
        box("gold", (-0.38, -0.28, 0.66), (0.06, 0.02, 0.05))
    put(inspector, (-1.6, 0.0, 0.0))
    # a counter window with its shutter down, and the forms that should be in the drawer
    box("wood", (0.4, 0.1, 0.45), (1.3, 0.5, 0.9))
    box("woodlight", (0.4, 0.02, 0.93), (1.45, 0.7, 0.07))
    for s in (-1, 1):
        box("bark", (0.4 + 0.62 * s, 0.15, 1.45), (0.1, 0.3, 1.0))
    box("bark", (0.4, 0.12, 2.0), (1.5, 0.42, 0.12))
    for i in range(7):
        box("slate" if i % 2 else "grey", (0.4, 0.08 - 0.01 * (i % 2), 1.05 + i * 0.13), (1.14, 0.04, 0.125))
    box("canvas", (0.4, -0.02, 1.5), (0.6, 0.03, 0.3), rot=(0, 0.08, 0))
    box("down", (0.4, -0.045, 1.5), (0.44, 0.015, 0.07), rot=(0, 0.08, 0))
    box("bark", (0.4, -0.22, 0.62), (0.7, 0.24, 0.2))
    for x, y, z, r in ((0.2, -0.24, 0.75, 0.3), (0.55, -0.2, 0.76, -0.4), (0.0, -0.6, 0.012, 0.5), (0.75, -0.75, 0.012, 1.2), (0.4, -0.95, 0.012, -0.3), (-0.15, -0.2, 0.98, 0.2)):
        box("paper", (x, y, z), (0.24, 0.32, 0.015), rot=(0, 0, r))
    # a brass plate on a stone foot, with a shield and a tick
    box("stonedark", (2.1, 0.1, 0.1), (0.7, 0.4, 0.2))
    limb("dark", (2.1, 0.12, 0.15), (2.1, 0.12, 0.8), 0.05)
    box("gold", (2.1, 0.0, 1.05), (0.72, 0.05, 0.6))
    for a in (-1, 1):
        for b in (-1, 1):
            ball("dark", (2.1 + 0.3 * a, -0.03, 1.05 + 0.24 * b), 0.025, sub=1)
    box("navy", (2.1, -0.035, 1.1), (0.34, 0.03, 0.24))
    box("navy", (2.1, -0.035, 0.94), (0.2, 0.03, 0.2), rot=(0, PI / 4, 0))
    limb("paper", (2.0, -0.06, 1.05), (2.08, -0.06, 0.95), 0.022)
    limb("paper", (2.08, -0.06, 0.95), (2.22, -0.06, 1.17), 0.022)
    # two tall lamps and a line of small ones between them
    for x in (3.4, 5.2):
        limb("bark", (x, 0.1, 0.0), (x, 0.1, 2.6), 0.06)
        limb("bark", (x, 0.1, 2.55), (x, -0.25, 2.6), 0.035)
        lantern(x, -0.25, 2.4, 1.6)
        box("stonedark", (x, 0.1, 0.07), (0.34, 0.34, 0.14))
    for i in range(5):
        x, z = 3.7 + i * 0.3, 2.22 - 0.2 * math.sin(PI * (i + 1) / 6)
        ball("glow_amber", (x, 0.08, z - 0.07), 0.07, sub=1)
    path("dark", [(3.4, 0.1, 2.3)] + [(3.7 + i * 0.3, 0.1, 2.24 - 0.2 * math.sin(PI * (i + 1) / 6)) for i in range(5)] + [(5.2, 0.1, 2.3)], 0.014)
    # bunting over a table with a cake
    for x in (6.2, 8.4):
        limb("woodlight", (x, 0.3, 0.0), (x, 0.3, 2.3), 0.05)
        ball("gold", (x, 0.3, 2.33), 0.08, sub=1)
    top = [(6.2 + i * 0.275, 0.3, 2.2 - 0.42 * math.sin(PI * i / 8)) for i in range(9)]
    path("canvas", top, 0.015)
    for i in range(8):
        (x0, y, z0), (x1, _, z1) = top[i], top[i + 1]
        mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
        sheet(("wine", "gold", "navy", "moss")[i % 4], (mx - 0.11, y - 0.01, mz), (mx + 0.11, y - 0.01, mz), (mx, y - 0.03, mz - 0.3))
    box("canvas", (7.3, -0.1, 0.4), (1.3, 0.6, 0.72))
    box("plaster", (7.3, -0.1, 0.78), (1.4, 0.7, 0.05))
    cone("bark", (7.2, -0.1, 0.9), 0.24, 0.24, 0.18, n=14)
    cone("plaster", (7.2, -0.1, 1.0), 0.25, 0.25, 0.05, n=14)
    cone("woodlight", (7.2, -0.1, 1.09), 0.14, 0.14, 0.13, n=12)
    ball("down", (7.2, -0.1, 1.19), 0.05, sub=1)
    for x, y in ((7.65, -0.25), (7.8, 0.0), (6.8, -0.28)):
        cone("paper", (x, y, 0.82), 0.09, 0.11, 0.02, n=10)
        box("bark", (x, y, 0.87), (0.09, 0.07, 0.07))


@model(1.5)
def covered():
    """What stands before a building that is Covered against a shock: boards nailed over a frame, a canvas thrown over the top, and sandbags at the foot."""
    rnd = random.Random(3)
    for x in (-0.85, 0.0, 0.85):
        limb("bark", (x, 0.16, 0.0), (x, 0.1, 1.45), 0.045)
        limb("bark", (x, 0.14, 0.95), (x, 0.42, 0.02), 0.03)
    for i in range(6):
        z = 0.2 + i * 0.22
        box("wood" if i % 2 else "woodlight", (rnd.uniform(-0.05, 0.05), 0.07, z), (2.0, 0.05, 0.19), rot=(0, rnd.uniform(-0.025, 0.025), 0))
        for x in (-0.85, 0.0, 0.85):
            ball("dark", (x, 0.035, z), 0.018, sub=1)
    sheet("canvas", (-1.05, 0.02, 1.02), (0.35, -0.02, 1.12), (0.4, 0.2, 1.5), (-1.0, 0.2, 1.48))
    sheet("canvasdark", (0.35, 0.0, 1.12), (0.98, 0.02, 0.98), (1.02, 0.2, 1.46), (0.4, 0.2, 1.5))
    limb("gold", (-0.35, -0.0, 1.06), (-0.35, 0.02, 0.62), 0.012)
    limb("gold", (0.7, 0.0, 1.04), (0.7, 0.02, 0.66), 0.012)
    for row, n in ((0, 5), (1, 4)):
        for i in range(n):
            ball("canvas" if (i + row) % 2 else "canvasdark", ((i - (n - 1) / 2) * 0.42, -0.16 + row * 0.02, 0.1 + row * 0.17), (0.23, 0.15, 0.1), sub=1)


@model(3.6)
def back_market():
    box("stonedark", (0, 0.2, 0.06), (4.4, 3.4, 0.12))
    # two leaning walls and the gap between
    box("clay", (-1.75, 0.5, 1.75), (0.9, 2.6, 3.4), rot=(0, 0.05, 0))
    box("plaster", (1.75, 0.5, 1.6), (0.9, 2.6, 3.1), rot=(0, -0.06, 0))
    box("slate", (-1.7, 0.45, 3.5), (1.2, 2.9, 0.14), rot=(0, -0.16, 0))
    box("slate", (1.65, 0.45, 3.2), (1.2, 2.9, 0.14), rot=(0, 0.2, 0))
    box("claydark", (0, 1.6, 1.45), (2.8, 0.1, 2.7))
    for z, x in ((0.7, -1.32), (1.5, -1.3), (2.3, -1.25)):
        box("claydark", (x, -0.3, z), (0.06, 0.5, 0.12))
    # curtain, half drawn
    for i in range(6):
        limb("wine", (-1.2 + i * 0.2, 0.75, 0.75), (-1.2 + i * 0.2, 0.75, 2.6), 0.13, 0.11, n=6)
    limb("dark", (-1.3, 0.75, 2.62), (1.3, 0.75, 2.62), 0.04)
    # patched awning
    for i in range(6):
        x = -1.15 + i * 0.46
        box(("canvasdark", "violet", "canvas", "violet", "canvasdark", "violet")[i], (x, -0.35, 3.0 + (0.03 if i % 2 else 0)), (0.47, 1.7, 0.05), rot=(0.42, 0, 0))
        box(("canvasdark", "violet", "canvas", "violet", "canvasdark", "violet")[i], (x, -1.13, 2.52), (0.44, 0.04, 0.22), top=0.95)
    limb("bark", (-1.3, -1.08, 0.1), (-1.3, -1.08, 2.65), 0.055)
    limb("bark", (1.3, -1.08, 0.1), (1.3, -1.08, 2.65), 0.055)
    # counter with the goods
    box("bark", (0, -0.55, 0.5), (2.3, 0.7, 0.8))
    box("woodlight", (0, -0.6, 0.94), (2.5, 0.9, 0.09))
    box("violet", (0.35, -1.03, 0.75), (0.7, 0.03, 0.4))
    ball("bone", (-0.85, -0.7, 1.13), (0.15, 0.09, 0.19), rot=(0.3, 0, 0))      # a mask
    box("black", (-0.9, -0.79, 1.17), (0.06, 0.03, 0.035)); box("black", (-0.79, -0.79, 1.17), (0.06, 0.03, 0.035))
    box("paper", (-0.35, -0.72, 1.0), (0.36, 0.28, 0.03), rot=(0, 0, 0.2))         # forged deed
    limb("red", (-0.28, -0.83, 1.01), (-0.28, -0.83, 1.05), 0.055, n=8)
    cone("glass", (0.12, -0.6, 1.1), 0.1, 0.1, 0.22, n=8); cone("glow_green", (0.12, -0.6, 1.06), 0.075, 0.075, 0.12, n=8)
    ring("gold", (0.5, -0.75, 1.0), 0.12, 0.018, n=10)                             # keys
    for a in (0.2, 0.9, 1.6):
        limb("gold", (0.5 + 0.12 * math.cos(a), -0.75 - 0.12 * math.sin(a), 1.0), (0.5 + 0.34 * math.cos(a), -0.75 - 0.3 * math.sin(a), 1.0), 0.016)
    limb("woodlight", (0.95, -0.85, 0.98), (0.95, -0.4, 1.12), 0.05, 0.02)         # a claim stake
    put(lambda: person("canvasdark", hat="hood", left=(0.35, -0.42, 1.0), right=(-0.3, -0.4, 1.0)), (0.2, -0.02, 0.12))
    box("bone", (0.2, -0.2, 1.7), (0.2, 0.05, 0.22))
    box("black", (0.26, -0.235, 1.73), (0.05, 0.02, 0.03)); box("black", (0.14, -0.235, 1.73), (0.05, 0.02, 0.03))
    lantern(-0.95, -0.95, 2.05, 1.3)
    lantern(0.85, -0.5, 1.95, 1.3, "glow_violet"); limb("dark", (0.85, -0.5, 2.1), (0.85, -0.5, 2.85), 0.012)
    limb("dark", (-0.95, -0.95, 2.2), (-0.95, -0.95, 2.6), 0.012)
    # placards and a covered pile in the corner
    for i, r in enumerate((0.12, -0.05, 0.22)):
        limb("woodlight", (1.05 + i * 0.13, -1.45, 0.1), (1.05 + i * 0.13 + r, -1.3, 1.5), 0.025)
        box("canvas" if i != 1 else "down", (1.05 + i * 0.13 + r, -1.33 - i * 0.03, 1.5), (0.5, 0.04, 0.38), rot=(0, r, 0))
    ball("canvasdark", (-1.35, -1.55, 0.3), (0.55, 0.42, 0.42), sub=1)
    crate(-0.72, -1.6, 0.1, 0.36, turn=0.4)


@model(5.0)
def auction_house():
    box("stonedark", (0, 0.3, 0.12), (6.0, 4.4, 0.24))
    planks_floor("wood", -2.7, 2.7, -1.7, 2.2, 0.28, 9)
    box("claydark", (0, 2.1, 1.9), (5.4, 0.2, 3.2))
    box("wine", (0, 1.96, 1.8), (3.6, 0.08, 2.6))
    for s in (-1, 1):
        box("wood", (2.65 * s, 1.2, 1.9), (0.18, 1.9, 3.2))
        limb("bark", (2.6 * s, -0.85, 0.3), (2.6 * s, -0.85, 3.5), 0.13)
        limb("bark", (2.6 * s, 0.2, 0.3), (2.6 * s, 0.2, 3.5), 0.13)
        for i in range(4):
            limb("wine", (1.72 * s + i * 0.16 * s, 1.85, 0.4), (1.72 * s + i * 0.16 * s, 1.85, 3.3), 0.11, 0.09)
    limb("bark", (-2.9, -0.85, 3.5), (2.9, -0.85, 3.5), 0.13)
    prism("slate", (0, 0.75, 3.55), 6.4, 3.5, 1.35)
    prism("plaster", (0, -1.0, 3.56), 5.7, 0.1, 1.15)
    # the gavel on the ridge: the sign of the house
    limb("woodlight", (0.55, -0.6, 5.1), (2.6, -0.6, 6.4), 0.14, 0.17, n=8)
    a = math.atan2(1.3, 2.05)
    dx, dz = -math.sin(a), math.cos(a)
    c = (0.25, -0.6, 4.98)
    limb("wood", (c[0] - dx * 0.75, c[1], c[2] - dz * 0.75), (c[0] + dx * 0.75, c[1], c[2] + dz * 0.75), 0.42, n=12)
    for q in (-0.62, 0.62):
        limb("gold", (c[0] + dx * (q - 0.07), c[1], c[2] + dz * (q - 0.07)), (c[0] + dx * (q + 0.07), c[1], c[2] + dz * (q + 0.07)), 0.46, n=12)
    box("stone", (0.55, -0.6, 4.55), (1.4, 1.2, 0.4), top=0.8)
    def stage_set():
        # stage, podium, the lot under glass
        box("bark", (0, 1.0, 0.5), (3.9, 1.7, 0.4))
        box("wood", (-1.3, -0.1, 0.75), (0.75, 0.5, 0.85), top=1.15)
        box("gold", (-1.3, -0.4, 0.8), (0.36, 0.04, 0.36))
        put(lambda: person("navy", hat="top", right=(-0.45, -0.35, 1.75), left=(0.35, -0.3, 1.2)), (-1.3, 0.4, 0.4))
        limb("woodlight", (-1.75, 0.05, 2.1), (-1.75, -0.2, 2.5), 0.03)
        limb("wood", (-1.95, -0.2, 2.5), (-1.55, -0.2, 2.5), 0.1, n=8)
        box("wood", (0.75, 0.75, 1.0), (0.7, 0.6, 0.65))
        box("glass", (0.75, 0.75, 1.75), (0.62, 0.52, 0.8))
        box("gold", (0.75, 0.75, 2.18), (0.7, 0.6, 0.07))
        gearwheel("glow_amber", (0.75, 0.75, 1.68), 0.17)
    put(stage_set, (0, -0.95, 0))
    box("canvasdark", (0, 1.15, 1.9), (5.0, 0.06, 3.1)); box("wine", (0, 1.1, 3.1), (5.0, 0.06, 0.6))
    lantern(-0.25, 0.3, 2.75, 1.3)
    # benches
    for y in (-1.35,):
        for s in (1,):
            box("woodlight", (1.1 * s, y, 0.72), (1.5, 0.32, 0.07))
            for x in (0.5, 1.7):
                box("bark", (x * s, y, 0.52), (0.1, 0.28, 0.34))
    put(lambda: person("moss", hat="canvas", right=(-0.3, 0.0, 1.95)), (1.75, -1.75, 0.33), PI)
    box("rival2", (2.07, -1.75, 2.42), (0.34, 0.04, 0.3)); limb("woodlight", (2.05, -1.75, 2.2), (2.05, -1.75, 2.3), 0.025)
    lantern(-1.9, -0.95, 3.05, 1.6); lantern(1.9, -0.95, 3.05, 1.6)
    flag(-2.6, -1.1, 3.0, 0.42, 1.2, m="wine"); flag(2.6, -1.1, 3.0, 0.42, 1.2, m="wine")


def skyship():
    """The Trader's ship. Hull bottom at z 0, 4.4 long along X, balloon above."""
    secs = [(-2.2, 0.35, 0.75, 1.15), (-1.5, 0.78, 0.2, 1.05), (0, 0.9, 0.0, 0.95), (1.4, 0.72, 0.18, 1.02), (2.35, 0.08, 0.8, 1.35)]
    for (x0, w0, b0, t0), (x1, w1, b1, t1) in zip(secs, secs[1:]):
        for s in (-1, 1):
            sheet("wood", (x0, 0.6 * w0 * s, b0), (x1, 0.6 * w1 * s, b1), (x1, w1 * s, (b1 + t1) / 2), (x0, w0 * s, (b0 + t0) / 2))
            sheet("bark", (x0, w0 * s, (b0 + t0) / 2), (x1, w1 * s, (b1 + t1) / 2), (x1, w1 * s, t1), (x0, w0 * s, t0))
            limb("woodlight", (x0, w0 * s, t0), (x1, w1 * s, t1), 0.05)
        sheet("bark", (x0, -0.6 * w0, b0), (x1, -0.6 * w1, b1), (x1, 0.6 * w1, b1), (x0, 0.6 * w0, b0))
        sheet("woodlight", (x0, -w0, t0 - 0.12), (x1, -w1, t1 - 0.12), (x1, w1, t1 - 0.12), (x0, w0, t0 - 0.12))
    sheet("wood", (-2.2, -0.21, 0.75), (-2.2, 0.21, 0.75), (-2.2, 0.35, 1.15), (-2.2, -0.35, 1.15))
    # cabin and propeller astern
    box("plaster", (-1.45, 0, 1.45), (0.9, 1.0, 0.75)); box("slate", (-1.45, 0, 1.87), (1.1, 1.2, 0.1))
    win(-1.45, -0.52, 1.5, 0.3, 0.3)
    limb("dark", (-2.2, 0, 1.0), (-2.6, 0, 1.0), 0.07)
    for i in range(3):
        t = i * 2 * PI / 3 + 0.4
        box("steel", (-2.6, 0.35 * math.cos(t), 1.0 + 0.35 * math.sin(t)), (0.05, 0.75, 0.17), rot=(t, 0.3, 0))
    # balloon with patches and net
    ball("canvas", (0, 0, 3.55), (2.35, 1.12, 1.05), sub=3)
    for x in (-1.3, 0, 1.3):
        r = math.sqrt(1 - (x / 2.35) ** 2)
        ring("canvasdark", (x, 0, 3.55), 1.1 * r, 0.03, (0, PI / 2, 0), n=20)
    ball("clay", (0.65, -0.72, 3.9), (0.42, 0.36, 0.32), sub=2)
    ball("canvasdark", (-0.7, -0.86, 3.4), (0.36, 0.28, 0.3), sub=2)
    cone("canvasdark", (-2.25, 0, 3.55), 0.35, 0.8, 0.5, rot=(0, -PI / 2, 0), n=8)
    sheet("wine", (-1.9, 0, 4.0), (-2.7, 0, 4.7), (-2.85, 0, 4.1), (-2.2, 0, 3.75))
    sheet("wine", (-1.9, 0, 3.1), (-2.7, 0, 2.5), (-2.85, 0, 3.0), (-2.2, 0, 3.4))
    for x in (-1.7, -0.6, 0.6, 1.7):
        z = 3.6 - 1.05 * math.sqrt(1 - (x / 2.35) ** 2 - (0.6 / 1.12) ** 2)
        for s in (-1, 1):
            limb("canvas", (x * 0.95, 0.75 * s, 1.0), (x, 0.6 * s, z), 0.018)
    # deck cargo
    crate(0.05, 0.25, 0.85, 0.5); crate(0.6, -0.2, 0.85, 0.42, turn=0.3); barrel(-0.55, -0.35, 0.85); sack(1.05, 0.2, 0.88); barrel(-0.55, 0.3, 0.85)


@model(5.6)
def trader_skyship():
    # trestle dock
    for x in (-1.9, 0, 1.9):
        for y in (-1.95, -0.55):
            limb("bark", (x, y, 0), (x, y, 1.65), 0.09)
        limb("bark", (x, -1.95, 0.2), (x, -0.55, 1.5), 0.05)
    planks_floor("wood", -2.4, 2.4, -2.05, -0.5, 1.68, 5)
    for i in range(6):
        box("woodlight", (2.6 + i * 0.26, -1.45, 1.55 - i * 0.27), (0.34, 0.9, 0.08))
    limb("bark", (2.45, -1.02, 1.5), (4.0, -1.02, 0.02), 0.05); limb("bark", (2.45, -1.88, 1.5), (4.0, -1.88, 0.02), 0.05)
    put(skyship, (0, 0.55, 1.05))
    for s in (-1.6, 1.6):
        limb("canvasdark", (s, -0.25, 2.05), (s * 1.1, -0.75, 1.75), 0.03)
        limb("bark", (s * 1.1, -0.75, 1.7), (s * 1.1, -0.75, 2.05), 0.06)
    # hoist with a crate in the air
    limb("bark", (-2.1, -1.2, 1.7), (-2.1, -1.2, 3.7), 0.08); limb("bark", (-2.1, -1.2, 3.65), (-0.95, -1.75, 3.65), 0.06)
    limb("bark", (-2.1, -1.2, 2.9), (-1.35, -1.55, 3.65), 0.04)
    limb("canvas", (-1.0, -1.72, 3.65), (-1.0, -1.72, 2.85), 0.015)
    crate(-1.0, -1.72, 2.4, 0.46, "woodlight")
    put(lambda: person("rival2", hat="canvas", left=(0.4, -0.3, 1.25)), (0.4, -1.2, 1.73), 0.2)
    put(lambda: person("navy", hat="flat", right=(-0.35, -0.3, 1.1)), (1.2, -1.45, 1.73), -0.9)
    box("paper", (0.82, -1.55, 2.9), (0.26, 0.03, 0.32), rot=(0.2, 0, 0.3))
    crate(-2.6, -2.3, 0, 0.55, turn=0.2); barrel(-1.3, -2.45, 0); sack(-0.8, -2.5, 0)


@model(2.6)
def claim_stake():
    disc("dirt", (0, 0, 0.05), 2.5, 0.1, 13)
    ball("ground", (0.6, 0.5, 0.08), (1.4, 1.1, 0.14), sub=1)
    # the Deposit
    for x, y, r, h in ((0.75, 0.75, 0.55, 0.6), (1.35, 0.35, 0.4, 0.42), (0.2, 1.15, 0.42, 0.4), (1.2, 1.15, 0.45, 0.5)):
        ball("stonedark", (x, y, h * 0.5), (r, r * 0.9, h), sub=1)
        ball("rust", (x - 0.12, y - r * 0.6, h * 0.75), (r * 0.3, r * 0.3, h * 0.3), sub=1)
    # the stake
    limb("wood", (-0.55, -0.35, 0.0), (-0.45, -0.3, 2.5), 0.1, 0.085, n=7)
    cone("bark", (-0.45, -0.3, 2.56), 0.12, 0.03, 0.14, n=7)
    box("woodlight", (-0.5, -0.45, 1.45), (0.85, 0.08, 0.5), rot=(0, -0.05, 0))
    for z, w in ((1.57, 0.6), (1.46, 0.52), (1.36, 0.3)):
        box("bark", (-0.56, -0.5, z), (w, 0.02, 0.035), rot=(0, -0.05, 0))
    limb("gold", (-0.22, -0.52, 1.34), (-0.22, -0.48, 1.34), 0.08, n=10)
    sheet("side_color", (-0.4, -0.3, 2.42), (0.75, -0.45, 2.3), (0.55, -0.42, 2.08), (0.72, -0.42, 1.86), (-0.42, -0.3, 1.86))
    # pegs and rope
    peg = [(-1.7, -1.3), (1.75, -1.3), (1.9, 1.7), (-1.6, 1.7)]
    for (x, y), (a, b) in zip(peg, peg[1:] + peg[:1]):
        limb("woodlight", (x, y, 0), (x, y, 0.62), 0.06, 0.05)
        box("side_color", (x, y, 0.55), (0.15, 0.15, 0.1))
        path("canvas", [(x, y, 0.5), ((x + a) / 2, (y + b) / 2, 0.34), (a, b, 0.5)], 0.022)
    # the Worker who has just hammered it in
    put(lambda: person("moss", hat="canvas", left=(0.3, -0.4, 1.0), right=(-0.08, -0.45, 0.85), apron="bark"), (-1.25, 0.15, 0.1), 0.9)
    limb("woodlight", (-1.15, -0.35, 0.5), (-0.75, 0.0, 1.45), 0.03)
    box("steel", (-1.17, -0.37, 0.42), (0.2, 0.34, 0.2), rot=(0.1, 0.3, 0.7))
    box("paper", (0.35, -0.95, 0.13), (0.5, 0.36, 0.03), rot=(0, 0, 0.3)); limb("bark", (0.1, -1.05, 0.15), (0.2, -0.75, 0.15), 0.04)


def workshop(roof="slate", trim="side_color"):
    box("stonedark", (0, 0.2, 0.1), (4.0, 3.0, 0.2))
    box("clay", (0, 0.35, 1.2), (3.4, 2.3, 2.1))
    for x in (-1.7, -0.62, 0.62, 1.7):
        box("bark", (x, -0.83, 1.2), (0.14, 0.1, 2.1))
    box("bark", (0, -0.83, 2.2), (3.55, 0.12, 0.16))
    prism(roof, (0, 0.35, 2.27), 4.0, 2.9, 1.2)
    prism("clay", (0, -0.83, 2.27), 3.3, 0.08, 0.98)
    box("stonedark", (1.15, 0.9, 3.4), (0.55, 0.55, 1.6)); box("stone", (1.15, 0.9, 4.22), (0.7, 0.7, 0.12))
    box(trim, (0, -1.18, 2.62), (1.5, 0.08, 0.42)); box("wood", (0, -1.14, 2.62), (1.64, 0.06, 0.54))


@model(4.2)
def building_on_strike():
    disc("dirt", (0, -0.4, 0.03), 3.4, 0.06, 14)
    put(workshop, (0, 0.6, 0))
    # stopped gear on the wall, door nailed shut, dark windows
    gearwheel("rust", (-1.15, -0.32, 1.25), 0.42)
    box("black", (0, -0.3, 0.95), (0.95, 0.06, 1.5))
    for z, r in ((0.6, 0.25), (1.05, -0.22), (1.45, 0.12)):
        box("woodlight", (0, -0.4, z), (1.35, 0.07, 0.2), rot=(0, r, 0))
    win(1.15, -0.28, 1.3, 0.42, 0.5, "black", "bark")
    # the pickets
    def sign(x, y, z, r, m, mark):
        limb("woodlight", (x, y, z - 1.0), (x + r * 0.5, y, z), 0.028)
        box(m, (x + r * 0.55, y - 0.04, z + 0.12), (0.66, 0.05, 0.46), rot=(0, r, 0))
        if mark:
            box("down", (x + r * 0.55, y - 0.075, z + 0.12), (0.46, 0.02, 0.08), rot=(0, r + 0.7, 0))
            box("down", (x + r * 0.55, y - 0.075, z + 0.12), (0.46, 0.02, 0.08), rot=(0, r - 0.7, 0))
        else:
            for q in (0.1, -0.02, -0.12):
                box("bark", (x + r * 0.55, y - 0.075, z + 0.12 + q), (0.4, 0.02, 0.04), rot=(0, r, 0))
    put(lambda: person("moss", hat="flat", right=(-0.25, -0.2, 1.5), left=(0.35, -0.2, 1.2), apron="bark"), (-1.5, -1.65, 0.05), 0.3)
    sign(-1.72, -1.85, 2.15, -0.1, "paper", True)
    put(lambda: person("wine", hat="canvas", left=(0.28, -0.2, 1.5)), (-0.45, -1.95, 0.05), 0.05)
    sign(-0.17, -2.16, 2.3, 0.12, "canvas", False)
    put(lambda: person("navy", hat="flat", right=(-0.3, -0.1, 1.85), skin="skindark"), (1.95, -1.35, 0.05), -0.5)
    put(lambda: person("cloth", hat=None, left=(0.25, -0.28, 1.12), right=(-0.25, -0.28, 1.12), apron="bark", skin="skindark"), (1.3, -1.75, 0.05), -0.2)
    sign(2.45, -0.75, 1.7, 0.15, "paper", False)
    # brazier
    for a in range(3):
        t = a * 2 * PI / 3
        limb("dark", (0.5 + 0.25 * math.cos(t), -2.3 + 0.25 * math.sin(t), 0), (0.5 + 0.1 * math.cos(t), -2.3 + 0.1 * math.sin(t), 0.45), 0.025)
    cone("dark", (0.5, -2.3, 0.55), 0.2, 0.32, 0.32, n=9)
    flames(0.5, -2.3, 0.62, 0.62)
    crate(-2.5, -0.9, 0.03, 0.55, turn=0.3); crate(-2.45, -0.85, 0.58, 0.4, turn=-0.2)


@model(4.3)
def warehouse():
    box("stonedark", (0, 0.3, 0.12), (6.2, 4.0, 0.24))
    box("wood", (0, 2.0, 1.6), (5.6, 0.14, 2.8))
    for s in (-1, 1):
        box("wood", (2.75 * s, 0.4, 1.6), (0.14, 3.2, 2.8))
        for y in (-0.7, 0.4, 1.5):
            box("bark", (2.84 * s, y, 1.6), (0.1, 0.14, 2.8))
    for x in (-2.75, -0.95, 0.95, 2.75):
        limb("bark", (x, -1.2, 0.2), (x, -1.2, 3.05), 0.12)
    box("bark", (0, -1.2, 3.05), (5.9, 0.2, 0.22))
    prism("slate", (0, 0.35, 3.1), 6.5, 4.0, 1.5)
    prism("wood", (0, -1.42, 3.14), 5.7, 0.1, 1.25)
    box("side_color", (-1.35, -1.74, 3.42), (1.9, 0.08, 0.44)); box("woodlight", (-1.35, -1.7, 3.42), (2.04, 0.06, 0.56)); flag(-1.85, -1.4, 2.9, 0.5, 1.0); flag(1.85, -1.4, 2.9, 0.5, 1.0)
    # bays: crates, barrels, sacks
    rnd = random.Random(3)
    for col in range(3):
        for row in range(3 - col // 2):
            crate(-2.35 + col * 0.62, -0.5 + rnd.uniform(-0.08, 0.08), 0.24 + row * 0.58, 0.56, ("wood", "woodlight")[(col + row) % 2], rnd.uniform(-0.08, 0.08))
    for col in range(3):
        for row in range(3):
            crate(-2.35 + col * 0.62, 0.35, 0.24 + row * 0.58, 0.56, "woodlight")
    for i in range(3):
        barrel(-0.5 + i * 0.52, -0.55, 0.24, 0.25, 0.7)
    for i in range(3):
        barrel(-0.5 + i * 0.52, 0.1, 0.24, 0.25, 0.7); barrel(-0.5 + i * 0.52, 0.1, 0.94, 0.25, 0.7)
    for i, (x, z) in enumerate(((1.35, 0), (1.8, 0), (2.25, 0), (1.55, 0.36), (2.05, 0.36), (1.8, 0.72))):
        sack(x, -0.5 + 0.05 * (i % 2), 0.24 + z, 1.05, ("canvas", "canvasdark")[i % 2])
        sack(x, 0.1, 0.24 + z + 0.1, 1.05)
    lantern(0, -1.2, 2.7, 1.4)
    # hoist beam out of the gable, load in the air
    limb("bark", (0, -1.4, 4.2), (0, -2.75, 4.2), 0.09); limb("bark", (0, -1.5, 3.95), (0, -2.3, 4.18), 0.05)
    limb("dark", (-0.06, -2.6, 4.1), (0.06, -2.6, 4.1), 0.16, n=12)
    limb("canvas", (0, -2.7, 4.1), (0, -2.7, 2.2), 0.02)
    for s in (-1, 1):
        limb("canvas", (0, -2.7, 2.2), (0.3 * s, -2.7, 1.85), 0.014)
    crate(0, -2.7, 1.22, 0.62, "woodlight")
    put(lambda: person("moss", hat="canvas", left=(0.22, -0.4, 1.35), right=(-0.22, -0.35, 1.1)), (-1.2, -2.3, 0), 1.2)
    box("wood", (2.3, -2.0, 0.42), (1.2, 0.8, 0.09)); sack(2.1, -2.0, 0.46); sack(2.55, -1.95, 0.46, 0.9, "canvasdark")
    for y in (-2.45, -1.55):
        ring("bark", (2.3, y, 0.3), 0.26, 0.045, (PI / 2, 0, 0), 12)
    limb("bark", (2.85, -2.25, 0.42), (3.6, -2.25, 0.7), 0.035); limb("bark", (2.85, -1.75, 0.42), (3.6, -1.75, 0.7), 0.035)


@model(5.0)
def brokers_office():
    box("stonedark", (0, 0.2, 0.1), (3.2, 3.0, 0.2))
    box("plaster", (0, 0.4, 1.35), (2.4, 2.0, 2.3))
    box("wood", (0, 0.35, 2.55), (2.8, 2.3, 0.16))
    box("clay", (0, 0.4, 3.45), (2.5, 2.05, 1.7))
    for x in (-1.25, -0.42, 0.42, 1.25):
        box("bark", (x, -0.65, 3.45), (0.1, 0.08, 1.7))
    prism("side_color", (0, 0.4, 4.3), 3.0, 2.5, 0.85, )
    prism("clay", (0, -0.66, 4.31), 2.4, 0.06, 0.66)
    door(-0.62, 0.75, 1.45, "bark", x=-0.55, z=0.2)
    win(0.6, -0.61, 1.35, 0.7, 0.75, frame="bark"); box("bark", (0.6, -0.65, 1.35), (0.05, 0.05, 0.78)); box("bark", (0.6, -0.65, 1.35), (0.72, 0.05, 0.05))
    for x in (-0.83, 0, 0.83):
        win(x, -0.64, 3.55, 0.36, 0.55, frame="bark")
    # balcony with the spyglass
    box("bark", (0, -1.05, 2.62), (2.8, 0.9, 0.1))
    for x in (-1.3, -0.65, 0, 0.65, 1.3):
        limb("bark", (x, -1.45, 2.65), (x, -1.45, 3.1), 0.03)
    limb("bark", (-1.35, -1.45, 3.1), (1.35, -1.45, 3.1), 0.04)
    for s in (-1, 1):
        limb("bark", (1.2 * s, -0.7, 1.95), (1.2 * s, -1.35, 2.6), 0.05)
    put(lambda: person("wine", hat="flat", left=(0.1, -0.42, 1.52), right=(-0.12, -0.3, 1.5)), (0.75, -0.95, 2.67), 0.25)
    limb("gold", (0.85, -1.25, 4.25), (1.02, -1.95, 4.38), 0.055, 0.095, n=9)
    # the up and down sign, and paper tape running from the ticker
    box("slate", (-0.65, -1.52, 2.86), (0.95, 0.05, 0.5))
    cone("up", (-0.88, -1.57, 2.92), 0.14, 0, 0.24, n=3); cone("down", (-0.42, -1.57, 2.82), 0.14, 0, 0.24, rot=(0, PI, 0), n=3)
    # telegraph mast and wires
    limb("bark", (-1.05, 0.9, 4.5), (-1.05, 0.9, 6.0), 0.06)
    for z, w in ((5.8, 0.55), (5.45, 0.42)):
        limb("bark", (-1.05 - w, 0.9, z), (-1.05 + w, 0.9, z), 0.035)
        for s in (-1, 1):
            cone("glow_blue" if z > 5.6 else "stonelight", (-1.05 + w * 0.85 * s, 0.9, z + 0.1), 0.05, 0.04, 0.13, n=6)
    # notice posts and a bench with a customer
    box("woodlight", (1.75, -0.95, 0.95), (0.07, 0.9, 0.75)); limb("bark", (1.75, -1.35, 0), (1.75, -1.35, 1.4), 0.05); limb("bark", (1.75, -0.55, 0), (1.75, -0.55, 1.4), 0.05)
    for y, z in ((-1.2, 1.12), (-0.9, 1.05), (-0.7, 1.2), (-1.15, 0.78), (-0.8, 0.72)):
        box("paper", (1.8, y, z), (0.03, 0.2, 0.24)); box("paper", (1.7, y, z), (0.03, 0.2, 0.24))
    box("dark", (0.6, -1.25, 0.55), (0.5, 0.4, 0.7)); ball("glass", (0.6, -1.25, 1.05), 0.24); cone("gold", (0.6, -1.25, 1.0), 0.11, 0.09, 0.2, n=9)
    path("paper", [(0.45, -1.47, 0.85), (0.3, -1.75, 0.35), (0.0, -1.85, 0.06), (-0.35, -1.7, 0.05), (-0.55, -2.0, 0.05)], 0.05, n=4)
    put(lambda: person("navy", hat="top", left=(0.3, -0.35, 1.1)), (-1.05, -1.65, 0), 0.5)


@model(2.7)
def contract_board():
    disc("dirt", (0, 0, 0.04), 1.9, 0.08, 12)
    for s in (-1, 1):
        limb("bark", (1.25 * s, 0.1, 0), (1.25 * s, 0.1, 2.55), 0.1)
        ball("stone", (1.25 * s, 0.05, 0.1), (0.3, 0.28, 0.2), sub=1)
    box("wood", (0, 0.1, 1.55), (2.4, 0.12, 1.5)); box("bark", (0, 0.08, 0.8), (2.6, 0.16, 0.12)); box("bark", (0, 0.08, 2.3), (2.6, 0.16, 0.12))
    prism("slate", (0, 0.05, 2.5), 0.95, 3.1, 0.42, PI / 2)
    for x, z, w, h, r, seal in ((-0.75, 1.6, 0.6, 0.95, 0.03, None), (0.02, 1.62, 0.6, 0.95, -0.03, "side_color"), (0.78, 1.58, 0.6, 0.95, 0.02, None)):
        box("paper", (x, 0.0, z), (w, 0.03, h), rot=(0, r, 0))
        for i in range(4):
            box("bark", (x - 0.03, -0.025, z + 0.12 - i * 0.12), (w * (0.7 if i % 2 else 0.55), 0.015, 0.03), rot=(0, r, 0))
        limb("dark", (x, -0.05, z + h * 0.43), (x, 0, z + h * 0.43), 0.03)
        if seal:
            limb(seal, (x + 0.15, -0.06, z - 0.33), (x + 0.15, 0, z - 0.33), 0.12, n=9)
    # what each contract asks for
    box("wood", (-0.75, -0.04, 1.92), (0.3, 0.05, 0.07)); box("woodlight", (-0.75, -0.04, 1.84), (0.34, 0.05, 0.06))
    cone("glass", (0.02, -0.04, 1.9), 0.07, 0.09, 0.18, n=8)
    gearwheel("steel", (0.78, -0.03, 1.88), 0.09)
    lantern(-1.25, -0.2, 2.1, 1.2)
    put(lambda: person("rival", hat="top", right=(-0.3, 0.05, 1.45), left=(0.35, -0.1, 0.85)), (0.95, -0.85, 0.06), PI - 0.35)
    limb("bone", (1.22, -0.62, 1.5), (1.05, -0.35, 1.75), 0.015)


# --- dioramas

@scene
def auction_night():
    slab(14, 10)
    # stage at the back
    planks_floor("wood", -3.6, 3.6, 1.6, 4.2, 0.95, 6)
    box("bark", (0, 1.6, 0.65), (7.3, 0.14, 0.7)); box("bark", (0, 2.9, 0.6), (7.0, 2.4, 0.6))
    for s in (-1, 1):
        limb("bark", (3.7 * s, 1.8, G), (3.7 * s, 1.8, 5.2), 0.13); limb("bark", (3.7 * s, 4.1, G), (3.7 * s, 4.1, 5.2), 0.13)
        for i in range(5):
            limb("wine", ((3.45 - i * 0.17) * s, 3.9, 1.0), ((3.45 - i * 0.17) * s, 3.9, 4.9), 0.12, 0.1)
    box("violet", (0, 4.2, 3.0), (7.4, 0.12, 4.0))
    for i in range(9):
        x = -3.5 + i * 0.875
        box("canvas" if i % 2 else "wine", (x, 2.9, 5.35), (0.86, 3.0, 0.07), rot=(0.12, 0, 0))
        box("canvas" if i % 2 else "wine", (x, 1.4, 5.0), (0.84, 0.05, 0.42), top=1.0)
    # the owl with the gavel
    box("wood", (-1.5, 2.2, 1.5), (0.95, 0.6, 1.0), top=1.15); box("gold", (-1.5, 1.85, 1.6), (0.4, 0.04, 0.4))
    put(lambda: kit.owl(), (-1.5, 2.95, 1.35), 0.0, 1.25)
    path("owl", [(-1.95, 2.8, 2.45), (-2.35, 2.55, 2.75), (-2.3, 2.3, 3.2)], 0.12, 0.06)
    limb("woodlight", (-2.3, 2.3, 3.1), (-2.15, 2.15, 3.75), 0.045); limb("wood", (-2.45, 2.15, 3.75), (-1.85, 2.15, 3.75), 0.16, n=9)
    # the lot
    box("stone", (0.9, 2.5, 1.35), (1.1, 0.9, 0.7)); box("glass", (0.9, 2.5, 2.35), (0.95, 0.8, 1.3)); box("gold", (0.9, 2.5, 3.03), (1.06, 0.9, 0.08))
    gearwheel("glow_amber", (0.9, 2.5, 2.4), 0.3); limb("gold", (0.9, 2.5, 1.7), (0.9, 2.5, 2.1), 0.05)
    box("paper", (2.45, 2.7, 2.2), (0.95, 0.05, 1.3), rot=(-0.15, 0, 0)); limb("bark", (2.1, 2.7, 1.0), (2.35, 2.8, 2.9), 0.04); limb("bark", (2.8, 2.7, 1.0), (2.55, 2.8, 2.9), 0.04)
    gearwheel("navy", (2.45, 2.63, 2.45), 0.2)
    for i in range(3):
        box("navy", (2.45, 2.6 - i * 0.02, 2.0 - i * 0.12), (0.6 - i * 0.1, 0.02, 0.04))
    for x in (-2.9, 0, 2.9):
        lantern(x, 1.55, 4.45, 2.2)
    # aisle cloth and benches
    box("wine", (0, -1.4, G + 0.03), (1.1, 5.6, 0.05))
    for y in (-0.4, -2.3):
        for s in (-1, 1):
            box("woodlight", (3.0 * s, y, G + 0.52), (3.8, 0.45, 0.09))
            for x in (1.5, 4.5):
                box("bark", (x * s, y, G + 0.25), (0.14, 0.4, 0.5))
    def paddle(x, y, z, m):
        limb("woodlight", (x, y, z - 0.35), (x, y, z), 0.03); limb(m, (x, y - 0.03, z + 0.2), (x, y + 0.03, z + 0.2), 0.27, n=12)
        limb("paper", (x, y - 0.045, z + 0.2), (x, y + 0.045, z + 0.2), 0.16, n=10)
    # bidders, backs to us
    put(lambda: robot(), (-3.9, -1.0, G), PI - 0.2, 1.05); put(lambda: robot(left=(0.42, -0.1, 1.75)), (-2.6, -1.0, G), PI, 1.1)
    paddle(-3.06, -0.9, G + 2.35, "side_color")
    put(lambda: person("rival", hat="rival", right=(-0.3, 0, 1.95)), (2.0, -0.95, G), PI, 1.05); paddle(2.32, -0.95, G + 2.4, "rival")
    put(lambda: person("rival", hat="flat"), (2.95, -0.95, G), PI + 0.4, 1.02)
    put(lambda: person("rival", hat=None, skin="skindark"), (4.1, -0.95, G), PI, 1.0)
    def toad_boss():
        kit.toad(0.05); cone("rival2", (0, 0.05, 0.75), 0.5, 0.36, 0.3, n=9); kit.tophat("black", "rival2", 1.22, 0.17)
        path("toad", [(-0.4, 0, 0.75), (-0.62, -0.05, 1.0), (-0.55, -0.1, 1.45)], 0.1, 0.07)
    put(toad_boss, (-2.3, -3.1, G), PI - 0.15, 1.25); paddle(-1.55, -3.0, G + 2.15, "rival2")
    def toad_clerk():
        kit.toad(0.0, 0.85); cone("rival2", (0, 0.05, 0.7), 0.42, 0.3, 0.25, n=9)
    put(toad_clerk, (-3.9, -3.1, G), PI + 0.5, 0.95)
    put(lambda: kit.beaver(), (3.0, -3.0, G), PI - 0.3, 1.0)
    # purses, lamps, a fallen paddle
    for x, y in ((-1.2, -3.7), (-1.45, -3.85), (-1.05, -3.95)):
        sack(x, y, G, 0.9, "canvasdark")
    for i in range(5):
        disc("gold", (-0.85 + 0.12 * i, -3.6 - 0.07 * (i % 2), G + 0.04 + 0.05 * (i % 3)), 0.12, 0.04, 9)
    pole_lamp(-6.0, 0.8, 4.0, 1); pole_lamp(6.0, 0.8, 4.0, -1)
    crate(-5.6, 3.4, G, 1.0, turn=0.2); crate(-5.5, 3.4, G + 1.0, 0.7, turn=-0.15); crate(-6.2, 2.4, G, 0.7, turn=0.5)
    barrel(5.4, 3.3, G, 0.42, 1.1); barrel(6.2, 2.9, G, 0.42, 1.1); barrel(5.7, 2.4, G, 0.38, 0.95)
    put(lambda: person("dark", hat="hood"), (5.7, -2.3, G), 1.9, 1.0)


@scene
def buyout():
    slab(14, 10)
    # the works
    box("stonedark", (0.6, 2.6, G + 0.1), (9.4, 3.8, 0.3))
    box("clay", (0.6, 2.8, 2.35), (8.6, 3.0, 3.8))
    for x in (-3.7, -1.55, 0.6, 2.75, 4.9):
        box("bark", (x, 1.26, 2.35), (0.2, 0.12, 3.8))
    box("bark", (0.6, 1.26, 4.2), (8.8, 0.16, 0.22))
    prism("slate", (0.6, 2.7, 4.3), 3.9, 9.4, 1.5, PI / 2)
    for x in (-2.6, 3.8):
        box("stonedark", (x, 3.4, 5.6), (0.8, 0.8, 2.6)); box("stone", (x, 3.4, 6.9), (1.0, 1.0, 0.16))
    box("black", (0.6, 1.24, 1.6), (1.7, 0.08, 2.2)); box("bark", (0.6, 1.2, 2.75), (2.0, 0.14, 0.18))
    for s in (-1, 1):
        box("wood", (0.6 + 1.25 * s, 0.85, 1.6), (0.1, 0.85, 2.2), rot=(0, 0, 0.5 * s))
    for x in (-2.6, 3.85):
        win(x, 1.25, 1.9, 1.0, 1.0, frame="bark"); box("bark", (x, 1.21, 1.9), (0.07, 0.05, 1.0)); box("bark", (x, 1.21, 1.9), (1.0, 0.05, 0.07))
    gearwheel("rust", (-2.6, 1.15, 3.35), 0.42)
    # the new sign going up on two ropes, the old one coming down
    box("side_color", (1.55, 0.95, 3.72), (3.6, 0.12, 0.8), rot=(0, -0.09, 0)); box("woodlight", (1.55, 1.02, 3.72), (3.8, 0.08, 0.98), rot=(0, -0.09, 0))
    gearwheel("steel", (0.5, 0.86, 3.63), 0.2)
    for i in range(3):
        box("bone", (1.45 + i * 0.6, 0.87, 3.72 + i * 0.054), (0.42, 0.03, 0.14), rot=(0, -0.09, 0))
    for x, z in ((0.1, 4.05), (3.1, 4.3)):
        limb("bark", (x, 1.4, 4.42), (x, 0.5, 4.5), 0.05); limb("canvas", (x, 0.9, z), (x, 0.62, 4.48), 0.025)
    box("rival", (-1.9, -0.35, G + 0.45), (3.3, 0.12, 0.75), rot=(-0.35, 0.05, 0.08)); box("bark", (-1.9, -0.29, G + 0.43), (3.5, 0.08, 0.92), rot=(-0.35, 0.05, 0.08))
    for i in range(3):
        box("bone", (-2.6 + i * 0.62, -0.45 + 0.05 * i, G + 0.5), (0.42, 0.03, 0.14), rot=(-0.35, 0.05, 0.08))
    # ladder and the Robot doing the hanging
    for x in (3.05, 3.5):
        limb("woodlight", (x, -0.35, G), (x, 0.95, 4.1), 0.045)
    for i in range(10):
        t = 0.06 + i * 0.095
        limb("woodlight", (3.05, -0.35 + 1.3 * t, G + 3.72 * t), (3.5, -0.35 + 1.3 * t, G + 3.72 * t), 0.028)
    put(lambda: robot(left=(0.35, -0.5, 1.45), right=(-0.4, -0.5, 1.5)), (3.27, -0.05, 2.05), PI, 1.05)
    put(lambda: robot(left=(0.3, -0.25, 1.9), right=(-0.2, -0.25, 1.75)), (-0.55, 0.15, G), PI + 0.2, 1.05)
    limb("canvas", (-0.75, 0.42, G + 1.95), (0.1, 0.58, 4.48), 0.022)
    # two colours on the flagpole
    limb("bark", (-5.6, 1.6, G), (-5.6, 1.6, 6.6), 0.09); ball("gold", (-5.6, 1.6, 6.68), 0.14, sub=1)
    sheet("side_color", (-5.52, 1.6, 6.4), (-3.95, 1.45, 6.2), (-4.1, 1.5, 5.75), (-3.95, 1.45, 5.3), (-5.52, 1.6, 5.4))
    sheet("rival", (-5.52, 1.55, 2.3), (-4.9, 1.2, 2.05), (-4.75, 1.2, 1.3), (-5.2, 1.4, 1.05), (-5.52, 1.55, 1.3))
    put(lambda: person("side_color", hat="flat", left=(0.2, -0.35, 1.45), right=(-0.2, -0.35, 1.3)), (-5.6, 0.95, G), PI, 1.05)
    # the buyer with the papers, the former owner on a suitcase
    put(lambda: person("side_color", hat="top", left=(0.25, -0.4, 1.2), right=(-0.2, -0.4, 1.15)), (1.1, -1.8, G), 1.1, 1.08)
    box("paper", (1.55, -1.95, G + 1.35), (0.4, 0.05, 0.5), rot=(0.5, 0, 1.1))
    box("wine", (2.9, -2.6, G + 0.25), (0.85, 0.55, 0.5), rot=(0, 0, 0.2)); box("gold", (2.85, -2.89, G + 0.35), (0.14, 0.04, 0.1), rot=(0, 0, 0.2))
    def sitting():
        limb("dark", (0.11, 0, 0.5), (0.13, -0.42, 0.5), 0.1, 0.09, mir=True); limb("dark", (0.13, -0.42, 0.5), (0.13, -0.45, 0.08), 0.085, 0.07, mir=True)
        box("dark", (0.13, -0.5, 0.06), (0.14, 0.3, 0.12), mir=True)
        box("rival", (0, -0.03, 0.82), (0.38, 0.26, 0.62), rot=(0.18, 0, 0), top=1.15)
        ball("skin", (0, -0.14, 1.32), (0.125, 0.13, 0.155)); ball("grey", (0, -0.09, 1.38), (0.13, 0.13, 0.12), sub=1)
        for s in (1, -1):
            path("rival", [(0.22 * s, -0.05, 1.05), (0.28 * s, -0.25, 0.8), (0.09 * s, -0.32, 1.15)], 0.075, 0.055); ball("skin", (0.09 * s, -0.32, 1.18), 0.06, sub=1)
    put(sitting, (2.9, -2.6, G + 0.03), -0.55, 1.08)
    # belongings on a handcart
    box("wood", (5.3, -1.7, G + 0.55), (2.0, 1.2, 0.12))
    for y in (-2.38, -1.02):
        ring("bark", (5.3, y, G + 0.42), 0.38, 0.06, (PI / 2, 0, 0), 14); limb("bark", (5.3, y, G + 0.05), (5.3, y, G + 0.8), 0.03); limb("bark", (4.93, y, G + 0.42), (5.67, y, G + 0.42), 0.03)
    box("bark", (5.85, -1.6, G + 1.0), (0.6, 0.6, 0.1)); box("bark", (6.1, -1.6, G + 1.35), (0.1, 0.6, 0.8))
    for x in (5.6, 6.05):
        for y in (-1.85, -1.35):
            limb("bark", (x, y, G + 0.6), (x, y, G + 1.0), 0.035)
    crate(4.75, -1.95, G + 0.6, 0.6, turn=0.2); barrel(4.85, -1.35, G + 0.6, 0.22, 0.6)
    limb("clay", (5.25, -2.0, G + 0.6), (5.25, -2.0, G + 0.85), 0.13, 0.17, n=8); ball("leafdark", (5.25, -2.0, G + 1.05), 0.24, sub=1)
    limb("bark", (6.3, -2.1, G + 0.55), (6.75, -2.1, G + 0.15), 0.035); limb("bark", (6.3, -1.3, G + 0.55), (6.75, -1.3, G + 0.15), 0.035)
    # former crew watching, torn paper
    put(lambda: person("moss", hat="canvas", left=(0.18, -0.25, 1.05), right=(-0.18, -0.25, 1.1)), (-3.6, -2.5, G), 2.6, 1.0)
    put(lambda: person("cloth", hat="flat", skin="skindark"), (-4.6, -2.2, G), 2.2, 1.02)
    put(lambda: person("wine", hat=None), (-4.2, -3.3, G), 2.7, 0.97)
    for x, y, r in ((-0.6, -2.9, 0.3), (0.2, -3.5, 1.1), (-1.4, -3.6, 0.7), (1.9, -3.6, 0.1)):
        box("paper", (x, y, G + 0.05), (0.32, 0.42, 0.02), rot=(0, 0, r))


@scene
def race_to_the_trader():
    slab(14, 10)
    for i, (x, y, w) in enumerate(((-5, -2.6, 2.4), (-2.6, -1.9, 2.2), (-0.4, -1.3, 2.2), (4.8, -2.7, 2.6), (2.7, -1.9, 2.4))):
        ball("dirt", (x, y, G - 0.02), (w * 0.75, 0.75, 0.06), rot=(0, 0, 0.25 if x < 1 else -0.25), sub=2)
    # landing at the back
    for x in (-2.2, 0, 2.2):
        for y in (0.4, 1.7):
            limb("bark", (x, y, G), (x, y, 1.6), 0.11)
    planks_floor("wood", -2.8, 2.8, 0.2, 1.9, 1.65, 5)
    for i in range(6):
        box("woodlight", (0.2, 0.05 - i * 0.26, 1.55 - i * 0.2), (1.5, 0.3, 0.09))
    for s in (-1, 1):
        limb("bark", (0.2 + 0.72 * s, 0.15, 1.5), (0.2 + 0.72 * s, -1.45, 0.3), 0.06)
    put(skyship, (0.2, 3.0, 1.35), 0.0, 1.3)
    put(lambda: person("wine", hat="top", left=(0.3, -0.35, 1.25), right=(-0.45, -0.15, 1.7)), (0.2, 0.9, 1.7), 0.0, 1.1)
    box("paper", (0.58, 0.5, 3.1), (0.34, 0.04, 0.45), rot=(0.25, 0, 0))
    lantern(-2.6, 0.35, 3.0, 1.8); limb("bark", (-2.6, 0.45, 1.7), (-2.6, 0.45, 3.2), 0.06)
    limb("bark", (2.7, 0.45, 1.7), (2.7, 0.45, 3.9), 0.06); box("slate", (2.7, 0.36, 3.5), (1.3, 0.08, 0.85))
    for i, m in enumerate(("glass", "leaf", "steel")):
        box(m, (2.3 + i * 0.4, 0.29, 3.5), (0.24, 0.05, 0.3))
    # runners: bent forward, each with a bill in the hand
    def runner(coat, hat, skin="skin", swing=1):
        limb("dark", (0.1, 0, 0.85), (0.12, -0.4 * swing, 0.55), 0.1, 0.085); limb("dark", (0.12, -0.4 * swing, 0.55), (0.12, -0.3 * swing, 0.12), 0.085, 0.07)
        limb("dark", (-0.1, 0, 0.85), (-0.12, 0.25 * swing, 0.5), 0.1, 0.085); limb("dark", (-0.12, 0.25 * swing, 0.5), (-0.12, 0.65 * swing, 0.42), 0.085, 0.07)
        box("dark", (0.12, -0.38 * swing, 0.08), (0.14, 0.3, 0.12)); box("dark", (-0.12, 0.72 * swing, 0.44), (0.14, 0.12, 0.28))
        box(coat, (0, -0.12, 1.1), (0.36, 0.25, 0.62), rot=(0.35, 0, 0), top=1.15)
        ball(skin, (0, -0.33, 1.58), (0.125, 0.13, 0.155)); ball("bark", (0, -0.28, 1.63), (0.13, 0.13, 0.12), sub=1)
        path(coat, [(0.22, -0.2, 1.3), (0.35, -0.02, 1.08), (0.3, -0.3, 0.98)], 0.075, 0.055); ball(skin, (0.3, -0.33, 0.98), 0.06, sub=1)
        path(coat, [(-0.22, -0.2, 1.3), (-0.33, -0.45, 1.25), (-0.3, -0.75, 1.5)], 0.075, 0.055); ball(skin, (-0.3, -0.77, 1.52), 0.06, sub=1)
        box("paper", (-0.3, -0.85, 1.68), (0.26, 0.03, 0.34), rot=(-0.3, 0, 0.9))
        if hat:
            cone(hat, (0, -0.32, 1.69), 0.23, 0.2, 0.03, n=9); cone(hat, (0, -0.31, 1.76), 0.13, 0.1, 0.13, n=9)
    put(lambda: runner("rival", "rival"), (1.9, -2.3, G), PI + 0.85, 1.1)
    put(lambda: runner("rival", None, "skindark", -1), (3.7, -2.9, G), PI + 0.95, 1.08)
    put(lambda: runner("rival", "rival"), (5.7, -2.6, G), PI + 1.2, 1.06)
    def rolling():
        robot(left=(0.4, -0.45, 1.1), right=(-0.4, -0.3, 1.45))
        box("paper", (-0.4, -0.36, 1.68), (0.28, 0.03, 0.36))
    put(rolling, (-1.4, -1.7, G), PI - 0.9, 1.15)
    put(rolling, (-3.4, -2.5, G), PI - 1.0, 1.15)
    crate(-5.4, -2.9, G, 0.7, "woodlight", 0.4)
    put(lambda: robot(left=(0.3, -0.5, 0.5), right=(-0.3, -0.5, 0.5)), (-5.2, -1.8, G), 0.1, 1.15)
    # the dropped bill, trees at the edge
    box("paper", (0.6, -3.5, G + 0.05), (0.32, 0.42, 0.02), rot=(0, 0, 0.6))
    for x, y, h in ((-6.0, 3.6, 3.4), (-5.0, 4.2, 4.2), (5.6, 4.1, 4.0), (6.3, 3.0, 3.1), (-6.3, 2.0, 2.6)):
        limb("bark", (x, y, G), (x, y, h * 0.5), 0.17, 0.11)
        for i in range(3):
            cone("leafdark" if i % 2 else "moss", (x, y, h * (0.42 + i * 0.22) + 0.4), h * (0.28 - i * 0.06), 0.05, h * 0.36, n=8)
    for x, y in ((-4.4, 1.5), (4.9, 1.6), (6.2, 0.4), (-6.1, -0.3)):
        ball("stonedark", (x, y, G + 0.12), (0.5, 0.4, 0.35), sub=1)


run(__file__)
