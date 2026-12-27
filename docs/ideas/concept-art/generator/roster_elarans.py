"""The Elarans' roster: everything build_models.py doesn't make for them. See rosters.py.

Their buildings are plaster between timbers on grey stone, under pointed roofs of dark slate, with
warm windows and violet crystal. The game's camera sees roofs and, at the start of a match, backs, so each has its
own shape on top: a hall with a wing and a tower, a small home with a garden, a drill hall with a shield on its roof,
a bottle kiln, a canopy over a pool, a crystal in a claw. The House comes in parts, as its upgrades replace its roof
and its chimney (HomeVisuals).
"""

import math

import build_models
from build_models import C, COLORS, GLOW, PI, SN, ball, box, circle, cone, limb, model, path, ring, shard
from roster_clankers import extrude, solid
from roster_colony import grounded
from roster_logistics import at

build_models.MODELS.clear()  # Those files keep their own models.

# These are final: build_models.py has muted its own already. The slate is grey enough not to be the Cyan Side's.
COLORS.update({
    "slate": "3f4856", "slatedark": "353d4a", "plaster": "b9ab8b", "beam": "5a3f29", "oak": "745338",
    "ashlar": "7f7d78", "ashlardark": "63625f", "ashlarlight": "989589", "sand": "8f8060", "iron": "3b3f45",
    "straw": "b0934f", "strawdark": "8a6f38", "linen": "a89c80", "leather": "5b4029", "mail": "7b838b",
    "robe": "6f6b7f", "robedark": "504d5e", "soot": "2f2c2d", "ingot": "9aa0a5", "ore": "7a5138", "page": "c4b994",
    "manadeep": "46328c", "hedge": "4c6138", "brick": "6e4637", "copper": "80543c",
})
# A lamp_ becomes a mesh of its own, which goes dark without power.
GLOW.update({"glow_window": "c9a463", "lamp_window": "c9a463", "lamp_fire": "d9691c", "glow_ember": "c2551a", "glow_mana": "6b48c4", "glow_manalight": "9a82d8"})


# --- Parts
def slates(x, y, z, length, d, rise, turn=0.0, over=0.14, n=5, ends=0.12, ridge="side_color", eaves="side_color"):
    """A pitched roof whose ridge lies along x before the turn, over walls `d` deep that end at z. Its courses overlap."""
    k = rise / (d / 2)
    low, foot = -(d / 2 + over), -over * k
    long = math.hypot(d / 2 + over, rise + over * k)
    up = ((d / 2 + over) / long, (rise + over * k) / long)  # Along the slope.
    out = (-up[1], up[0])
    half = length / 2 + ends
    with at(x, y, z, turn):
        for s in (1, -1):
            for i in range(n):
                a, b = i / n * long, min(long, (i + 1.12) / n * long)
                at_ = lambda t, h: ((low + up[0] * t + out[0] * h) * s, foot + up[1] * t + out[1] * h)  # noqa: E731
                m = eaves if i == 0 and eaves else "slatedark" if i % 2 else "slate"
                if i == 0 and eaves:  # Only the edge is painted.
                    edge = 0.13
                    extrude(eaves, [at_(-0.02, 0.0), at_(edge, 0.0), at_(edge, 0.1), at_(-0.02, 0.115)], -half - 0.01, half + 0.01)
                    a, m = edge - 0.01, "slate"
                extrude(m, [at_(a, 0.0), at_(b, 0.0), at_(b, 0.045), at_(a, 0.09)], -half, half)
            for e in (1, -1):  # The boards that close its ends.
                x0, x1 = sorted((half * e, (half - 0.07) * e))
                extrude("beam", [at_(0.02, -0.07), at_(long, -0.07), at_(long, 0.02), at_(0.02, 0.02)], x0, x1)
        top = foot + up[1] * long
        extrude(ridge, [(-0.12, top - 0.02), (-0.03, top + 0.11), (0.03, top + 0.11), (0.12, top - 0.02)], -half - 0.03, half + 0.03)


def gable(x, y, z, length, d, rise, turn=0.0):
    """The plaster under slates() of the same size, with a post and two struts in each end."""
    with at(x, y, z, turn):
        extrude("plaster", [(-d / 2, -0.02), (d / 2, -0.02), (0, rise)], -length / 2, length / 2)
        for s in (1, -1):
            e = (length / 2 + 0.02) * s
            box("beam", (e, 0, rise * 0.43), (0.08, 0.1, rise * 0.86))
            box("beam", (e, 0, 0.02), (0.1, d, 0.12))
            for t in (1, -1):
                limb("beam", (e, 0.02 * t, 0.06), (e, d * 0.25 * t, rise * 0.44), 0.045, n=4)


def framed(x, y, z, w, h, turn=0.0, bays=4, windows=(), doors=()):
    """Timbers on a wall that faces -y before the turn: posts, rails, a brace in every bay without a window."""
    with at(x, y, z, turn):
        for i in range(bays + 1):
            box("beam", (-w / 2 + i * w / bays, 0, h / 2), (0.1, 0.09, h))
        for dz in (0.05, h - 0.05):
            box("beam", (0, 0, dz), (w + 0.1, 0.1, 0.1))
        for i in range(bays):
            bx = -w / 2 + (i + 0.5) * w / bays
            if i in windows:
                window(bx, -0.02, h * 0.54, min(0.3, w / bays * 0.56), h * 0.42)
            elif i not in doors:
                s = 1 if i % 2 else -1
                limb("beam", (bx - w / bays * 0.42 * s, 0.0, 0.08), (bx + w / bays * 0.42 * s, 0.0, h - 0.08), 0.042, n=4)


def window(x, y, z, w=0.3, h=0.4, turn=0.0, light="glow_window"):
    with at(x, y, z, turn):
        box("beam", (0, 0, 0), (w + 0.12, 0.08, h + 0.12))
        box(light, (0, -0.035, 0), (w, 0.05, h))
        box("beam", (0, -0.06, 0), (0.03, 0.03, h))
        box("beam", (0, -0.06, 0.02), (w, 0.03, 0.03))
        box("oak", (0, -0.07, -h / 2 - 0.05), (w + 0.18, 0.12, 0.05))


def arch(x, y, z, w, h, turn=0.0, inside="oak"):
    """A pointed doorway of stone with a door of planks; `inside` is what fills it."""
    r = w / 2
    pointed = lambda g: [(-r - g, 0), (r + g, 0), (r + g, h * 0.62), (r * 0.55 + g * 0.8, h * 0.86 + g * 0.4), (0, h + g), (-r * 0.55 - g * 0.8, h * 0.86 + g * 0.4), (-r - g, h * 0.62)]  # noqa: E731
    with at(x, y, z, turn):
        solid("ashlarlight", *([(a, b, c) for a, c in pointed(0.13)] for b in (0.06, -0.12)))
        solid(inside, *([(a, b, c) for a, c in pointed(0.0)] for b in (0.0, -0.15)))
        if inside == "oak":
            box("beam", (0, -0.155, h * 0.45), (0.03, 0.03, h * 0.86))
            for dz in (0.24, 0.62):
                box("iron", (0, -0.155, h * dz), (w * 0.9, 0.03, 0.05))
            ball("iron", (0.08, -0.18, h * 0.42), 0.03, sub=1)


