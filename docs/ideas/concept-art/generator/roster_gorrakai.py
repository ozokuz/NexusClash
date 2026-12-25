"""The Gorrakai's roster: everything build_models.py doesn't make for them. See rosters.py."""

from build_models import C, COLORS, PI, SN, ball, box, circle, cone, disc, flames, limb, model, path, ring, sheet

COLORS["ore"] = "8a7048"
COLORS["hide"] = "80684e"
COLORS["hidedark"] = "5f4a37"

# --- People. An orc is 1.42 high here without what it wears, and K makes that metres.
# Half of 0.5 m is then about 0.35, and about 0.32 for the elites, who are a little larger.
K, ELITE = 0.7, 0.77


def orc(top, legs, left, right, sleeves="orc", x=0.0):
    """A hunched orc with heavy arms and its head low between the shoulders. `left` and `right` are where its hands are."""
    limb(legs, (0.12, 0.03, 0.5), (0.15, 0.0, 0.1), 0.105, 0.09, mir=True)
    box("dark", (0.15, -0.05, 0.06), (0.16, 0.28, 0.12), mir=True)
    box("bark", (0, 0.02, 0.5), (0.4, 0.27, 0.14))
    box(top, (0, 0.02, 0.8), (0.38, 0.25, 0.52), rot=(0.08, 0, 0), top=1.32)
    ball("orc", (0, 0.03, 1.08), (0.24, 0.17, 0.14), sub=1)
    ball("orc", (x, -0.11, 1.25), (0.165, 0.165, 0.175))
    box("orc", (x, -0.18, 1.15), (0.23, 0.18, 0.12), top=0.9)
    for s in (1, -1):
        cone("bone", (x + 0.085 * s, -0.27, 1.21), 0.034, 0, 0.17, n=5)
        cone("orc", (x + 0.2 * s, -0.07, 1.29), 0.055, 0, 0.2, rot=(0, 1.15 * s, 0), n=4)
        ball("glow_amber", (x + 0.07 * s, -0.255, 1.29), (0.032, 0.02, 0.022), sub=1)
    for hand, s in ((left, 1), (right, -1)):
        shoulder = (0.27 * s, 0.02, 1.02)
        elbow = ((shoulder[0] + hand[0]) / 2 + 0.07 * s, hand[1] / 2 + 0.06, (shoulder[2] + hand[2]) / 2 - 0.07)
        path(sleeves, [shoulder, elbow], 0.095, 0.085)
        ball("orc", elbow, 0.085, sub=1)
        limb("orc", elbow, hand, 0.08, 0.095)
        ball("orc", hand, 0.095, sub=1)


def pauldrons(m, x=0.27, r=0.15, spikes=0):
    for s in (1, -1):
        ball(m, (x * s, 0.02, 1.1), (r, r * 1.1, r * 0.75), rot=(0, 0.35 * s, 0), sub=1)
        for i in range(spikes):
            cone("bone", ((x + 0.03) * s, -0.07 + 0.16 * i, 1.2), 0.035, 0, 0.17, rot=(0, 0.5 * s, 0), n=5)


def cleaver_blade(x, y, z, k=1.0, turn=0.0, edge=1):
    """A blade as broad as its bearer's back, flat to the front, on a short haft from the hand at x, y, z.
    `edge` is the side its cutting edge is on: 1 for the orc's right, -1 for its left."""
    c, s = C(turn), SN(turn)

    def at(a, b):
        return x + (a * c + b * s) * k, z + (b * c - a * s) * k

    (hx, hz), (tx, tz) = at(0, -0.17), at(0, 0.2)
    limb("wood", (hx, y, hz), (tx, y, tz), 0.036, n=5)
    mx, mz = at(-0.035 * edge, 0.42)
    box("grey", (mx, y, mz), (0.3 * k, 0.06, 0.5 * k), rot=(0, turn, 0), top=1.2)
    ex, ez = at(-0.2 * edge, 0.44)
    box("stonelight", (ex, y, ez), (0.075 * k, 0.035, 0.52 * k), rot=(0, turn - 0.05 * edge, 0), top=1.1)
    bx, bz = at(0, 0.17)
    box("dark", (bx, y, bz), (0.16 * k, 0.09, 0.07), rot=(0, turn, 0))


def drum(at, r, h, tilt, rim="side_color", painted=False):
    """A drum with its skin up, leaning back by `tilt`. `painted` puts a red sun on the skin."""
    x, y, z = at
    ux, uz = -SN(tilt), C(tilt)
    a, b = (x, y - ux * h / 2, z - uz * h / 2), (x, y + ux * h / 2, z + uz * h / 2)
    limb("red", a, b, r * 0.85, r, n=11)
    for t, thick in ((0.06, 0.05), (0.88, 0.09)):
        p = [a[i] + (b[i] - a[i]) * t for i in range(3)]
        q = [a[i] + (b[i] - a[i]) * (t + thick / h * 0.6) for i in range(3)]
        limb(rim, p, q, r * 1.09, n=11)
    limb("bone", b, (b[0], b[1] + ux * 0.02, b[2] + uz * 0.02), r * 0.95, n=11)
    if painted:
        limb("red", b, (b[0], b[1] + ux * 0.03, b[2] + uz * 0.03), r * 0.5, n=9)


