"""The Combhold's roster: everything build_models.py doesn't make for them. See rosters.py."""

from build_models import C, COLORS, PI, SN, ball, box, circle, cone, flames, limb, model, path, shard, sheet
from mathutils import Vector

COLORS["ore"] = "8a7048"
COLORS["wax"] = "e2c88f"
COLORS["wing"] = "cfe3ea"

# --- People. A bee is 1.4 high here without its feelers, and K makes that metres.
# Half of 0.5 m is then about 0.37.
K = 0.67


def bee(left, right, fuzz="bee", w=1.0, z=0.0, legs=True):
    """An upright bee without its abdomen, wings or clothes. `left` and `right` are where its hands are."""
    if legs:
        limb("beedark", (0.1 * w, 0.0, 0.55), (0.15 * w, -0.01, 0.08), 0.07, 0.06, mir=True)
        box("beedark", (0.15 * w, -0.05, 0.05), (0.14, 0.25, 0.1), mir=True)
    ball(fuzz, (0, 0.01, z + 0.8), (0.25 * w, 0.21 * w, 0.28))
    ball("bee", (0, -0.06, z + 1.2), (0.21, 0.2, 0.2))
    ball("black", (0.125, -0.175, z + 1.23), (0.085, 0.075, 0.115), rot=(0, 0.2, 0), sub=1, mir=True)
    path("beedark", [(0.07, -0.14, z + 1.36), (0.13, -0.24, z + 1.53), (0.2, -0.33, z + 1.55)], 0.022, n=4, mir=True)
    ball("beedark", (0.2, -0.33, z + 1.55), 0.042, sub=1, mir=True)
    for hand, s in ((left, 1), (right, -1)):
        shoulder = (0.21 * w * s, 0.0, z + 0.93)
        elbow = ((shoulder[0] + hand[0]) / 2 + 0.06 * s, hand[1] / 2 + 0.05, (shoulder[2] + hand[2]) / 2 - 0.06)
        path("beedark", [shoulder, elbow, hand], 0.06, 0.055, n=5)
        ball("beedark", hand, 0.075, sub=1)


def abdomen(points, sizes, stripes=("bee", "beedark")):
    """Stripes from point to point, each a thick short barrel, so that they show from every side."""
    for i, (a, b) in enumerate(zip(points, points[1:])):
        limb(stripes[i % len(stripes)], a, b, sizes[i], sizes[i + 1], n=9)


def wings(root, tip, across, m="wing"):
    """A pair of wings. `across` points from the middle of one to its edge."""
    root, tip, across = Vector(root), Vector(tip), Vector(across)
    shape = ((0, 0.12), (0.3, 0.75), (0.65, 1.0), (0.9, 0.7), (1.0, 0.1), (0.95, -0.45), (0.65, -0.75), (0.3, -0.5))
    points = [root.lerp(tip, along) + across * side for along, side in shape]
    for s in (1, -1):
        sheet(m, *[(p.x * s, p.y, p.z) for p in points][::s])


def scarf(z=0.0):
    """The Side's colour round the neck, where it shows from every side and from above."""
    cone("side_color", (0, -0.01, z + 1.01), 0.29, 0.17, 0.14, n=9)


@model(1.56 * K)
def combhold_worker():
    bee((0.34, -0.24, 0.72), (-0.33, -0.2, 0.8))
    abdomen([(0, 0.08, 0.76), (0, 0.2, 0.68), (0, 0.31, 0.58), (0, 0.42, 0.46), (0, 0.5, 0.36)], (0.19, 0.24, 0.24, 0.17, 0.03))
    wings((0.05, 0.15, 1.0), (0.36, 0.55, 0.92), (0.1, -0.09, 0.05))
    scarf()
    # A cap with a peak, and an apron with a pocket.
    ball("side_color", (0, -0.04, 1.29), (0.215, 0.21, 0.15))
    box("side_color", (0, -0.25, 1.32), (0.28, 0.17, 0.035), rot=(0.15, 0, 0), top=0.85)
    box("cloth", (0, -0.2, 0.68), (0.34, 0.05, 0.5), rot=(0.05, 0, 0), top=0.8)
    box("wood", (0, -0.235, 0.6), (0.2, 0.04, 0.14))
    # A six-sided pail, full, as large as its head.
    cone("wax", (0.36, -0.28, 0.5), 0.17, 0.22, 0.32, n=6)
    cone("beedark", (0.36, -0.28, 0.655), 0.235, 0.235, 0.05, n=6)
    cone("glow_amber", (0.36, -0.28, 0.69), 0.18, 0.18, 0.03, n=6)
    # A broad scraper, for wax, wood or stone.
    limb("wood", (-0.35, -0.2, 0.42), (-0.35, -0.24, 1.2), 0.03, n=5)
    box("steel", (-0.35, -0.24, 1.26), (0.26, 0.05, 0.18), top=1.25)