def quoins(x, y, z, h, turn=0.0, n=3):
    """Dressed stones up a corner."""
    for i in range(n):
        wide = 0.3 if i % 2 else 0.22
        box("ashlarlight", (x, y, z + (i + 0.5) * h / n), (wide, 0.52 - wide, h / n * 0.86), rot=(0, 0, turn))


def banner(x, y, top, w, h, turn=0.0):
    """Cloth in the Side's colour with two points, on a wall that faces -y before the turn."""
    with at(x, y, top, turn):
        limb("beam", (-w * 0.62, -0.05, 0), (w * 0.62, -0.05, 0), 0.03, n=5)
        solid("side_color", *([(-w / 2, b, 0), (w / 2, b, 0), (w / 2, b, -h), (0, b, -h * 0.8), (-w / 2, b, -h)] for b in (-0.03, -0.07)))
        shard("ashlarlight", (0, -0.075, -h * 0.4), w * 0.16, h * 0.34, n=4)


def dormer(x, y, z):
    """A window with a roof of its own in the left slope of a roof, which the camera sees at the start of a match."""
    box("plaster", (x, y, z + 0.22), (0.66, 0.52, 0.5))
    window(x - 0.33, y, z + 0.24, 0.26, 0.28, -PI / 2)
    gable(x + 0.05, y, z + 0.46, 0.78, 0.54, 0.3)
    slates(x + 0.05, y, z + 0.46, 0.78, 0.54, 0.3, over=0.07, n=2, ends=0.06, eaves=None, ridge="slatedark")


def pennant(x, y, z, h, way=0.5, size=0.5):
    limb("beam", (x, y, z), (x, y, z + h), 0.03, 0.02, n=5)
    ball("ashlarlight", (x, y, z + h), 0.045, sub=1)
    a, b = C(way), SN(way)
    p = [(0.02, z + h - 0.06), (size, z + h - 0.2), (0.02, z + h - 0.36)]
    solid("side_color", *([(x + a * q - b * t, y + b * q + a * t, r) for q, r in p] for t in (0.02, -0.02)))


def spire(x, y, z, r, h, n=10, courses=5, turn=0.0, edge=True, tip=0.03):
    """A pointed roof of slate in courses, with its edge in the Side's colour."""
    if edge:
        cone("side_color", (x, y, z + 0.03), r * 1.07, r * 1.03, 0.1, rot=(0, 0, turn), n=n)
    for i in range(courses):
        a, b = r + (tip - r) * i / courses, r + (tip - r) * (i + 1) / courses
        cone("slatedark" if i % 2 else "slate", (x, y, z + 0.06 + (i + 0.5) * h / courses), a * 1.03 + 0.01, b, h / courses + 0.02, rot=(0, 0, turn), n=n)


def chimney(x, y, z, top, w=0.36):
    box("ashlar", (x, y, (z + top) / 2), (w, w, top - z), top=0.92)
    box("ashlardark", (x, y, top - 0.02), (w * 1.22, w * 1.22, 0.12))
    for s in (1, -1):
        cone("ore", (x + w * 0.24 * s, y, top + 0.11), w * 0.2, w * 0.17, 0.18, n=7)
        cone("black", (x + w * 0.24 * s, y, top + 0.2), w * 0.13, w * 0.13, 0.02, n=7)


def crystals(x, y, z, k=1.0, turn=0.0, m=("glow_mana", "glow_manalight", "glow_mana")):
    """Three shards that grow from one place."""
    for i, (dx, dy, h, lean) in enumerate(((0, 0, 0.62, 0.06), (0.13, 0.05, 0.42, 0.42), (-0.11, 0.07, 0.36, -0.4))):
        with at(x, y, z, turn):
            shard(m[i], (dx * k, dy * k, h * k * 0.32), 0.09 * k, h * k, rot=(0.1, lean, 0))


def lantern(x, y, z, light="glow_window"):
    cone("iron", (x, y, z), 0.07, 0.07, 0.03, n=6)
    cone(light, (x, y, z + 0.08), 0.05, 0.055, 0.13, n=6)
    cone("iron", (x, y, z + 0.18), 0.085, 0.02, 0.08, n=6)


def barrel(x, y, z, r=0.14, h=0.34):
    for a, b, dz in ((0.84, 1, 0.25), (1, 0.84, 0.75)):
        cone("oak", (x, y, z + h * dz), r * a, r * b, h / 2, n=9)
    for dz in (0.2, 0.8):
        cone("iron", (x, y, z + h * dz), r * 0.99, r * 0.99, 0.03, n=9)


def shield(x, y, z, r, tilt, turn=0.0, painted=True):
    """A round shield that faces up before it is tilted round x."""
    with at(x, y, z, turn):
        up = (0, -SN(tilt), C(tilt))
        disc = lambda m, a, b, wide, n=14: limb(m, tuple(c * a for c in up), tuple(c * b for c in up), wide, n=n)  # noqa: E731
        disc("oak", 0.0, 0.05, r)
        disc("side_color" if painted else "beam", 0.045, 0.06, r * 0.88)
        disc("leather", 0.05, 0.066, r * 0.62)
        disc("mail", 0.06, 0.075, r * 0.42)
        disc("ashlarlight", 0.07, 0.12, r * 0.2, 8)