def drumstick(hand, tip):
    limb("wood", hand, tip, 0.028, n=5)
    ball("cloth", tip, 0.065, sub=1)


@model(1.36 * K)
def gorrakai_worker():
    orc("hidedark", "brown", (0.3, -0.24, 0.78), (-0.33, -0.2, 0.74), sleeves="side_color")
    # A cloth tied round the head, and an apron.
    ball("side_color", (0, -0.09, 1.31), (0.18, 0.178, 0.13))
    ball("side_color", (0.02, 0.1, 1.27), (0.06, 0.05, 0.05), sub=1)
    box("hide", (0, -0.145, 0.66), (0.28, 0.04, 0.42), rot=(0.05, 0, 0))
    # A wide basket on the back, with what it was sent for.
    cone("cloth", (0, 0.25, 0.93), 0.13, 0.2, 0.46, n=8)
    ring("bark", (0, 0.25, 1.15), 0.2, 0.03, n=8)
    for x, y, z, r, m in ((-0.08, 0.22, 1.19, 0.095, "ore"), (0.03, 0.33, 1.18, 0.09, "stone")):
        ball(m, (x, y, z), (r, r, r * 0.8), rot=(x, y, z), sub=1)
    limb("woodlight", (0.08, 0.2, 1.0), (0.13, 0.22, 1.34), 0.045, n=6)
    # A stone hammer.
    limb("wood", (-0.33, -0.22, 0.45), (-0.33, -0.2, 1.08), 0.032, n=5)
    box("stonelight", (-0.33, -0.2, 1.1), (0.27, 0.13, 0.15), rot=(0, 0.06, 0))


@model(1.52 * K)
def gorrakai_cleaver():
    orc("hidedark", "dark", (0.33, -0.2, 0.7), (-0.32, -0.22, 0.84))
    pauldrons("side_color")
    # A crest, and a strap across the chest.
    for i in range(4):
        cone("side_color", (0, -0.17 + i * 0.09, 1.46 - i * i * 0.012), 0.08, 0.015, 0.29, rot=(0.15 - i * 0.28, 0, 0), n=4)
    box("cloth", (0, -0.155, 0.86), (0.09, 0.05, 0.58), rot=(0.1, 0.6, 0))
    box("side_color", (0, -0.13, 0.42), (0.22, 0.05, 0.32), top=1.1)
    cleaver_blade(-0.32, -0.25, 0.84, 0.92, -0.04)


@model(1.56 * ELITE)
def gorrakai_elite_cleaver():
    orc("dark", "dark", (0.32, -0.22, 0.82), (-0.32, -0.22, 0.82))
    pauldrons("side_color", 0.26, 0.17, 2)
    helmet()
    # Plates, a skull for a buckle and a cloak of hide.
    box("steel", (0, -0.13, 0.9), (0.36, 0.06, 0.32), rot=(0.1, 0, 0), top=1.15)
    box("gold", (0, -0.165, 0.92), (0.06, 0.04, 0.32), rot=(0.1, 0, 0))
    ball("bone", (0, -0.15, 0.55), (0.08, 0.06, 0.075), sub=1)
    box("side_color", (0, -0.14, 0.36), (0.22, 0.05, 0.3), top=1.1)
    box("side_color", (0, 0.2, 0.72), (0.42, 0.05, 0.72), rot=(0.12, 0, 0), top=0.9)
    for s in (1, -1):
        limb("gold", (0.345 * s, -0.09, 0.835), (0.34 * s, -0.14, 0.83), 0.112, n=8)
    cleaver_blade(-0.32, -0.25, 0.82, 0.8, -0.06)
    cleaver_blade(0.32, -0.25, 0.82, 0.8, 0.06, -1)


def helmet():
    """What only the elites wear: steel with a gold rim and the horns of something large."""
    ball("steel", (0, -0.09, 1.33), (0.185, 0.185, 0.15))
    cone("gold", (0, -0.09, 1.3), 0.195, 0.19, 0.045, n=10)
    cone("steel", (0, -0.09, 1.49), 0.05, 0, 0.13, n=6)
    path("bone", [(0.15, -0.09, 1.36), (0.3, -0.09, 1.42), (0.31, -0.11, 1.6)], 0.055, 0.0, n=6, mir=True)