@model(1.6 * K)
def combhold_stinger():
    """It leans back with its abdomen swung forward, as a bee does to sting."""
    bee((0.33, -0.2, 0.95), (-0.33, -0.2, 0.95), "beedark", 0.85, 0.06, legs=False)
    for s in (1, -1):
        path("beedark", [(0.12 * s, 0.05, 0.62), (0.2 * s, 0.12, 0.35), (0.17 * s, 0.06, 0.03)], 0.055, 0.04, n=5)
    tail = [(0, 0.06, 0.7), (0, -0.06, 0.56), (0, -0.18, 0.5), (0, -0.3, 0.48), (0, -0.42, 0.49), (0, -0.52, 0.51)]
    abdomen(tail, (0.17, 0.22, 0.23, 0.2, 0.15, 0.1), ("bee", "beedark"))
    # The one great sting, with its barbs.
    limb("bone", (0, -0.5, 0.5), (0, -1.02, 0.6), 0.1, 0.0, n=6)
    for s in (1, -1):
        for y in (-0.64, -0.78):
            limb("bone", (0.04 * s, y, 0.535), (0.14 * s, y + 0.12, 0.54), 0.035, 0.0, n=4)
    wings((0.05, 0.12, 1.05), (0.5, 0.5, 1.45), (0.1, 0.05, -0.09))
    wings((0.05, 0.12, 0.98), (0.42, 0.5, 1.02), (0.05, 0.0, -0.09))
    scarf(0.06)
    # A band round the head whose ends fly behind.
    cone("side_color", (0, -0.06, 1.37), 0.215, 0.17, 0.11, n=9)
    for s, z in ((1, 1.42), (-1, 1.3)):
        sheet("side_color", (0.02 * s, 0.1, 1.4), (0.1 * s, 0.1, 1.33), (0.2 * s, 0.42, z - 0.06), (0.09 * s, 0.45, z + 0.08))


@model(1.62 * K)
def combhold_drone_guard():
    bee((0.26, -0.21, 0.78), (-0.36, -0.18, 0.86), w=1.22)
    abdomen([(0, 0.06, 0.78), (0, 0.19, 0.68), (0, 0.31, 0.57), (0, 0.42, 0.45), (0, 0.5, 0.36)], (0.24, 0.29, 0.28, 0.2, 0.06))
    wings((0.08, 0.16, 1.02), (0.6, 0.36, 1.2), (0.0, 0.1, 0.13))
    # Wax plates on the shoulders and a steel helmet with a comb of the Side's colour.
    for s in (1, -1):
        ball("side_color", (0.27 * s, 0.01, 0.99), (0.15, 0.17, 0.11), rot=(0, 0.4 * s, 0), sub=1)
    scarf()
    ball("steel", (0, -0.04, 1.29), (0.235, 0.23, 0.17))
    cone("gold", (0, -0.04, 1.27), 0.245, 0.24, 0.045, n=10)
    for i in range(4):
        box("side_color", (0, -0.17 + i * 0.1, 1.5 - (i - 1.2) ** 2 * 0.018), (0.07, 0.11, 0.16), rot=(0.3 - i * 0.28, 0, 0))
    # A shield like the lid of a cell, leaning back so that it shows from above.
    limb("gold", (0.2, -0.3, 0.68), (0.21, -0.35, 0.71), 0.34, n=6)
    limb("side_color", (0.21, -0.345, 0.706), (0.215, -0.365, 0.718), 0.285, n=6)
    limb("wax", (0.215, -0.36, 0.715), (0.22, -0.385, 0.73), 0.13, n=6)
    # A honey dipper, which is heavier than it looks.
    limb("wood", (-0.35, -0.14, 0.45), (-0.38, -0.24, 1.18), 0.035, n=5)
    for i in range(5):
        z, r = 1.12 + i * 0.085, (0.11, 0.15, 0.165, 0.15, 0.1)[i]
        cone("woodlight" if i % 2 == 0 else "wood", (-0.375 - i * 0.004, -0.232 - i * 0.011, z), r, r, 0.06 if i % 2 == 0 else 0.1, rot=(0.14, 0, 0), n=8)


# --- What every building is made of: six-sided cells. A cone of six has corners to the front and the back.
def hexa(m, x, y, low, h, r, top=None):
    cone(m, (x, y, low + h / 2), r, r if top is None else top, h, n=6)