# --- Buildings
@model(None)
def elarans_hq():
    """A great hall with a wing to the side, and a round tower at its front corner."""
    box("ashlardark", (0, 0, 0.09), (3.92, 3.92, 0.18), top=0.98)
    box("ashlar", (0, 0, 0.25), (3.7, 3.7, 0.16), top=0.98)
    # The hall: stone below, plaster and timber above.
    hx, hw, hd = -0.53, 2.2, 3.2
    box("ashlar", (hx, 0, 0.72), (hw, hd, 0.84))
    for sx in (1, -1):
        for sy in (1, -1):
            quoins(hx + hw / 2 * sx, hd / 2 * sy, 0.32, 0.8)
    box("plaster", (hx, 0, 1.6), (hw + 0.1, hd + 0.1, 1.0))
    for i in range(7):  # The ends of the joists the upper floor stands on.
        for s in (1, -1):
            box("oak", (hx + (hw / 2 + 0.06) * s, -1.5 + i * 0.5, 1.09), (0.14, 0.12, 0.1))
    framed(hx, -hd / 2 - 0.06, 1.12, hw + 0.1, 0.98, 0, 4, windows=(0, 3))
    framed(hx, hd / 2 + 0.06, 1.12, hw + 0.1, 0.98, PI, 4, windows=(0, 3))
    framed(hx - hw / 2 - 0.06, 0, 1.12, hd + 0.1, 0.98, -PI / 2, 6, windows=(1, 3, 5))
    framed(hx + hw / 2 + 0.06, -0.75, 1.12, 1.6, 0.98, PI / 2, 3, windows=(1,))
    gable(hx, 0, 2.1, hd + 0.1, hw + 0.1, 1.45, PI / 2)
    slates(hx, 0, 2.1, hd + 0.1, hw + 0.1, 1.45, PI / 2, over=0.2, n=6, ends=0.2)
    for y in (-0.95, -0.1):
        dormer(hx - 0.7, y, 2.42)
    # Its back, which a match starts with, has two banners.
    for s in (1, -1):
        banner(hx + 0.27 * s, hd / 2 + 0.13, 1.98, 0.36, 0.86, PI)
    window(hx, hd / 2 + 0.1, 2.72, 0.3, 0.42, PI)
    window(hx, -hd / 2 - 0.1, 2.72, 0.3, 0.42)
    for s in (1, -1):
        window(hx + 0.6 * s, hd / 2 + 0.02, 0.72, 0.24, 0.3, PI)
    for y in (-1.0, 0.0, 1.0):
        window(hx - hw / 2 - 0.02, y, 0.72, 0.24, 0.3, -PI / 2)
    # The gate.
    arch(hx, -hd / 2 - 0.02, 0.32, 0.74, 1.0)
    banner(hx, -hd / 2 - 0.13, 2.04, 0.44, 0.7)
    for i in range(2):
        box("ashlarlight", (hx, -1.78 - i * 0.07, 0.26 - i * 0.1), (1.3, 0.2, 0.1))
    for s in (1, -1):
        limb("iron", (hx + 0.62 * s, -1.62, 1.0), (hx + 0.62 * s, -1.78, 1.0), 0.02, n=4)
        lantern(hx + 0.62 * s, -1.78, 0.8)
    # The wing, whose end shows from behind.
    wy, wd = 0.78, 1.46
    box("ashlar", (1.1, wy, 0.7), (1.3, wd, 0.8))
    box("plaster", (1.1, wy, 1.4), (1.36, wd + 0.06, 0.64))
    framed(1.8, wy, 1.08, wd + 0.06, 0.66, PI / 2, 4, windows=(1, 2))
    framed(1.12, wy + wd / 2 + 0.04, 1.08, 1.26, 0.66, PI, 3, windows=(1,))
    for y in (-0.36, 0.36):
        window(1.76, wy + y, 0.7, 0.22, 0.28, PI / 2)
    quoins(1.74, wy + wd / 2, 0.32, 0.76)
    gable(0.62, wy, 1.72, 2.36, wd + 0.06, 0.98)
    slates(0.6, wy, 1.72, 2.32, wd + 0.06, 0.98, over=0.16, n=4)
    # The tower.
    tx, ty = 1.08, -0.98
    cone("ashlardark", (tx, ty, 0.52), 0.8, 0.74, 0.44, n=12)
    cone("ashlar", (tx, ty, 1.7), 0.72, 0.6, 2.0, n=12)
    for z, r in ((1.35, 0.69), (2.0, 0.65)):
        cone("ashlarlight", (tx, ty, z), r + 0.02, r + 0.01, 0.08, n=12)
    for px, py, t in circle(12, 0.68, 0.13):
        box("ashlardark", (tx + px, ty + py, 2.62), (0.16, 0.12, 0.2), rot=(0, 0, t))
    cone("plaster", (tx, ty, 2.98), 0.72, 0.72, 0.56, n=12)
    for px, py, t in circle(6, 0.71, PI / 12):
        box("beam", (tx + px, ty + py, 2.98), (0.08, 0.1, 0.6), rot=(0, 0, t))
        window(tx + 0.72 * C(t + PI / 6), ty + 0.72 * SN(t + PI / 6), 3.0, 0.2, 0.3, t + PI / 6 + PI / 2)
    for z in (2.72, 3.24):
        cone("beam", (tx, ty, z), 0.75, 0.75, 0.08, n=12)
    spire(tx, ty, 3.26, 0.84, 1.2, n=12, courses=6)
    pennant(tx, ty, 4.38, 0.44, 0.5, 0.5)
    window(tx + 0.66, ty - 0.1, 1.68, 0.14, 0.34, PI / 2)
    window(tx, ty - 0.69, 1.68, 0.14, 0.34)
    # Its hearth, on the side away from the wing.
    chimney(-1.11, 0.85, 2.2, 3.72, 0.4)
    for bx, by in ((1.72, -0.12), (0.72, -1.74)):
        barrel(bx, by, 0.32, 0.13, 0.32)


# The House. Its walls end at 1.24, where its own roof or an upper floor begins (elarans_house_upper_floor).
HOUSE = {"w": 1.9, "d": 2.2, "top": 1.24}


@model(None)
def elarans_house():
    """The walls and the garden of a home for four. What an upgrade adds stands on its walls and at their right."""
    w, d, top = HOUSE["w"], HOUSE["d"], HOUSE["top"]
    box("ashlardark", (0, 0, 0.06), (2.86, 2.86, 0.12), top=0.98)
    box("ashlar", (0, 0, 0.17), (w + 0.36, d + 0.3, 0.12), top=0.97)
    box("plaster", (0, 0, (0.2 + top) / 2), (w, d, top - 0.2))
    box("ashlar", (0, 0, 0.32), (w + 0.08, d + 0.08, 0.2))
    framed(0, -d / 2 - 0.02, 0.4, w, 0.82, 0, 4, windows=(3,), doors=(0, 1))
    framed(0, d / 2 + 0.02, 0.4, w, 0.82, PI, 4, windows=(1, 2))
    framed(-w / 2 - 0.02, 0, 0.4, d, 0.82, -PI / 2, 4, windows=(1,))
    framed(w / 2 + 0.02, 0, 0.4, d, 0.82, PI / 2, 4, windows=(0,))
    # The door, its step and its lantern.
    arch(-0.47, -d / 2 - 0.02, 0.2, 0.42, 0.82)
    box("ashlarlight", (-0.47, -1.3, 0.17), (0.66, 0.26, 0.1))
    lantern(-0.1, -1.24, 0.82)
    # A bench, a barrel for the rain, and boxes with herbs under the windows.
    box("oak", (0.45, -1.3, 0.34), (0.62, 0.18, 0.05))
    for s in (1, -1):
        box("beam", (0.45 + 0.24 * s, -1.3, 0.22), (0.06, 0.16, 0.2))
    barrel(-1.12, -1.16, 0.12, 0.14, 0.38)
    # The garden behind: beds in rows, and washing on a line, one cloth of it in the Side's colour.
    for i in range(3):
        box("beam", (-0.78 + i * 0.44, 1.32, 0.14), (0.38, 0.2, 0.08))
        for j in range(3):
            ball("hedge", (-0.9 + i * 0.44 + j * 0.12, 1.32, 0.21), 0.065, sub=1)
    for y in (-0.72, 1.12):
        limb("beam", (-1.24, y, 0.1), (-1.24, y, 0.98), 0.035, n=5)
        limb("beam", (-1.38, y, 0.93), (-1.1, y, 0.93), 0.022, n=4)
    limb("linen", (-1.24, -0.72, 0.93), (-1.24, 1.12, 0.93), 0.01, n=3)
    for y, size, m in ((-0.38, 0.36, "linen"), (0.1, 0.42, "side_color"), (0.62, 0.4, "linen")):
        box(m, (-1.24, y, 0.93 - size / 2), (0.025, size, size))