@model(1.62 * K)
def gorrakai_drummer():
    orc("hide", "brown", (0.29, -0.3, 1.0), (-0.32, -0.26, 1.1))
    cone("side_color", (0, 0.0, 1.1), 0.29, 0.2, 0.12, n=9)
    # A painted band round a bald head.
    cone("side_color", (0, -0.105, 1.355), 0.165, 0.14, 0.07, n=10)
    drum((0, -0.31, 0.74), 0.23, 0.3, 0.2)
    path("bark", [(0.2, -0.25, 0.85), (0.24, 0.0, 1.13), (-0.2, 0.12, 1.0)], 0.028, n=5)
    drumstick((0.29, -0.3, 1.0), (0.12, -0.38, 1.08))
    drumstick((-0.32, -0.26, 1.1), (-0.27, -0.38, 1.36))
    banner(1.6, 0.27)


def banner(top, w):
    """A standard on the back, seen from both sides and from above as it leans."""
    limb("wood", (0, 0.17, 0.5), (0, 0.24, top), 0.028, n=5)
    limb("wood", (-w * 0.65, 0.235, top - 0.05), (w * 0.65, 0.235, top - 0.05), 0.022, n=5)
    box("side_color", (0, 0.275, top - 0.32), (w, 0.03, 0.52), rot=(0.12, 0, 0))


@model(1.8 * ELITE)
def gorrakai_elite_drummer():
    orc("dark", "dark", (0.3, -0.3, 1.02), (-0.33, -0.26, 1.12))
    pauldrons("side_color", 0.25, 0.15)
    cone("side_color", (0, 0.0, 1.1), 0.29, 0.2, 0.12, n=9)
    helmet()
    drum((0, -0.31, 0.74), 0.235, 0.31, 0.2, "gold", True)
    # A small drum at each hip, and rims of gold.
    for s in (1, -1):
        limb("red", (0.31 * s, -0.1, 0.52), (0.33 * s, -0.12, 0.7), 0.1, 0.12, n=8)
        limb("gold", (0.328 * s, -0.118, 0.68), (0.331 * s, -0.121, 0.71), 0.13, n=8)
        limb("bone", (0.331 * s, -0.121, 0.71), (0.333 * s, -0.123, 0.725), 0.11, n=8)
    drumstick((0.3, -0.3, 1.02), (0.12, -0.38, 1.1))
    drumstick((-0.33, -0.26, 1.12), (-0.28, -0.38, 1.38))
    banner(1.8, 0.42)
    path("bone", [(0.0, 0.24, 1.72), (0.2, 0.24, 1.76), (0.27, 0.24, 1.94)], 0.045, 0.0, n=5, mir=True)
    ball("bone", (0, 0.23, 1.8), (0.09, 0.08, 0.09), sub=1)


# --- Bits every orc building has.
def skull(x, y, z, k=1.0, horns=True):
    """The skull of a beast, looking to the front."""
    ball("bone", (x, y, z), (0.2 * k, 0.17 * k, 0.19 * k), sub=1)
    box("bone", (x, y - 0.13 * k, z - 0.17 * k), (0.2 * k, 0.2 * k, 0.24 * k), top=1.25)
    for s in (1, -1):
        ball("black", (x + 0.085 * k * s, y - 0.15 * k, z + 0.01), 0.055 * k, sub=1)
        if horns:
            path("bone", [(x + 0.14 * k * s, y, z + 0.08 * k), (x + 0.4 * k * s, y, z + 0.14 * k), (x + 0.5 * k * s, y - 0.03, z + 0.42 * k)], 0.075 * k, 0.0, n=6)


def tusk(a, b, c, r=0.13):
    path("bone", [a, b, c], r, 0.02, n=6)


def stakes(points, h=1.2, r=0.1, lean=0.0):
    """Sharpened logs, one at each point, leaning out by `lean`."""
    for i, (x, y) in enumerate(points):
        d = max(0.01, (x * x + y * y) ** 0.5)
        k = h * (0.92 + 0.09 * (i * 7 % 3))
        tx, ty = x + lean * x / d, y + lean * y / d
        limb("wood" if i % 3 else "bark", (x, y, 0), (tx, ty, k), r, r * 0.92, n=6)
        limb("woodlight", (tx, ty, k), (tx + lean * 0.2 * x / d, ty + lean * 0.2 * y / d, k + r * 2.2), r * 0.92, 0, n=6)