def cell(x, y, h, r=0.45, m="bee", lid="glow_amber", low=0.0):
    """A cell with a dark rim. `lid` is what shows inside it."""
    hexa(m, x, y, low, h - low, r)
    hexa("beedark", x, y, h - 0.05, 0.1, r * 1.05)
    hexa(lid, x, y, h + 0.03, 0.045, r * 0.8)


def roof(x, y, z, r, h):
    """A pointed roof in the Side's colour with a dark edge and a knob."""
    hexa("beedark", x, y, z - 0.07, 0.09, r * 1.03)
    hexa("side_color", x, y, z, h, r, r * 0.08)
    ball("gold", (x, y, z + h), r * 0.14, sub=1)


def side(x, y, r, i):
    """The middle of side `i` of a cell and the way out of it. 4 is front left and 5 front right."""
    t = i * PI / 3
    a = r * C(PI / 6)
    return x + a * C(t), y + a * SN(t), t


def pot(x, y, z=0.1, k=1.0, m="orange"):
    """A pot of honey, open."""
    cone(m, (x, y, z + 0.12 * k), 0.1 * k, 0.17 * k, 0.24 * k, n=8)
    cone(m, (x, y, z + 0.29 * k), 0.17 * k, 0.12 * k, 0.1 * k, n=8)
    cone("wax", (x, y, z + 0.35 * k), 0.145 * k, 0.145 * k, 0.05 * k, n=8)
    cone("glow_amber", (x, y, z + 0.38 * k), 0.105 * k, 0.105 * k, 0.03 * k, n=8)


def banner(x, y, top, w=0.34, h=0.7):
    """A pennant that leans out, on its own pole."""
    limb("beedark", (x, y, 0.05), (x, y, top), 0.045, n=5)
    limb("beedark", (x - w * 0.6, y - 0.03, top - 0.07), (x + w * 0.6, y - 0.03, top - 0.07), 0.03, n=4)
    sheet("side_color", (x - w / 2, y - 0.06, top - 0.08), (x + w / 2, y - 0.06, top - 0.08), (x + w / 2, y - 0.2, top - h),
          (x, y - 0.24, top - h - 0.16), (x - w / 2, y - 0.2, top - h))


# --- Buildings
@model(None)
def combhold_hq():
    """The old hive: a great stepped dome, round which the first cells were built."""
    hexa("bark", 0, 0, 0, 0.12, 1.9, 1.84)
    # The dome. Its upper half is painted.
    y = 0.28
    steps = ((0.1, 0.62, 1.42, 1.5, "bee"), (0.78, 0.55, 1.45, 1.36, "wax"), (1.39, 0.52, 1.28, 1.13, "bee"),
             (1.97, 0.48, 1.06, 0.86, "side_color"), (2.51, 0.42, 0.78, 0.52, "side_color"), (2.99, 0.3, 0.46, 0.2, "side_color"))
    for low, h, r1, r2, m in steps:
        hexa(m, 0, y, low, h, r1, r2)
        hexa("beedark", 0, y, low + h - 0.01, 0.08, r2 * 1.02)
    ball("gold", (0, y, 3.42), (0.17, 0.17, 0.2), sub=1)
    cone("gold", (0, y, 3.72), 0.07, 0, 0.36, n=5)
    # Windows, lit, on every side that shows.
    for i, z, r in ((4, 1.62, 1.25), (5, 1.62, 1.25), (0, 1.62, 1.25), (3, 1.62, 1.25), (4, 2.2, 1.0), (5, 2.2, 1.0)):
        wx, wy, t = side(0, y, r, i)
        limb("beedark", (wx - 0.06 * C(t), wy - 0.06 * SN(t), z), (wx + 0.03 * C(t), wy + 0.03 * SN(t), z), 0.19, n=6)
        limb("glow_amber", (wx, wy, z), (wx + 0.05 * C(t), wy + 0.05 * SN(t), z), 0.125, n=6)
    # The way in, where bees land.
    box("beedark", (0, -1.08, 0.62), (0.98, 0.72, 1.06), top=0.9)
    box("wax", (0, -1.1, 1.18), (1.12, 0.8, 0.1))
    box("side_color", (0, -1.12, 1.26), (0.92, 0.66, 0.09))
    box("black", (0, -1.43, 0.53), (0.58, 0.06, 0.82), top=0.8)
    box("woodlight", (0, -1.58, 0.17), (0.8, 0.36, 0.1), rot=(0.12, 0, 0))
    # Cells round it, lower and lower.
    for x, cy, h, r, m, lid in ((1.22, -0.72, 0.92, 0.42, "bee", "glow_amber"), (-1.22, -0.72, 0.7, 0.42, "orange", "wax"),
                                (1.26, 0.98, 1.2, 0.4, "orange", "wax"), (-1.26, 0.98, 1.05, 0.4, "bee", "glow_amber"),
                                (0.68, -1.4, 0.4, 0.32, "orange", "wax"), (-0.68, -1.4, 0.5, 0.32, "bee", "glow_amber")):
        cell(x, cy, h, r, m, lid)
    for s in (1, -1):
        banner(1.42 * s, -0.1, 2.35, 0.42, 0.85)