@model(None)
@grounded
def elarans_house_roof():
    w, d, top = HOUSE["w"], HOUSE["d"], HOUSE["top"]
    gable(0, 0, top, d + 0.06, w + 0.06, 1.1, PI / 2)
    slates(0, 0, top, d + 0.06, w + 0.06, 1.1, PI / 2, over=0.18, n=5, ends=0.18)
    window(0, d / 2 + 0.06, top + 0.42, 0.24, 0.3, PI)
    window(0, -d / 2 - 0.06, top + 0.42, 0.24, 0.3)
    dormer(-0.56, -0.4, top + 0.3)


@model(None)
@grounded
def elarans_house_chimney():
    chimney(0.55, 0.62, 1.5, 2.62, 0.34)


def warm(x, y, z, w, h, turn=0.0):
    window(x, y, z, w, h, turn, "lamp_window")


@model(None)
@grounded
def elarans_house_upper_floor():
    """A second storey, wider than the walls of a House it stands on, and its roof."""
    w, d, low, h = 2.12, 2.42, HOUSE["top"], 0.92
    for i in range(6):
        for s in (1, -1):
            box("oak", ((w / 2 - 0.02) * s, -1.1 + i * 0.44, low + 0.05), (0.16, 0.12, 0.1))
    box("beam", (0, 0, low + 0.06), (w - 0.02, d - 0.02, 0.12))
    box("plaster", (0, 0, low + 0.1 + h / 2), (w - 0.06, d - 0.06, h))
    top = low + 0.1 + h
    framed(0, -d / 2 + 0.01, low + 0.1, w - 0.06, h, 0, 4)
    framed(0, d / 2 - 0.01, low + 0.1, w - 0.06, h, PI, 4)
    for s in (1, -1):
        framed((w / 2 - 0.01) * s, 0, low + 0.1, d - 0.06, h, PI / 2 * s, 5)
        for y in (-0.47, 0.47):
            warm((w / 2 + 0.02) * s, y, low + 0.6, 0.27, 0.4, PI / 2 * s)
        for x in (-0.26, 0.26):
            warm(x, (d / 2 + 0.02) * s, low + 0.6, 0.27, 0.4, 0 if s < 0 else PI)
        warm(0, (d / 2 + 0.02) * s, top + 0.4, 0.24, 0.3, 0 if s < 0 else PI)
    gable(0, 0, top, d - 0.04, w, 1.05, PI / 2)
    slates(0, 0, top, d - 0.04, w, 1.05, PI / 2, over=0.16, n=5, ends=0.16)
    chimney(0.55, 0.65, top + 0.3, 3.5, 0.34)
    # A box of herbs under the front windows.
    box("oak", (0, -d / 2 - 0.1, low + 0.3), (0.86, 0.14, 0.12))
    for i in range(6):
        ball("hedge", (-0.35 + i * 0.14, -d / 2 - 0.1, low + 0.39), 0.07, sub=1)


@model(None)
def elarans_house_stove():
    """A hearth against the right wall of a House, with a stack twice as thick as its own chimney, which it replaces."""
    x, y = 1.2, 0.35
    box("brick", (x, y, 0.55), (0.56, 1.1, 1.1))
    box("ashlardark", (x, y, 1.13), (0.62, 1.18, 0.1))
    box("brick", (x, y, 2.1), (0.5, 0.56, 2.0), top=0.9)
    for z in (0.5, 0.86):
        box("ashlar", (x, y, z), (0.58, 1.12, 0.05))
    box("copper", (x, y, 2.75), (0.52, 0.58, 0.14))
    box("ashlardark", (x, y, 3.13), (0.62, 0.68, 0.14))
    box("black", (x, y, 3.21), (0.36, 0.42, 0.04))
    box("lamp_fire", (x, y, 3.235), (0.2, 0.26, 0.03))
    # Its fire, through the grate outside.
    box("iron", (1.455, y, 0.55), (0.04, 0.62, 0.6))
    box("lamp_fire", (1.47, y, 0.55), (0.03, 0.46, 0.42))
    for dy in (-0.11, 0.11):
        box("iron", (1.485, y + dy, 0.55), (0.02, 0.04, 0.44))
    # Light in the other bays of the walls.
    warm(0.24, -1.15, 0.82, 0.24, 0.34)
    warm(0.71, 1.15, 0.82, 0.24, 0.34, PI)
    warm(-1.0, -0.28, 0.82, 0.26, 0.34, -PI / 2)
    # Firewood under the eaves.
    for k in range(3):
        for i in range(3 - k):
            lx, z = 1.08 + (i + k / 2) * 0.17, 0.28 + k * 0.145
            limb("beam", (lx, -0.95, z), (lx, -0.3, z), 0.085, n=6)
            limb("sand", (lx, -0.96, z), (lx, -0.95, z), 0.065, n=6)