# --- Buildings
@model(None)
def gorrakai_hq():
    """The chief's keep: a square log tower behind a palisade, with the largest skull they ever took."""
    disc("bark", (0, 0, 0.06), 1.9, 0.12, 10)
    wall = [(1.68 * C(t), 1.68 * SN(t)) for t in (-PI / 2 + 0.52 + i * (2 * PI - 1.04) / 21 for i in range(22))]
    stakes(wall, 0.95, 0.11, 0.06)
    # The keep.
    box("stonedark", (0, 0.25, 0.4), (2.15, 1.95, 0.7), top=0.95)
    box("bark", (0, 0.25, 1.35), (1.85, 1.65, 1.3), top=0.96)
    for s in (1, -1):
        for y in (-0.6, 1.1):
            limb("wood", (0.95 * s, y, 0.1), (0.9 * s, y * 0.97, 2.15), 0.12, 0.1)
        limb("wood", (-1.05, 0.25 + 0.87 * s, 1.95), (1.05, 0.25 + 0.87 * s, 1.95), 0.09)
        for z in (1.0, 1.45):
            limb("wood", (0.94 * s, -0.55, z), (0.93 * s, 1.05, z), 0.06, n=5)
    # The roof, hides over its corners.
    cone("side_color", (0, 0.25, 2.5), 1.62, 0.62, 0.95, rot=(0, 0, PI / 4), n=4)
    for s in (1, -1):
        for f, y0 in ((-1, 0.25), (1, 0.25)):
            limb("bark", (1.2 * s, y0 + 1.2 * f, 1.98), (0.42 * s, y0 + 0.42 * f, 3.02), 0.075, 0.06)
    for m, turned, corners in (("hide", False, ((-0.92, 2.1), (-0.3, 2.14), (-0.24, 2.58), (-0.68, 2.52))),
                               ("hidedark", False, ((0.34, 2.36), (0.72, 2.32), (0.6, 2.7), (0.3, 2.72))),
                               ("hide", True, ((0.3, 2.14), (1.0, 2.1), (0.8, 2.6), (0.32, 2.62)))):
        out = [(a, 0.25 + 1.195 - 0.744 * (z - 2.025), z) for a, z in corners]  # Just above the slope.
        sheet(m, *[(o - 0.25, a, z) if turned else (a, 0.5 - o, z) for a, o, z in out])
    # The lookout on top, with a small roof of its own.
    box("bark", (0, 0.25, 3.05), (1.05, 1.05, 0.12))
    for s in (1, -1):
        for f in (1, -1):
            limb("wood", (0.44 * s, 0.25 + 0.44 * f, 3.0), (0.44 * s, 0.25 + 0.44 * f, 3.75), 0.055)
        box("wood", (0.48 * s, 0.25, 3.26), (0.06, 0.95, 0.28))
    box("wood", (0, -0.23, 3.26), (0.95, 0.06, 0.28))
    cone("side_color", (0, 0.25, 3.95), 0.85, 0.06, 0.55, rot=(0, 0, PI / 4), n=4)
    limb("bone", (0, 0.25, 4.1), (0, 0.25, 4.5), 0.06, 0.0, n=5)
    # The door under the skull, between tusks.
    box("black", (0, -0.68, 0.6), (0.72, 0.12, 1.15))
    for s in (1, -1):
        limb("wood", (0.42 * s, -0.76, 0.05), (0.38 * s, -0.75, 1.25), 0.09)
        tusk((0.62 * s, -1.45, 0.05), (1.0 * s, -1.35, 0.95), (0.62 * s, -1.25, 1.75), 0.15)
        limb("bark", (0.62 * s, -1.05, 0), (0.62 * s, -1.05, 1.0), 0.05)
        flames(0.62 * s, -1.05, 0.98, 0.32)
    skull(0, -0.9, 1.52, 1.6)
    box("woodlight", (0, -1.2, 0.14), (0.75, 1.0, 0.06))


@model(None)
def gorrakai_hide_tent():
    """A cone of hides on poles that stick out at the top, and a smaller one leaning on it."""
    disc("bark", (0, 0, 0.05), 1.42, 0.1, 9)
    tipi(0.22, 0.3, 1.02, 2.25, 9)
    tipi(-0.78, -0.35, 0.58, 1.25, 7)
    # Its door flap, held open.
    sheet("black", (0.0, -0.72, 0.1), (0.56, -0.7, 0.1), (0.3, -0.37, 1.0))
    sheet("hidedark", (0.56, -0.72, 0.1), (0.92, -0.86, 0.14), (0.32, -0.4, 1.05))
    skull(0.27, -0.42, 1.22, 0.6)
    # A hide drying on a frame, a fire and somewhere to sit.
    for x in (0.72, 1.26):
        limb("wood", (x, -0.78 + (x - 0.72) * 0.55, 0), (x, -0.72 + (x - 0.72) * 0.55, 0.95), 0.035, n=5)
    limb("wood", (0.66, -0.76, 0.9), (1.3, -0.42, 0.9), 0.03, n=5)
    sheet("cloth", (0.77, -0.74, 0.84), (1.2, -0.5, 0.86), (1.16, -0.54, 0.24), (0.98, -0.66, 0.14), (0.8, -0.75, 0.28))
    ring("stone", (0.05, -1.08, 0.12), 0.17, 0.055, n=7)
    flames(0.05, -1.08, 0.1, 0.36)
    limb("bark", (-0.55, -1.2, 0.15), (-0.15, -1.32, 0.15), 0.09, n=7)