@model(None)
def combhold_honey_press():
    """A vat of honey under a screw as thick as a tree, turned by a wheel."""
    hexa("bark", 0, 0, 0, 0.1, 1.45, 1.41)
    x, y = 0.1, 0.18
    hexa("wax", x, y, 0.08, 0.72, 0.98, 1.05)
    for z in (0.22, 0.6):
        hexa("beedark", x, y, z, 0.1, 1.05)
    hexa("beedark", x, y, 0.79, 0.1, 1.09)
    hexa("glow_amber", x, y, 0.86, 0.05, 0.92)
    # The plate that presses, the frame and the wheel.
    hexa("wood", x, y, 0.92, 0.16, 0.5)
    for s in (1, -1):
        limb("wood", (x + 1.02 * s, y, 0.05), (x + 0.9 * s, y, 1.95), 0.13, 0.11)
        limb("wood", (x + 0.93 * s, y, 1.45), (x + 0.45 * s, y, 1.86), 0.07, n=5)
    box("wood", (x, y, 1.95), (2.2, 0.32, 0.24))
    limb("steel", (x, y, 1.0), (x, y, 2.3), 0.13, n=8)
    for i in range(3):
        cone("dark", (x, y, 1.2 + i * 0.2), 0.165, 0.165, 0.05, rot=(0.12, 0.1, 0), n=8)
    hexa("side_color", x, y, 2.28, 0.13, 0.62)
    hexa("beedark", x, y, 2.4, 0.03, 0.44)
    for i in range(3):
        box("side_color", (x, y, 2.43), (0.86, 0.09, 0.05), rot=(0, 0, i * PI / 3 + PI / 6))
    hexa("gold", x, y, 2.4, 0.12, 0.14)
    for px, py, t in circle(6, 0.6, PI / 2):
        limb("wood", (x + px, y + py, 2.36), (x + px * 1.12, y + py * 1.12, 2.62), 0.035, n=5)
    # A spout that fills the pots.
    box("wood", (-0.32, -0.88, 0.52), (0.2, 0.42, 0.07), rot=(0.3, 0, -0.5))
    limb("glow_amber", (-0.42, -1.02, 0.47), (-0.42, -1.05, 0.3), 0.045, n=5)
    pot(-0.42, -1.05, 0.08, 0.85)
    pot(0.05, -1.17, 0.08, 1.0, "bee")
    pot(0.48, -0.98, 0.08, 1.15)
    pot(-0.88, -0.72, 0.08, 1.05, "bee")
    box("side_color", (0.94, -0.62, 0.3), (0.42, 0.42, 0.4), rot=(0, 0, PI / 3))
    for a, b in ((-0.08, 0.05), (0.1, -0.06)):
        cone("wax", (0.94 + a, -0.62 + b, 0.52), 0.11, 0.11, 0.08, n=6)