@model(None)
def elarans_barracks():
    """A drill hall with a shield as wide as a door on its roof, behind a yard with a ring, dummies and arms."""
    box("ashlardark", (0, 0, 0.08), (3.86, 3.86, 0.16), top=0.985)
    box("sand", (0, -0.78, 0.17), (3.3, 2.0, 0.05))
    # The hall across the back.
    y, w, d, top = 0.93, 3.4, 1.46, 1.42
    box("ashlar", (0, y, 0.4), (w + 0.08, d + 0.08, 0.5))
    box("plaster", (0, y, (0.6 + top) / 2), (w, d, top - 0.6))
    for sx in (1, -1):
        for sy in (1, -1):
            quoins(w / 2 * sx, y + d / 2 * sy, 0.16, 0.5, n=2)
    framed(0, y - d / 2 - 0.02, 0.62, w, 0.8, 0, 6, windows=(0, 5), doors=(2, 3))
    framed(0, y + d / 2 + 0.02, 0.62, w, 0.8, PI, 6, windows=(1, 3, 5))
    for s in (1, -1):
        framed((w / 2 + 0.02) * s, y, 0.62, d, 0.8, PI / 2 * s, 3, windows=(1,))
    gable(0, y, top, w + 0.04, d + 0.04, 1.02)
    slates(0, y, top, w + 0.04, d + 0.04, 1.02, over=0.2, n=5, ends=0.16)
    a = math.atan2(1.02, d / 2)
    for s in (1, -1):  # A shield over two crossed swords, on both slopes.
        with at(0, y + 0.52 * s, top + 0.48, 0 if s < 0 else PI):
            nx, nz = -SN(a), C(a)
            for t in (1, -1):
                p = lambda u, v, h=0.1: (u, v * C(a) + nx * h, v * SN(a) + nz * h)  # noqa: E731
                limb("mail", p(-0.34 * t, -0.3), p(0.52 * t, 0.42), 0.055, 0.02, n=4)
                limb("oak", p(-0.52 * t, -0.45), p(-0.34 * t, -0.3), 0.04, n=5)
                limb("iron", p(-0.44 * t, -0.18), p(-0.24 * t, -0.42), 0.035, n=5)
            shield(*p(0, 0, 0.12), 0.4, a)
    arch(0, y - d / 2 - 0.03, 0.18, 0.66, 0.98)
    for s in (1, -1):
        banner(0.72 * s, y - d / 2 - 0.09, 1.12, 0.34, 0.66)
    # A fence of stakes round the yard, open to the front.
    for s in (1, -1):
        for i in range(8):
            fy = 0.12 - i * 0.255
            limb("oak" if i % 2 else "beam", (1.76 * s, fy, 0.1), (1.76 * s, fy, 0.74), 0.075, n=6)
            cone("oak" if i % 2 else "beam", (1.76 * s, fy, 0.81), 0.075, 0, 0.15, n=6)
        box("beam", (1.68 * s, -0.78, 0.52), (0.05, 1.95, 0.08))
        for i in range(3):
            fx = (1.5 - i * 0.24) * s
            limb("oak" if i % 2 else "beam", (fx, -1.76, 0.1), (fx, -1.76, 0.6), 0.07, n=6)
            cone("oak" if i % 2 else "beam", (fx, -1.76, 0.67), 0.07, 0, 0.14, n=6)
        box("ashlar", (0.86 * s, -1.74, 0.5), (0.24, 0.24, 0.8), top=0.92)
        box("ashlarlight", (0.86 * s, -1.74, 0.94), (0.3, 0.3, 0.1))
        lantern(0.86 * s, -1.74, 1.0)
    pennant(1.76, -1.76, 0.1, 2.5, 2.6, 0.72)
    # The ring, two dummies, and a rack of spears.
    ring("ashlarlight", (0.1, -0.86, 0.19), 0.62, 0.05, n=18)
    for dx, dy, turn in ((-1.12, -0.5, 0.5), (-0.98, -1.3, 0.1)):
        with at(dx, dy, 0.16, turn):
            limb("beam", (0, 0, 0), (0, 0, 0.86), 0.045, n=5)
            cone("straw", (0, 0, 0.52), 0.13, 0.17, 0.38, n=8)
            cone("strawdark", (0, 0, 0.52), 0.165, 0.17, 0.05, n=8)
            limb("oak", (-0.36, 0, 0.62), (0.36, 0, 0.62), 0.04, n=5)
            ball("straw", (0, 0, 0.85), 0.12, sub=1)
            cone("mail", (0, 0, 0.94), 0.13, 0.03, 0.12, n=8)
            shield(0.3, -0.07, 0.56, 0.17, PI / 2, painted=False)
    for ry in (-0.55, -1.3):
        limb("beam", (1.36, ry, 0.16), (1.36, ry, 0.7), 0.04, n=5)
    for z in (0.36, 0.68):
        limb("beam", (1.36, -0.5, z), (1.36, -1.35, z), 0.03, n=5)
    for i in range(4):
        ry = -0.62 - i * 0.2
        limb("oak", (1.24, ry, 0.2), (1.4, ry, 1.12), 0.022, n=4)
        limb("mail", (1.4, ry, 1.1), (1.44, ry, 1.34), 0.05, 0, n=4)


@model(None)
def elarans_smelter():
    """A bottle kiln that glows through its stoke holes, and an open shed with the bellows and the moulds."""
    box("ashlardark", (0, 0, 0.1), (3.86, 3.86, 0.2), top=0.98)
    x, y = -0.62, 0.3
    cone("ashlar", (x, y, 0.42), 1.22, 1.16, 0.44, n=14)
    cone("ashlarlight", (x, y, 0.66), 1.2, 1.2, 0.09, n=14)
    outline = ((0.7, 1.08), (1.25, 1.02), (1.65, 0.84), (2.1, 0.6), (2.6, 0.42), (3.05, 0.35))
    for (z0, r0), (z1, r1) in zip(outline, outline[1:], strict=False):
        cone("ashlar", (x, y, (z0 + z1) / 2), r0, r1, z1 - z0 + 0.01, n=14)
        # Single stones that stand out, so that the wall isn't smooth.
        for px, py, t in circle(7, (r0 + r1) / 2, z0 * 3):
            box("ashlarlight" if z0 < 2 else "ashlardark", (x + px, y + py, (z0 + z1) / 2), (0.07, 0.26 * (r0 + 0.2), 0.13), rot=(0, -math.atan2(r0 - r1, z1 - z0), t))
    for z, r in ((1.25, 1.04), (2.1, 0.62), (2.6, 0.44)):
        cone("iron", (x, y, z), r + 0.02, r + 0.01, 0.08, n=14)
    cone("side_color", (x, y, 1.5), 0.96, 0.88, 0.17, n=14)
    cone("side_color", (x, y, 2.86), 0.42, 0.4, 0.14, n=14)
    cone("soot", (x, y, 3.08), 0.44, 0.42, 0.14, n=14)
    cone("lamp_fire", (x, y, 3.14), 0.32, 0.32, 0.05, n=14)
    # The mouth to the front, and stoke holes round the rest.
    with at(x, y, 0.2):
        arch(0, -1.12, 0.0, 0.62, 0.84, inside="lamp_fire")
        for i in range(3):
            limb("soot", (-0.2 + i * 0.18, -1.3, 0.1), (-0.05 + i * 0.06, -1.24, 0.4), 0.05, n=5)
    for t in (0.35, 1.25, 2.1, 3.0):
        px, py = x + 1.1 * C(t), y + 1.1 * SN(t)
        box("ashlardark", (px, py, 0.94), (0.16, 0.4, 0.36), rot=(0, 0, t))
        box("lamp_fire", (px + 0.05 * C(t), py + 0.05 * SN(t), 0.93), (0.12, 0.26, 0.2), rot=(0, 0, t))
    for t in (0.8, 1.68, 2.55, 3.7, 5.6):
        box("ashlardark", (x + 1.14 * C(t), y + 1.14 * SN(t), 0.6), (0.3, 0.24, 0.8), rot=(0, 0, t), top=0.6)
    # The shed: posts under slate, open to the yard and the back.
    sx, sy = 1.2, 0.42
    for px in (0.74, 1.66):
        for py in (-0.58, 0.42, 1.42):
            box("beam", (px, py, 0.72), (0.11, 0.11, 1.1))
    for px in (0.74, 1.66):
        box("beam", (px, sy, 1.24), (0.12, 2.12, 0.12))
    box("plaster", (1.66, 0.92, 0.72), (0.06, 0.96, 0.96))
    gable(sx, sy, 1.28, 2.1, 1.06, 0.78, PI / 2)
    slates(sx, sy, 1.28, 2.1, 1.06, 0.78, PI / 2, over=0.16, n=4, ends=0.14)
    # The bellows behind, whose nose runs into the kiln.
    bx, by = 0.34, 1.42
    for z in (0.34, 0.68):
        solid("oak", *([(bx + 0.36, by - 0.3, z + h), (bx + 0.36, by + 0.3, z + h + (z - 0.34) * 0.6), (bx - 0.3, by + 0.08, 0.44 + h), (bx - 0.3, by - 0.08, 0.44 + h)] for h in (0.0, 0.05)))
    solid("leather", *([(bx + 0.32, by - 0.26, z), (bx + 0.32, by + 0.26, z), (bx - 0.28, by + 0.06, 0.46), (bx - 0.28, by - 0.06, 0.46)] for z in (0.38, 0.7)))
    limb("iron", (bx - 0.28, by, 0.46), (bx - 0.62, by - 0.22, 0.52), 0.06, 0.04)
    limb("beam", (bx + 0.36, by, 0.76), (bx + 0.6, by, 1.0), 0.03, n=4)
    # Fuel and ore at the front, moulds and metal under and beside the shed.
    for i, (lx, lz) in enumerate(((-1.62, 0.31), (-1.4, 0.31), (-1.51, 0.5))):
        limb("beam", (lx, -1.72, lz), (lx, -1.02, lz), 0.11, n=8)
        limb("sand", (lx, -1.735, lz), (lx, -1.005, lz), 0.08, n=8)
    box("oak", (0.42, -1.36, 0.34), (0.72, 0.62, 0.28), top=1.1)
    for dx, dy, dz, r in ((-0.16, -0.08, 0.5, 0.17), (0.14, 0.06, 0.52, 0.18), (0.0, 0.16, 0.5, 0.15), (0.04, -0.14, 0.54, 0.14)):
        ball("ore", (0.42 + dx, -1.36 + dy, dz), (r, r, r * 0.8), rot=(dx * 9, dy * 9, 0), sub=1)
    for i in range(3):
        box("soot", (1.24, -0.32 + i * 0.44, 0.34), (0.56, 0.3, 0.26))
        box("glow_ember" if i < 2 else "ingot", (1.24, -0.32 + i * 0.44, 0.475), (0.4, 0.17, 0.02))
    for i in range(6):
        row, k = divmod(i, 3)
        box("ingot", (1.14 + k * 0.22 + row * 0.04, -1.38, 0.27 + row * 0.12), (0.17, 0.42, 0.11), top=0.8)
    # The lamp at the post where wires arrive.
    limb("beam", (1.78, -0.98, 0.15), (1.78, -0.98, 1.72), 0.05, n=6)
    box("side_color", (1.78, -0.98, 1.36), (0.15, 0.15, 0.14))
    ball("lamp_window", (1.78, -0.98, 1.82), 0.11, sub=1)