def tipi(x, y, r, h, n):
    """Hides below, a wide band in the Side's colour above, and the ends of the poles."""
    def wide(z):
        return r * (1 - z / (h * 1.12))

    def at(t, z):
        return x + wide(z) * C(t), y + wide(z) * SN(t), z

    for i in range(n):
        a, b = i * 2 * PI / n, (i + 1) * 2 * PI / n
        for m, low, high in (("hide" if i % 3 else "hidedark", 0.05, 0.42), ("hidedark" if i % 2 else "hide", 0.78, 1.0)):
            sheet(m, at(a, h * low), at(b, h * low), at(b, h * high), at(a, h * high))
        limb("wood", at(a, 0.02), (x - 0.2 * r * C(a), y - 0.2 * r * SN(a), h * 1.24), 0.032, 0.026, n=4)
    # One piece, as gaps between sheets show as dark specks in the game. A cone's first corner is at PI / 2.
    cone("side_color", (x, y, h * 0.6), wide(h * 0.4) * 1.04, wide(h * 0.8) * 1.05, h * 0.4, rot=(0, 0, -PI / 2), n=n)


@model(None)
def gorrakai_fighting_ring():
    """A stone ring of sand with a rope round it, and a painted circle to be thrown out of."""
    disc("bark", (0, 0, 0.06), 1.9, 0.12, 12)
    disc("stonedark", (0, -0.1, 0.22), 1.62, 0.26, 12)
    disc("cloth", (0, -0.1, 0.355), 1.42, 0.05, 12)
    ring("side_color", (0, -0.1, 0.375), 0.98, 0.075, n=16)
    box("side_color", (0, -0.1, 0.385), (0.7, 0.14, 0.03), rot=(0, 0, PI / 4))
    box("side_color", (0, -0.1, 0.386), (0.7, 0.14, 0.03), rot=(0, 0, -PI / 4))
    posts = [(1.5 * C(t), -0.1 + 1.5 * SN(t)) for t in (PI / 8 + i * PI / 4 for i in range(8))]
    for i, (x, y) in enumerate(posts):
        tall = i in (1, 2)
        limb("wood", (x, y, 0.1), (x, y, 1.05), 0.085, 0.075)
        limb("woodlight", (x, y, 1.05), (x, y, 1.22), 0.075, 0, n=6) if not tall else None
        nx, ny = posts[(i + 1) % 8]
        if i != 5:  # The way in.
            for z in (0.68, 0.96):
                path("bone", [(x, y, z), ((x + nx) / 2, (y + ny) / 2, z - 0.07), (nx, ny, z)], 0.026, n=4)
    for s in (1, -1):
        skull(0.575 * s, -1.5, 1.2, 0.72, False)
        # Banners that lean out over the ring.
        limb("wood", (1.42 * s, 0.9, 0.1), (1.46 * s, 1.0, 2.35), 0.065)
        limb("wood", (1.0 * s, 0.98, 2.2), (1.78 * s, 1.0, 2.2), 0.04, n=5)
        box("side_color", (1.4 * s, 0.86, 1.72), (0.56, 0.04, 0.98), rot=(-0.24, 0, 0))
    for i in range(2):
        box("wood", (0, -1.68 - i * 0.12, 0.17 - i * 0.05), (0.8, 0.22, 0.14))
    # The gong that starts a bout, under two great tusks.
    for s in (1, -1):
        tusk((0.62 * s, 1.5, 0.1), (0.95 * s, 1.48, 1.2), (0.28 * s, 1.42, 2.2), 0.15)
    limb("wood", (-0.75, 1.45, 1.75), (0.75, 1.45, 1.75), 0.07)
    limb("gold", (0, 1.30, 1.27), (0, 1.35, 1.23), 0.46, n=12)
    limb("red", (0, 1.28, 1.286), (0, 1.33, 1.246), 0.2, n=10)
    # Two cleavers, stuck in the sand by those who lost.
    cleaver_blade(-0.62, 0.28, 0.98, -0.85, 0.25)
    cleaver_blade(0.55, 0.5, 0.95, -0.75, -0.35)