@model(None)
def combhold_royal_yard():
    """A floor of cells where Workers learn to fight, watched from a royal box."""
    hexa("bark", 0, 0, 0, 0.1, 1.47, 1.44)
    r = 0.36
    dx = r * 2 * C(PI / 6) + 0.02
    for row, y in enumerate((-0.98, -0.43, 0.12)):
        for i in range(3 if row % 2 == 0 else 4):
            x = (i - (1 if row % 2 == 0 else 1.5)) * dx
            m = "side_color" if (row, i) in ((0, 1), (1, 1), (1, 2), (2, 1)) else ("wax" if (row + i) % 2 else "cloth")
            if abs(x) < 1.0 or row == 1:
                hexa(m, x * 0.97, y, 0.09, 0.08 if m != "side_color" else 0.11, r * 0.94)
    # A low wall of cells round the back, open to the front.
    for x, y, h in ((-1.12, -0.02, 0.5), (1.12, -0.02, 0.5), (-1.08, 0.55, 0.72), (1.08, 0.55, 0.72)):
        cell(x, y, h, 0.28, "bee", "gold")
    # The royal box: a throne under a roof on four posts.
    cell(0, 0.86, 0.55, 0.52, "orange", "wax")
    for s in (1, -1):
        for y in (0.59, 1.13):
            limb("beedark", (0.4 * s, y, 0.3), (0.4 * s, y, 1.62), 0.05, n=5)
    roof(0, 0.86, 1.66, 0.6, 0.62)
    box("gold", (0, 0.99, 0.95), (0.34, 0.08, 0.7), top=0.75)
    box("red", (0, 0.86, 0.68), (0.32, 0.3, 0.16))
    # A hornet of straw on a post, much stung, and arms on a rack.
    x, y = -0.55, -0.22
    limb("wood", (x, y, 0.1), (x, y, 0.95), 0.05)
    for i, m in enumerate(("cloth", "red", "cloth", "red")):
        limb(m, (x, y + 0.02, 0.62 + i * 0.13), (x, y + 0.02, 0.76 + i * 0.13), 0.14 + (0.03 if i in (1, 2) else 0), n=8)
    ball("cloth", (x, y, 1.24), 0.15, sub=1)
    for s in (1, -1):
        limb("black", (x + 0.05 * s, y - 0.13, 1.22), (x + 0.1 * s, y - 0.13, 1.3), 0.025, n=4)
        sheet("wing", (x + 0.1 * s, y + 0.06, 1.05), (x + 0.42 * s, y + 0.1, 1.24), (x + 0.4 * s, y + 0.1, 1.0), (x + 0.12 * s, y + 0.06, 0.92))
    limb("bone", (x + 0.1, y - 0.1, 0.92), (x + 0.32, y - 0.5, 1.12), 0.045, 0.02, n=5)
    for s in (1, -1):
        limb("wood", (0.6 + 0.32 * s, -0.02, 0.1), (0.6 + 0.32 * s, 0.06, 0.85), 0.04, n=5)
    limb("wood", (0.24, 0.05, 0.78), (0.96, 0.05, 0.78), 0.035, n=5)
    for i, m in enumerate(("gold", "side_color")):
        sx = 0.42 + i * 0.36
        limb(m, (sx, -0.05, 0.52), (sx, -0.1, 0.55), 0.2, n=6)
        limb("wax", (sx, -0.09, 0.545), (sx, -0.12, 0.56), 0.09, n=6)
    for s in (1, -1):
        banner(0.78 * s, 1.05, 1.95, 0.3, 0.62)


@model(None)
def combhold_wax_smelter():
    """A furnace built like a hive, with candles as thick as chimneys."""
    hexa("bark", 0, 0, 0, 0.1, 1.46, 1.43)
    x, y = -0.38, 0.28
    hexa("stonedark", x, y, 0.06, 0.6, 0.95, 0.9)
    hexa("stone", x, y, 0.66, 0.5, 0.86, 0.72)
    hexa("stonedark", x, y, 1.16, 0.45, 0.7, 0.5)
    for z, r in ((0.6, 0.94), (1.11, 0.76)):
        hexa("rust", x, y, z, 0.1, r)
    hexa("rust", x, y, 1.57, 0.12, 0.55)
    hexa("glow_red", x, y, 1.66, 0.05, 0.4)
    ball("glow_amber", (x, y, 1.7), (0.2, 0.2, 0.08), sub=1)
    # Its mouth, and what runs out of it.
    fx, fy = x, y - 0.86
    box("stone", (fx, fy + 0.05, 0.46), (0.78, 0.36, 0.76), top=0.8)
    box("black", (fx, fy - 0.12, 0.42), (0.5, 0.06, 0.5), top=0.75)
    flames(fx, fy - 0.12, 0.12, 0.42)
    box("dark", (fx, fy - 0.4, 0.14), (0.3, 0.5, 0.09))
    box("glow_amber", (fx, fy - 0.4, 0.18), (0.17, 0.48, 0.04))
    # The candles: wax that ran down, and a flame each.
    for cx, cy, r, h in ((0.5, 0.95, 0.24, 2.15), (-0.42, 1.12, 0.2, 2.5), (0.92, 0.72, 0.17, 1.6)):
        cone("wax", (cx, cy, h / 2), r * 1.08, r, h, n=9)
        cone("wax", (cx, cy, h - 0.05), r * 1.18, r * 1.05, 0.12, n=9)
        for i in range(5):
            t = i * 2 * PI / 5 + h
            limb("wax", (cx + r * C(t), cy + r * SN(t), h - 0.05), (cx + r * 1.08 * C(t), cy + r * 1.08 * SN(t), h - 0.35 - 0.12 * (i % 3)), 0.06, 0.035, n=5)
        limb("black", (cx, cy, h), (cx, cy, h + 0.1), 0.03, n=4)
        cone("flame", (cx, cy, h + 0.2), r * 0.45, 0, 0.3, n=6)
        cone("flameyellow", (cx, cy - 0.05, h + 0.14), r * 0.28, 0, 0.18, n=5)
    # A roof over the bellows and the crew.
    for px, py, h in ((0.55, 0.32, 1.3), (0.55, -0.62, 1.05), (1.12, -0.52, 0.92), (1.12, 0.28, 1.15)):
        limb("beedark", (px, py, 0.05), (px, py, h), 0.05, n=5)
    box("side_color", (0.82, -0.14, 1.2), (0.84, 1.24, 0.07), rot=(0.24, 0.16, 0))
    hexa("wax", 0.8, -0.3, 1.18, 0.07, 0.2)
    box("wood", (0.78, -0.1, 0.3), (0.42, 0.5, 0.36))
    box("red", (0.78, -0.1, 0.52), (0.4, 0.46, 0.12), top=0.8)
    # What goes in, and what comes out.
    for i, (a, z) in enumerate(((0.0, 0.2), (0.2, 0.2), (0.1, 0.36))):
        limb("wood", (0.35 + a, -1.02, z), (0.72 + a, -0.8, z), 0.1, n=7)
        limb("woodlight", (0.335 + a, -1.03, z), (0.35 + a, -1.02, z), 0.075, n=7)
    for px, py, r in ((-1.05, -0.62, 0.17), (-0.95, -0.38, 0.14), (-1.12, -0.3, 0.13)):
        ball("ore", (px, py, 0.08 + r * 0.7), (r, r, r * 0.85), rot=(px, py, r), sub=1)
    for i, (px, z) in enumerate(((-0.06, 0.15), (0.14, 0.15), (0.04, 0.26))):
        box("steel", (px + 0.02, -1.14, z), (0.16, 0.34, 0.11), rot=(0, 0, 0.06 * i), top=0.8)