@model(None)
def elarans_well():
    """The well of build_models.py at the size of the game: a round pool under a square roof on four pillars, which is
    high enough for the mana to show from above."""
    cone("ashlardark", (0, 0, 0.09), 1.92, 1.88, 0.18, n=16)
    cone("ashlar", (0, 0, 0.24), 1.72, 1.66, 0.16, n=16)
    cone("ashlar", (0, 0, 0.62), 1.42, 1.34, 0.66, n=16)
    for i, (px, py, t) in enumerate(circle(16, 1.36, PI / 16)):
        box("ashlarlight" if i % 2 else "ashlar", (px, py, 0.96), (0.32, 0.5, 0.14), rot=(0, 0, t))
    cone("manadeep", (0, 0, 0.94), 1.24, 1.24, 0.06, n=16)
    cone("glow_mana", (0, 0, 0.98), 1.14, 1.12, 0.05, n=16)
    # Light that turns in the pool.
    for k in range(3):
        arm = [(r * C(k * 2.094 + r * 1.9), r * SN(k * 2.094 + r * 1.9)) for r in (0.35, 0.55, 0.75, 0.95)]
        for (ax, ay), (bx, by) in zip(arm, arm[1:], strict=False):
            limb("glow_manalight", (ax, ay, 0.985), (bx, by, 0.985), 0.045, n=4)
    for sx in (1, -1):
        for sy in (1, -1):
            x, y = 1.13 * sx, 1.13 * sy
            box("ashlardark", (x, y, 0.36), (0.44, 0.44, 0.4), top=0.9)
            box("ashlar", (x, y, 1.4), (0.26, 0.26, 1.9), top=0.88)
            box("side_color", (x, y, 1.72), (0.29, 0.29, 0.16))
            box("ashlarlight", (x, y, 2.33), (0.34, 0.34, 0.1))
            limb("oak", (x, y, 1.98), (x * 0.5, y * 0.5, 2.4), 0.05, n=5)
    for s in (1, -1):
        box("beam", (1.13 * s, 0, 2.42), (0.14, 2.5, 0.13))
        box("beam", (0, 1.13 * s, 2.42), (2.5, 0.14, 0.13))
    # The roof, with its hips in the Side's colour.
    spire(0, 0, 2.46, 1.84, 0.98, n=4, courses=5, turn=PI / 4, tip=0.16)
    for t in range(4):
        a = PI / 4 + t * PI / 2
        limb("side_color", (1.86 * C(a), 1.86 * SN(a), 2.54), (0.16 * C(a), 0.16 * SN(a), 3.52), 0.055, n=5)
    cone("ashlarlight", (0, 0, 3.54), 0.24, 0.17, 0.12, n=8)
    shard("glow_mana", (0, 0, 3.74), 0.15, 0.56)
    shard("glow_manalight", (0, 0, 1.56), 0.2, 0.84)
    # Crystal that grew where mana spills over, and a crate of it to be made into mana.
    for t in (0.0, 1.45, 2.5, 3.9):
        crystals(1.62 * C(t), 1.62 * SN(t), 0.28, 0.85, t)
    box("oak", (-0.12, -1.7, 0.42), (0.52, 0.34, 0.26))
    for s in (1, -1):
        box("beam", (-0.12 + 0.24 * s, -1.7, 0.42), (0.07, 0.36, 0.28))
    for i in range(4):
        shard("glow_manalight" if i % 2 else "glow_mana", (-0.28 + i * 0.11, -1.7 + 0.04 * (i % 2), 0.56), 0.06, 0.26, rot=(0.3, 0.4 - i * 0.3, 0))