@model(None)
def gorrakai_forge():
    """An open smithy round a furnace shaped like a beast that breathes fire."""
    disc("bark", (0, 0, 0.06), 1.9, 0.12, 10)
    # The furnace: a head of stone with the fire in its mouth.
    fx, fy = -0.75, 0.35
    box("stonedark", (fx, fy + 0.15, 0.75), (1.5, 1.5, 1.35), top=0.82)
    box("stone", (fx, fy - 0.7, 1.12), (1.12, 0.5, 0.4), top=0.8)
    for s in (1, -1):
        box("stone", (fx + 0.5 * s, fy - 0.68, 0.48), (0.24, 0.5, 0.86), top=0.9)
        cone("bone", (fx + 0.27 * s, fy - 0.92, 0.42), 0.09, 0.0, 0.5, n=5)
        ball("glow_amber", (fx + 0.27 * s, fy - 0.92, 1.18), (0.1, 0.05, 0.07), sub=1)
        path("bone", [(fx + 0.5 * s, fy - 0.4, 1.32), (fx + 0.95 * s, fy - 0.5, 1.5), (fx + 1.02 * s, fy - 0.72, 2.0)], 0.15, 0.0, n=6)
    box("black", (fx, fy - 0.66, 0.5), (0.8, 0.3, 0.8))
    flames(fx, fy - 0.78, 0.12, 0.72)
    cone("stonedark", (fx, fy + 0.3, 2.1), 0.52, 0.34, 1.5, n=7)
    for z, r in ((1.72, 0.49), (2.72, 0.4)):
        cone("rust", (fx, fy + 0.3, z), r, r, 0.12, n=7)
    cone("black", (fx, fy + 0.3, 2.86), 0.27, 0.27, 0.05, n=7)
    cone("glow_red", (fx, fy + 0.3, 2.89), 0.17, 0.17, 0.03, n=7)
    # An awning over the smiths.
    for x, y, h in ((0.25, 1.35, 2.15), (1.55, 1.05, 1.92), (0.3, -0.05, 1.7), (1.62, -0.2, 1.6)):
        limb("wood", (x, y, 0.05), (x, y, h), 0.07)
    box("side_color", (0.93, 0.55, 1.92), (1.6, 1.75, 0.07), rot=(0.3, 0.06, -0.1))
    box("hide", (0.62, 0.25, 1.9), (0.5, 0.62, 0.05), rot=(0.3, 0.06, 0.15))
    box("hidedark", (1.32, 0.98, 2.11), (0.46, 0.5, 0.05), rot=(0.3, 0.06, -0.3))
    # The anvil, metal still glowing, and a trough.
    cone("bark", (0.75, -0.75, 0.3), 0.27, 0.23, 0.44, n=8)
    box("dark", (0.75, -0.75, 0.6), (0.62, 0.27, 0.17), top=1.1)
    cone("dark", (1.12, -0.75, 0.64), 0.1, 0, 0.3, rot=(0, PI / 2, 0), n=5)
    box("glow_amber", (0.68, -0.75, 0.71), (0.36, 0.08, 0.04))
    limb("wood", (0.95, -1.0, 0.45), (0.72, -0.78, 0.82), 0.03, n=5)
    box("stone", (0.68, -0.76, 0.83), (0.24, 0.15, 0.15), rot=(0, 0.3, 0.6))
    box("wood", (1.38, -0.25, 0.3), (0.42, 0.8, 0.34))
    box("dark", (1.38, -0.25, 0.46), (0.32, 0.7, 0.04))
    # Bars, stacked, and ore to melt.
    for i, (x, z, r) in enumerate(((-0.1, 0.2, 0.1), (0.12, 0.2, 0.0), (0.01, 0.33, 0.06))):
        box("steel", (x, -1.35, z), (0.17, 0.5, 0.12), rot=(0, 0, r), top=0.8)
    for x, y, r, m in ((-1.35, -0.85, 0.24, "ore"), (-1.05, -1.1, 0.2, "stonedark"), (-1.5, -0.55, 0.17, "ore"), (-1.2, -0.85, 0.2, "ore")):
        ball(m, (x, y, 0.1 + r * 0.7), (r, r, r * 0.85), rot=(x, y, r), sub=1)
    ball("hide", (-0.75, 1.42, 0.62), (0.42, 0.34, 0.36), sub=1)