@model(None)
def combhold_sting_post():
    """The hind end of a bee, larger than any bee, on a stack of cells. All that lies above 1.62 turns."""
    hexa("bark", 0, 0, 0, 0.1, 0.96, 0.93)
    hexa("bee", 0, 0, 0.08, 0.6, 0.66, 0.6)
    hexa("beedark", 0, 0, 0.64, 0.09, 0.66)
    hexa("wax", 0, 0, 0.72, 0.5, 0.55, 0.52)
    hexa("beedark", 0, 0, 1.18, 0.09, 0.58)
    hexa("side_color", 0, 0, 1.26, 0.2, 0.62, 0.74)
    hexa("beedark", 0, 0, 1.45, 0.09, 0.77)
    hexa("wax", 0, 0, 1.52, 0.05, 0.62)
    for x, y, h, m in ((0.56, -0.5, 0.42, "orange"), (-0.6, -0.42, 0.62, "bee"), (-0.5, 0.55, 0.5, "orange"), (0.6, 0.45, 0.75, "bee")):
        cell(x, y, h, 0.26, m, "glow_amber")
    # The head: it aims to the front and holds its own honey.
    cone("dark", (0, 0, 1.7), 0.3, 0.26, 0.12, n=8)
    points = [(0, 0.62, 2.08), (0, 0.45, 2.14), (0, 0.2, 2.16), (0, -0.05, 2.14), (0, -0.3, 2.1), (0, -0.52, 2.05), (0, -0.7, 2.0)]
    abdomen(points, (0.16, 0.32, 0.42, 0.44, 0.38, 0.28, 0.17), ("beedark", "bee", "side_color"))
    limb("bone", (0, -0.66, 2.01), (0, -1.3, 1.88), 0.14, 0.0, n=6)
    for s in (1, -1):
        limb("bone", (0.05 * s, -0.86, 1.97), (0.17 * s, -0.72, 1.98), 0.045, 0, n=4)
        limb("dark", (0.27 * s, 0.05, 1.72), (0.4 * s, 0.05, 2.05), 0.06, n=5)
    cone("wax", (0, 0.2, 2.62), 0.16, 0.22, 0.2, n=6)
    cone("glow_amber", (0, 0.2, 2.72), 0.17, 0.17, 0.04, n=6)


def station():
    """What the Stations share: a yard, an office with a roof and a store beside it."""
    hexa("bark", 0, 0, 0, 0.1, 1.45, 1.42)
    cell(-0.55, 0.62, 1.2, 0.56, "bee", "wax")
    roof(-0.55, 0.62, 1.3, 0.68, 0.6)
    x, y, t = side(-0.55, 0.62, 0.56, 5)
    limb("beedark", (x - 0.05 * C(t), y - 0.05 * SN(t), 0.82), (x + 0.03 * C(t), y + 0.03 * SN(t), 0.82), 0.17, n=6)
    limb("glow_amber", (x, y, 0.82), (x + 0.05 * C(t), y + 0.05 * SN(t), 0.82), 0.11, n=6)
    x, y, t = side(-0.55, 0.62, 0.56, 4)
    limb("beedark", (x - 0.05 * C(t), y - 0.05 * SN(t), 0.42), (x + 0.03 * C(t), y + 0.03 * SN(t), 0.42), 0.29, n=6)
    limb("black", (x, y, 0.42), (x + 0.05 * C(t), y + 0.05 * SN(t), 0.42), 0.22, n=6)
    cell(0.38, 1.02, 0.7, 0.38, "orange", "wax")
    banner(-1.12, -0.12, 1.5, 0.3, 0.6)