@model(None)
def elarans_arcane_tower():
    """A slender tower with a claw on it. The crystal in the claw, which lies above 2.72, turns."""
    turn = PI / 8
    cone("ashlardark", (0, 0, 0.1), 0.97, 0.93, 0.2, rot=(0, 0, turn), n=8)
    cone("ashlar", (0, 0, 0.27), 0.82, 0.78, 0.16, rot=(0, 0, turn), n=8)
    cone("ashlar", (0, 0, 1.2), 0.6, 0.45, 1.75, rot=(0, 0, turn), n=8)
    for px, py, t in circle(4, 0.6, PI / 4):  # Buttresses.
        box("ashlardark", (px, py, 0.6), (0.3, 0.2, 0.7), rot=(0, 0, t), top=0.55)
    for z, r in ((0.95, 0.57), (1.4, 0.53)):
        cone("ashlarlight", (0, 0, z), r, r - 0.01, 0.07, rot=(0, 0, turn), n=8)
    arch(0, -0.54, 0.3, 0.34, 0.62)
    box("ashlarlight", (0, -0.84, 0.23), (0.5, 0.2, 0.1))
    for t in (0, PI / 2, PI):
        window(0.52 * C(t), 0.52 * SN(t), 1.18, 0.12, 0.26, t + PI / 2)
    # A skirt of slate, and over it the platform with the claw.
    spire(0, 0, 1.72, 0.84, 0.46, n=8, courses=3, turn=turn, tip=0.4)
    cone("ashlar", (0, 0, 2.22), 0.46, 0.66, 0.26, rot=(0, 0, turn), n=8)
    cone("ashlarlight", (0, 0, 2.38), 0.72, 0.72, 0.1, rot=(0, 0, turn), n=8)
    cone("side_color", (0, 0, 2.45), 0.67, 0.65, 0.06, rot=(0, 0, turn), n=8)
    cone("ashlardark", (0, 0, 2.46), 0.53, 0.52, 0.06, rot=(0, 0, turn), n=8)
    cone("manadeep", (0, 0, 2.48), 0.34, 0.32, 0.06, n=10)
    for px, py, t in circle(4, 1, PI / 4):
        path("iron", [(0.58 * px, 0.58 * py, 2.42), (0.72 * px, 0.72 * py, 2.8), (0.56 * px, 0.56 * py, 3.2)], 0.075, 0.05, n=5)
        limb("ashlarlight", (0.56 * px, 0.56 * py, 3.18), (0.34 * px, 0.34 * py, 3.42), 0.05, 0.0, n=5)
    # The crystal, with the shards that point at what it shoots.
    shard("glow_mana", (0, 0, 3.12), 0.27, 1.0, n=6)
    ring("ashlarlight", (0, 0, 3.2), 0.38, 0.022, rot=(0.12, 0, 0), n=16)
    for s in (1, 0, -1):
        limb("glow_manalight", (0.2 * s, -0.34 + 0.05 * abs(s), 3.14), (0.12 * s, -0.68 + 0.12 * abs(s), 3.14), 0.055, 0.0, n=5)


# --- Units. Sizes are the ones in the game. What stays within 0.25 m of the middle is the body; tools and arms may reach
# further. From the usual height the Worker is a straw hat, the Guard a shield and a helmet, the Mage a hood and a book.
def legs(m, z, wide=0.085, boots="leather"):
    for s in (1, -1):
        box(boots, (wide * s, -0.02, 0.05), (0.1, 0.2, 0.1), top=0.85)
        limb(m, (wide * s, 0, 0.08), (wide * 0.85 * s, 0, z), 0.052, 0.07, n=7)


def arm(sleeve, points, r=0.052, hand="skin", glove=1.15):
    path(sleeve, points, r, r * 0.85, n=6)
    ball(hand, points[-1], r * glove, sub=1)


@model(None)
def elarans_worker():
    """A broad straw hat over a linen smock, with a basket on the back and an axe."""
    legs("beam", 0.32)
    cone("linen", (0, 0, 0.37), 0.195, 0.155, 0.2, n=9)
    cone("linen", (0, 0, 0.56), 0.155, 0.19, 0.24, n=9)
    cone("leather", (0, 0, 0.455), 0.172, 0.17, 0.05, n=9)
    box("leather", (0, -0.185, 0.39), (0.2, 0.05, 0.27), rot=(-0.05, 0, 0), top=0.8)
    # A kerchief in the Side's colour round the shoulders.
    cone("side_color", (0, 0, 0.685), 0.222, 0.1, 0.09, n=9)
    limb("side_color", (0, -0.13, 0.67), (0.02, -0.2, 0.54), 0.045, 0.015, n=4)
    ball("skin", (0, -0.01, 0.81), (0.105, 0.105, 0.115))
    ball("beam", (0, 0.03, 0.83), (0.108, 0.1, 0.1), sub=1)
    ball("skin", (0, -0.115, 0.8), 0.024, sub=1)
    for s in (1, -1):
        ball("black", (0.04 * s, -0.105, 0.825), 0.013, sub=1)
    # The hat.
    cone("straw", (0, 0, 0.885), 0.243, 0.2, 0.03, n=14)
    cone("strawdark", (0, 0, 0.905), 0.2, 0.13, 0.03, n=14)
    cone("side_color", (0, 0, 0.935), 0.142, 0.136, 0.05, n=12)
    cone("straw", (0, 0, 0.995), 0.134, 0.085, 0.09, n=12)
    # The basket, with a blanket rolled on top.
    cone("strawdark", (0, 0.255, 0.5), 0.1, 0.135, 0.3, n=8)
    for z, r in ((0.44, 0.118), (0.55, 0.13), (0.64, 0.142)):
        cone("straw", (0, 0.255, z), r, r, 0.03, n=8)
    limb("side_color", (-0.16, 0.25, 0.7), (0.16, 0.25, 0.7), 0.058, n=8)
    for s in (1, -1):
        limb("leather", (0.1 * s, 0.25, 0.7), (0.13 * s, 0.25, 0.7), 0.062, n=8)
        path("leather", [(0.08 * s, -0.16, 0.5), (0.115 * s, -0.17, 0.64), (0.13 * s, 0.0, 0.73), (0.11 * s, 0.17, 0.66)], 0.016, n=4)
    # Hands on both sides of what it carries.
    arm("linen", [(0.19, 0, 0.62), (0.26, -0.1, 0.5), (0.21, -0.29, 0.46)])
    arm("linen", [(-0.19, 0, 0.62), (-0.27, -0.1, 0.52), (-0.26, -0.27, 0.54)])
    # The axe, held upright, its blade to the front.
    limb("oak", (-0.265, -0.22, 0.24), (-0.285, -0.35, 0.98), 0.021, n=5)
    solid("mail", *([(-0.285 + b, -0.31, 0.98), (-0.285 + b, -0.31, 0.87), (-0.285 + b * 0.3, -0.55, 0.8), (-0.285 + b * 0.3, -0.57, 1.04)] for b in (0.028, -0.028)))
    box("iron", (-0.285, -0.3, 0.925), (0.07, 0.12, 0.1))