@model(None)
def gorrakai_boulder_tower():
    """Four logs lashed together under a stone thrower, which turns. The thrower is all that lies above 1.72."""
    disc("bark", (0, 0, 0.05), 0.94, 0.1, 9)
    for sx in (1, -1):
        for sy in (1, -1):
            limb("wood", (0.72 * sx, 0.7 * sy, 0), (0.42 * sx, 0.42 * sy, 1.46), 0.115, 0.08)
        limb("bark", (0.67 * sx, -0.62, 0.35), (0.52 * sx, 0.5, 1.2), 0.055, n=5)
        limb("bark", (0.67 * sx, 0.62, 0.35), (0.52 * sx, -0.5, 1.2), 0.055, n=5)
    limb("bark", (-0.68, -0.64, 0.35), (0.53, -0.5, 1.2), 0.055, n=5)
    limb("bark", (0.68, -0.64, 0.35), (-0.53, -0.5, 1.2), 0.055, n=5)
    cone("bark", (0, 0, 1.5), 0.86, 0.86, 0.14, rot=(0, 0, PI / 8), n=8)
    for i in range(8):  # A skirt of hides, every other one painted.
        a, b = PI / 8 + i * PI / 4, PI / 8 + (i + 1) * PI / 4
        r, low = 0.9, 0.98 if i % 2 else 1.08
        sheet("side_color" if i % 2 else "hide", (r * C(a), r * SN(a), 1.58), (r * C(b), r * SN(b), 1.58), (0.93 * r * C(b), 0.93 * r * SN(b), low), (0.93 * r * C((a + b) / 2), 0.93 * r * SN((a + b) / 2), low - 0.1), (0.93 * r * C(a), 0.93 * r * SN(a), low))
    ring("side_color", (0, 0, 1.58), 0.86, 0.07, (0, 0, PI / 8), 8)
    skull(0, -0.81, 1.26, 0.62)
    for x, y, r, m in ((0.52, -0.62, 0.2, "stonelight"), (0.24, -0.76, 0.15, "stone"), (-0.6, -0.6, 0.18, "stone")):
        ball(m, (x, y, 0.1 + r * 0.7), r, rot=(x, y, r), sub=1)
    # The thrower: a frame, an arm drawn back and the boulder in its cup. It throws to the front.
    cone("dark", (0, 0, 1.79), 0.3, 0.26, 0.12, n=8)
    box("wood", (0, 0, 1.92), (0.78, 0.86, 0.12))
    for s in (1, -1):
        limb("wood", (0.33 * s, 0.32, 1.95), (0.3 * s, -0.16, 2.62), 0.06, n=5)
        limb("wood", (0.33 * s, -0.4, 1.95), (0.3 * s, -0.14, 2.62), 0.06, n=5)
        path("bone", [(0.34 * s, -0.4, 1.95), (0.5 * s, -0.66, 2.05), (0.46 * s, -0.74, 2.4)], 0.07, 0.0, n=5)
    limb("bark", (-0.42, -0.15, 2.6), (0.42, -0.15, 2.6), 0.075)
    limb("woodlight", (0, -0.3, 2.62), (0, 0.55, 2.32), 0.065, 0.055)
    cone("side_color", (0, 0.6, 2.34), 0.17, 0.32, 0.17, n=8)
    ball("stonelight", (0, 0.6, 2.54), 0.25, rot=(0.4, 0.2, 0), sub=1)
    ball("stonedark", (0, -0.36, 2.55), (0.16, 0.13, 0.2), sub=1)


def station(turn=1):
    """What the Stations share: a yard with a lean-to of hides on two tusks."""
    disc("bark", (0, 0, 0.06), 1.42, 0.12, 9)
    for s in (1, -1):
        x = -0.42 * turn + 0.72 * s
        limb("wood", (x, 1.05, 0.05), (x, 1.05, 1.15), 0.08)
        path("bone", [(x, -0.02, 0.05), (x + 0.16 * s, -0.12, 0.85), (x - 0.04 * s, 0.1, 1.72)], 0.12, 0.05, n=6)
    limb("wood", (-0.42 * turn - 0.85, 0.05, 1.55), (-0.42 * turn + 0.85, 0.05, 1.55), 0.07)
    box("side_color", (-0.42 * turn, 0.55, 1.4), (1.62, 1.18, 0.07), rot=(-0.33, 0, 0.02))
    box("hide", (-0.75 * turn, 0.4, 1.5), (0.5, 0.6, 0.05), rot=(-0.33, 0, 0.2))
    box("hidedark", (-0.1 * turn, 0.8, 1.36), (0.44, 0.44, 0.05), rot=(-0.33, 0, -0.2))
    box("hidedark", (-0.42 * turn, 1.06, 0.6), (1.4, 0.05, 1.0))
    skull(-0.42 * turn, -0.02, 1.62, 0.55)


@model(None)
def gorrakai_wood_station():
    station()
    # A stump with an axe in it, large enough for two to swing.
    cone("bark", (0.62, -0.68, 0.33), 0.4, 0.33, 0.46, n=9)
    cone("woodlight", (0.62, -0.68, 0.565), 0.3, 0.3, 0.03, n=9)
    limb("wood", (0.72, -0.68, 0.72), (1.12, -0.6, 1.4), 0.045, n=5)
    box("grey", (0.64, -0.7, 0.74), (0.34, 0.09, 0.32), rot=(0, 0.55, 0), top=0.55)
    # Whole trunks, not planks.
    for y, z, x in ((0.3, 0.32, 0.0), (0.72, 0.32, 0.03), (0.51, 0.67, -0.02)):
        limb("wood", (0.52 + x, y, z), (1.22 + x, y + 0.02, z), 0.2, 0.19, n=8)
        limb("woodlight", (0.5 + x, y, z), (0.53 + x, y, z), 0.16, n=8)
        limb("woodlight", (1.21 + x, y + 0.02, z), (1.24 + x, y + 0.02, z), 0.155, n=8)
    limb("wood", (-1.0, -0.62, 0.26), (0.02, -0.95, 0.26), 0.17, 0.15, n=8)
    limb("woodlight", (0.01, -0.947, 0.26), (0.04, -0.957, 0.26), 0.125, n=8)
    limb("wood", (-0.55, -0.76, 0.3), (-0.45, -0.55, 0.62), 0.06, 0.03, n=5)
    for x, y, r in ((0.25, -1.1, 0.4), (0.98, -0.95, -0.5), (0.2, -0.55, 1.0)):
        box("woodlight", (x, y, 0.15), (0.3, 0.12, 0.06), rot=(0, 0, r))