def bins(places, m="wax"):
    """Open cells to keep things in."""
    for x, y, h, r in places:
        hexa(m, x, y, 0.08, h - 0.08, r)
        hexa("beedark", x, y, h - 0.04, 0.09, r * 1.05)
        hexa("black", x, y, h + 0.035, 0.03, r * 0.82)


@model(None)
def combhold_wood_station():
    station()
    # Logs, stacked the way bees stack everything: each in the gap of two others.
    for row, xs in enumerate(((0.2, 0.55, 0.9), (0.375, 0.725), (0.55,))):
        for i, x in enumerate(xs):
            y, z = 0.02 * ((row + i) % 3), 0.27 + row * 0.3
            limb("wood" if (row + i) % 2 else "bark", (x, -0.72 + y, z), (x, 0.48 + y, z), 0.175, n=6)
            limb("woodlight", (x, -0.74 + y, z), (x, -0.72 + y, z), 0.14, n=6)
    for s in (1, -1):
        limb("beedark", (0.55 + 0.56 * s, -0.3, 0.05), (0.55 + 0.56 * s, -0.3, 0.72), 0.04, n=5)
    # A trunk on a trestle, half sawn, and planks.
    for x in (-0.72, -0.18):
        limb("beedark", (x, -0.96, 0.05), (x, -0.62, 0.55), 0.04, n=5)
        limb("beedark", (x, -0.62, 0.05), (x, -0.96, 0.55), 0.04, n=5)
    limb("wood", (-0.95, -0.79, 0.58), (0.05, -0.79, 0.58), 0.13, n=8)
    limb("woodlight", (0.04, -0.79, 0.58), (0.06, -0.79, 0.58), 0.1, n=8)
    box("steel", (-0.42, -0.79, 0.82), (0.05, 0.62, 0.2), rot=(0.12, 0, 0))
    limb("wood", (-0.42, -1.08, 0.72), (-0.42, -1.1, 1.0), 0.035, n=5)
    for i in range(3):
        box("woodlight", (0.32, -1.02 + i * 0.03, 0.13 + i * 0.07), (0.62, 0.2, 0.055), rot=(0, 0, 0.32 - 0.12 * i))


@model(None)
def combhold_ore_station():
    station()
    bins(((0.72, 0.28, 0.72, 0.46), (0.32, -0.42, 0.5, 0.46), (-0.48, -0.58, 0.32, 0.4)))
    for x, y, z, r, m in ((0.6, 0.18, 0.82, 0.22, "ore"), (0.88, 0.22, 0.8, 0.2, "stone"), (0.74, 0.46, 0.8, 0.21, "ore"), (0.74, 0.26, 1.0, 0.17, "ore"),
                          (0.18, -0.5, 0.6, 0.21, "ore"), (0.46, -0.5, 0.6, 0.2, "stonedark"), (0.34, -0.26, 0.6, 0.22, "ore"), (0.33, -0.45, 0.78, 0.16, "ore"),
                          (-0.58, -0.62, 0.4, 0.17, "stone"), (-0.36, -0.54, 0.4, 0.18, "ore")):
        ball(m, (x, y, z), (r, r, r * 0.85), rot=(x * 3, y * 5, z), sub=1)
    # A barrow in the Side's colour, and a pick.
    box("side_color", (0.95, -0.55, 0.36), (0.36, 0.52, 0.24), rot=(0, 0, 0.2), top=1.25)
    ball("ore", (0.93, -0.5, 0.5), (0.17, 0.2, 0.12), sub=1)
    limb("dark", (0.8, -0.86, 0.16), (0.9, -0.88, 0.16), 0.13, n=8)
    limb("wood", (-0.02, -1.08, 0.12), (-0.18, -0.95, 0.85), 0.035, n=5)
    path("steel", [(-0.44, -0.98, 0.76), (-0.18, -0.95, 0.88), (0.08, -0.93, 0.8)], 0.045, 0.02, n=4)