@model(None)
def elarans_guard():
    """A round shield and a pointed helmet with a crest, over mail and a coat of plain cloth."""
    legs("iron", 0.32, 0.09, "iron")
    cone("mail", (0, 0, 0.36), 0.2, 0.165, 0.2, n=9)
    cone("mail", (0, 0, 0.56), 0.165, 0.2, 0.24, n=9)
    # The coat over it: a stripe down the front and the back.
    for s in (1, -1):
        box("side_color", (0, 0.182 * s, 0.45), (0.17, 0.035, 0.42), rot=(0.02 * s, 0, 0))
    cone("leather", (0, 0, 0.45), 0.186, 0.184, 0.05, n=9)
    box("iron", (0, -0.2, 0.45), (0.07, 0.03, 0.06))
    for s in (1, -1):
        ball("mail", (0.165 * s, 0, 0.665), (0.085, 0.095, 0.07), sub=1)
        ball("ashlarlight", (0.17 * s, 0, 0.7), (0.05, 0.06, 0.045), sub=1)
    # The helmet leaves the face free; a guard comes down over the nose.
    limb("mail", (0, 0, 0.66), (0, 0, 0.76), 0.1, 0.085, n=8)
    ball("skin", (0, -0.015, 0.81), (0.1, 0.105, 0.11))
    for s in (1, -1):
        ball("black", (0.04 * s, -0.112, 0.825), 0.013, sub=1)
        box("mail", (0.095 * s, 0.0, 0.8), (0.03, 0.16, 0.14))
    box("mail", (0, 0.09, 0.79), (0.18, 0.04, 0.16))
    cone("mail", (0, 0, 0.885), 0.132, 0.12, 0.06, n=10)
    cone("ashlarlight", (0, 0, 0.862), 0.142, 0.142, 0.025, n=10)
    cone("mail", (0, 0, 0.98), 0.12, 0.015, 0.14, n=10)
    box("mail", (0, -0.13, 0.83), (0.028, 0.025, 0.1))
    extrude("side_color", [(-0.14, 0.9), (0.15, 0.88), (0.17, 0.98), (0.06, 1.1), (-0.05, 1.08)], -0.018, 0.018)
    # The shield on its left arm leans back, so that its face shows from above.
    arm("mail", [(0.19, 0, 0.63), (0.28, -0.08, 0.52), (0.2, -0.22, 0.52)], hand="leather")
    shield(0.17, -0.25, 0.53, 0.245, 0.98, 0.35)
    # The sword, up and to the front.
    arm("mail", [(-0.19, 0, 0.63), (-0.29, -0.04, 0.5), (-0.27, -0.21, 0.52)], hand="leather")
    limb("leather", (-0.27, -0.2, 0.46), (-0.27, -0.24, 0.58), 0.022, n=5)
    box("oak", (-0.27, -0.245, 0.6), (0.19, 0.045, 0.035), rot=(0.4, 0, 0))
    limb("ashlarlight", (-0.27, -0.25, 0.61), (-0.27, -0.46, 1.08), 0.042, 0.03, n=4)
    limb("ashlarlight", (-0.27, -0.46, 1.08), (-0.27, -0.5, 1.17), 0.03, 0.0, n=4)


@model(None)
def elarans_mage():
    """A pointed hood over a pale robe, an open book in one hand and a staff that ends in a moon."""
    cone("robedark", (0, 0, 0.03), 0.246, 0.236, 0.06, n=11)
    cone("robe", (0, 0, 0.27), 0.236, 0.15, 0.46, n=11)
    cone("robe", (0, 0, 0.58), 0.15, 0.17, 0.18, n=11)
    cone("leather", (0, 0, 0.5), 0.162, 0.16, 0.045, n=11)
    for i in range(6):  # Folds.
        t = i * PI / 3 + PI / 6
        limb("robedark", (0.226 * C(t), 0.226 * SN(t), 0.06), (0.15 * C(t), 0.15 * SN(t), 0.46), 0.018, 0.01, n=4)
    # A mantle in the Side's colour with a pale edge.
    cone("robedark", (0, 0, 0.645), 0.232, 0.215, 0.035, n=11)
    cone("side_color", (0, 0, 0.7), 0.22, 0.12, 0.09, n=11)
    shard("glow_mana", (0, -0.17, 0.68), 0.03, 0.1)
    # The hood, whose point falls to the back.
    ball("robe", (0, 0.015, 0.85), (0.145, 0.15, 0.15))
    solid("black", *([(0.092 * C(t * PI / 4), -0.118 - b, 0.835 + 0.105 * SN(t * PI / 4)) for t in range(8)] for b in (0.0, 0.022)))
    ball("skin", (0, -0.105, 0.825), (0.07, 0.065, 0.085))
    ball("skin", (0, -0.172, 0.815), 0.016, sub=1)
    for s in (1, -1):
        ball("black", (0.028 * s, -0.162, 0.838), 0.01, sub=1)
    path("robe", [(0, 0.03, 0.93), (0, 0.075, 1.07), (0, 0.17, 1.13)], 0.115, 0.03, n=9)
    limb("robe", (0, 0.17, 1.13), (0, 0.24, 1.09), 0.03, 0.005, n=6)
    ring("side_color", (0, -0.012, 0.9), 0.142, 0.018, rot=(1.1, 0, 0), n=12)
    # Wide sleeves; the book lies open to the camera.
    for s in (1, -1):
        x = 0.24 * s
        path("robe", [(0.16 * s, 0, 0.64), (0.25 * s, -0.08, 0.54)], 0.06, 0.07, n=7)
        limb("robe", (0.25 * s, -0.08, 0.54), (x, -0.23, 0.54), 0.065, 0.085, n=7)
        limb("robedark", (x, -0.225, 0.54), (x, -0.24, 0.54), 0.09, 0.09, n=7)
        ball("skin", (x, -0.28, 0.54), 0.042, sub=1)
    for s in (1, -1):
        with at(0.21, -0.34, 0.585):
            box("leather", (0.085 * s, 0, 0.0), (0.18, 0.25, 0.025), rot=(0.35, -0.2 * s, 0))
            box("page", (0.082 * s, -0.004, 0.022), (0.155, 0.22, 0.025), rot=(0.35, -0.2 * s, 0))
            for k in (-0.05, 0.02):
                box("glow_mana", (0.08 * s, k - 0.004, 0.038 + k * 0.36), (0.1, 0.018, 0.01), rot=(0.35, -0.2 * s, 0))
    limb("oak", (-0.24, -0.29, 0.02), (-0.24, -0.29, 1.14), 0.02, n=6)
    moon = [(0.12 * C(t), 0.12 * SN(t)) for t in (-0.2 + i * (PI + 0.4) / 6 + PI for i in range(7))]
    path("ashlarlight", [(-0.24 + a, -0.29, 1.27 + b) for a, b in moon], 0.022, 0.022, n=5)
    shard("glow_mana", (-0.24, -0.29, 1.27), 0.055, 0.22)