@model(None)
def gorrakai_ore_station():
    station()
    # A boulder split open, its ore showing, and the hammer that did it.
    ball("stonedark", (0.78, 0.35, 0.5), (0.52, 0.5, 0.62), rot=(0.2, 0.3, 0.5), sub=1)
    ball("stone", (0.98, 0.62, 0.34), (0.35, 0.36, 0.42), rot=(0.7, 0.1, 0), sub=1)
    for x, y, z, r in ((0.6, -0.02, 0.62, 0.17), (0.84, -0.04, 0.4, 0.2), (0.66, 0.1, 0.95, 0.15), (0.98, 0.1, 0.78, 0.16)):
        ball("ore", (x, y, z), r, rot=(x, y, z), sub=1)
    limb("wood", (-0.1, -0.55, 0.12), (0.38, -0.28, 1.05), 0.045, n=5)
    box("stonelight", (0.38, -0.27, 1.06), (0.5, 0.25, 0.27), rot=(0.1, 0.35, 0.4))
    # A sledge to drag it home.
    for y in (-1.0, -0.55):
        path("wood", [(1.18, y, 0.17), (0.3, y, 0.17), (0.12, y, 0.4)], 0.045, n=5)
    box("hide", (0.75, -0.78, 0.26), (0.8, 0.6, 0.07))
    for x, y, z, r, m in ((0.55, -0.88, 0.42, 0.18, "ore"), (0.9, -0.8, 0.43, 0.2, "ore"), (0.7, -0.62, 0.42, 0.17, "stone"), (0.74, -0.8, 0.65, 0.16, "ore")):
        ball(m, (x, y, z), (r, r, r * 0.85), rot=(x, y, r), sub=1)
    for x, y, r, m in ((-0.72, -0.62, 0.22, "ore"), (-1.02, -0.4, 0.17, "stone"), (-0.48, -0.88, 0.16, "stonedark")):
        ball(m, (x, y, 0.1 + r * 0.6), (r, r, r * 0.8), rot=(x, y, 0), sub=1)


# --- What Skarn's Sound the Moot leaves where he stood. No Side owns it, so it has no colour of one.
@model(None)
def gorrakai_moot_horn():
    """A horn as long as an orc is high, across a rest of crossed logs, its mouth to the sky."""
    for x in (-0.32, 0.22):
        for s in (1, -1):
            limb("wood", (x, 0.34 * s, 0), (x, -0.13 * s, 0.86 if x > 0 else 0.7), 0.05, 0.042)
    curve = [(-0.86, 0, 0.98), (-0.6, 0, 0.74), (-0.28, 0, 0.68), (0.1, 0, 0.76), (0.42, 0, 1.0), (0.62, 0, 1.34)]
    path("bone", curve, 0.05, 0.2, n=8)
    limb("bone", curve[-1], (0.7, 0, 1.52), 0.2, 0.25, n=9)
    limb("black", (0.7, 0, 1.522), (0.704, 0, 1.53), 0.2, n=9)
    ring("gold", (0.7, 0, 1.52), 0.235, 0.035, (0, 0.42, 0), 9)
    limb("gold", (-0.92, 0, 1.04), curve[0], 0.065, 0.055, n=6)
    for (a, b), r in (((1, 2), 0.13), ((3, 4), 0.19)):
        p, q = curve[a], curve[b]
        limb("red", [p[i] * 0.65 + q[i] * 0.35 for i in range(3)], [p[i] * 0.4 + q[i] * 0.6 for i in range(3)], r, r * 1.06, n=8)
    for x, z in ((-0.42, 0.62), (0.3, 0.8)):
        for s in (1, -1):
            limb("cloth", (x, 0.1 * s, z), (x, 0.17 * s, z - 0.2), 0.014, n=3)
            cone("red", (x, 0.18 * s, z - 0.3), 0.0, 0.05, 0.22, n=4)
    for x, y, r in ((-0.5, -0.3, 0.13), (-0.12, 0.42, 0.11), (0.45, -0.28, 0.12), (0.42, 0.36, 0.14), (-0.02, -0.42, 0.1)):
        ball("stone" if r > 0.12 else "stonedark", (x, y, r * 0.6), (r, r * 0.9, r * 0.8), rot=(0, 0, x * 9), sub=1)