@model(None)
def combhold_crystal_station():
    station()
    bins(((0.72, 0.28, 0.6, 0.46), (0.32, -0.42, 0.42, 0.46), (-0.48, -0.58, 0.3, 0.4)))
    for x, y, z, h, r, a, b, m in ((0.72, 0.28, 0.6, 1.0, 0.18, 0, 0.05, "glow_violet"), (0.92, 0.2, 0.55, 0.68, 0.13, 0.1, 0.35, "purple"), (0.55, 0.36, 0.55, 0.72, 0.14, -0.1, -0.35, "purple"),
                                   (0.32, -0.4, 0.42, 0.8, 0.17, 0, -0.08, "purple"), (0.5, -0.5, 0.4, 0.55, 0.12, 0.3, 0.35, "glow_violet"), (0.16, -0.5, 0.4, 0.5, 0.12, 0.25, -0.4, "glow_violet"),
                                   (-0.5, -0.56, 0.28, 0.6, 0.14, 0.05, -0.1, "glow_violet"), (-0.34, -0.66, 0.28, 0.42, 0.1, 0.3, 0.35, "purple")):
        shard(m, (x, y, z), r, h, (a, b, 0.3))
    # Tongs on a stand, to hold one by the edges, and a padded box.
    box("side_color", (0.95, -0.55, 0.26), (0.38, 0.46, 0.3), rot=(0, 0, 0.35))
    box("cloth", (0.95, -0.55, 0.42), (0.3, 0.38, 0.05), rot=(0, 0, 0.35))
    shard("purple", (0.95, -0.55, 0.52), 0.09, 0.42, (PI / 2, 0, 0.5))
    limb("wood", (-0.05, -1.08, 0.08), (-0.05, -1.02, 0.95), 0.04, n=5)
    for s in (1, -1):
        path("steel", [(-0.05, -1.06, 0.92), (-0.05 + 0.16 * s, -1.1, 0.7), (-0.05 + 0.03 * s, -1.12, 0.42)], 0.028, n=4)


# --- Things no Side owns, so they have no colour of one.
@model(None)
def combhold_honey_pile():
    """Honey that lies on the ground: pots, one tipped over, and broken comb."""
    cone("glow_amber", (0.02, -0.1, 0.02), 0.62, 0.56, 0.04, n=9)
    pot(-0.32, 0.22, 0, 1.45)
    pot(0.3, 0.3, 0, 1.2, "bee")
    pot(-0.02, 0.46, 0, 1.0, "bee")
    limb("orange", (0.42, -0.12, 0.2), (0.2, -0.3, 0.17), 0.13, 0.21, n=8)
    limb("orange", (0.2, -0.3, 0.17), (0.12, -0.365, 0.16), 0.21, 0.15, n=8)
    limb("glow_amber", (0.12, -0.365, 0.16), (0.09, -0.39, 0.155), 0.11, n=8)
    for x, y, z, t in ((-0.5, -0.22, 0.16, 0.5), (-0.28, -0.36, 0.1, -0.2), (-0.66, 0.02, 0.09, 0.2)):
        for i in range(3):
            a = i * 2 * PI / 3 + t
            px, py = x + 0.105 * C(a), y + 0.105 * SN(a)
            cone("wax", (px, py, z), 0.12, 0.12, 0.17, n=6)
            cone("glow_amber" if i else "beedark", (px, py, z + 0.09), 0.085, 0.085, 0.02, n=6)


@model(None)
def combhold_swarm():
    """The cloud of bees that follows a Unit: a ring at the height of its head, open in the middle."""
    for i in range(14):
        t = i * 2.4
        r, z = 0.36 + 0.16 * (i * 5 % 4) / 3, 0.62 + 0.8 * (i * 3 % 7) / 6
        x, y = r * C(t), r * SN(t)
        ux, uy = -SN(t), C(t)  # The way it flies.
        limb("bee", (x - ux * 0.02, y - uy * 0.02, z), (x + ux * 0.07, y + uy * 0.07, z + 0.01), 0.055, 0.045, n=6)
        limb("beedark", (x - ux * 0.075, y - uy * 0.075, z - 0.015), (x - ux * 0.02, y - uy * 0.02, z), 0.045, 0.057, n=6)
        limb("bee", (x - ux * 0.13, y - uy * 0.13, z - 0.03), (x - ux * 0.075, y - uy * 0.075, z - 0.015), 0.015, 0.045, n=6)
        for s in (1, -1):
            ox, oy = C(t) * s, SN(t) * s
            sheet("wing", (x, y, z + 0.05), (x + ox * 0.13 + ux * 0.02, y + oy * 0.13 + uy * 0.02, z + 0.12), (x + ox * 0.12 - ux * 0.07, y + oy * 0.12 - uy * 0.07, z + 0.1))
