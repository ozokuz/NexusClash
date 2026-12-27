"""What every Faction shares: the Resource Stations, a Construction site, scaffolding, piles and heaps,
pallets, the Charcoal Clamp and the post for wires. See rosters.py.

Clankers and Elarans both use the Stations, so they are of what both have: grey stone, oak and iron
under slate. Seen from above, each is a heap of what it gathers: logs between stakes, a hopper full
of Ore, a crystal on a hoist. The one for any Good wears that Good's icon on its roof (StationGoodVisuals).
Parts whose name ends in _bay are laid in a row round a footprint of any size (FootprintRing).
"""

import math
import random

import build_models
from build_models import C, COLORS, GLOW, PI, SN, ball, box, cone, limb, ring, shard
from shared_parts import HOUSE_COLORS, at, extrude, framed, grounded, slates, solid

# These are final: build_models.py has muted its own already.
COLORS.update(HOUSE_COLORS)
COLORS.update({
    "platedark": "565e65", "brass": "a07c3a", "firebrick": "6b483b",
    "ore": "7d5a3a", "oregleam": "a9804a", "rockdark": "4b4a49", "bark": "57402e", "logend": "a88a5c",
    "crystal": "7752ab", "crystallight": "9678c2", "crystaldeep": "553a86", "ground": "5c5243", "earth": "57483a", "sod": "4f5a3a",
    "sodlight": "5f6a44", "pole": "9a7f4e", "board": "7f6741", "goods": "b8a684", "shingle": "464c55", "feather": "2a2c33",
})
GLOW.update({"lamp_warm": "e0b06a", "glow_ember": "b8521c"})


def shared(make):
    """Registers the decorated function as shared_<its name>."""
    build_models.MODELS[f"shared_{make.__name__}"] = (make, None)
    return make


# --- Parts
def lumps(m, light, x, y, z, w, d, h, n, size, seed):
    """A heap on `w` by `d` of `n` broken lumps, some of which gleam."""
    rnd = random.Random(seed)
    cone(m, (x, y, z + h * 0.38), 0.5, 0.2, h * 0.76, n=8)
    o = build_models.bpy.context.object
    o.scale = (w, d, 1)
    for i in range(n):
        a, q = i * 2.4 + rnd.uniform(-0.3, 0.3), math.sqrt((i + 0.4) / n)
        s = size * rnd.uniform(0.75, 1.2)
        box(light if i % 4 == 1 else m, (x + w * 0.46 * q * C(a), y + d * 0.46 * q * SN(a), z + h * (1 - q) * 0.86 + s * 0.22), (s, s * 0.85, s * 0.8),
            rot=(rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), a), top=rnd.uniform(0.55, 0.85))


def plinth(w=2.8, d=2.8):
    """The stone that a Station stands on, with dressed corners and a trodden top."""
    box("ashlardark", (0, 0, 0.1), (w, d, 0.2), top=0.98)
    box("ground", (0, 0, 0.205), (w - 0.34, d - 0.34, 0.03))
    for sx in (1, -1):
        for sy in (1, -1):
            box("ashlar", ((w / 2 - 0.2) * sx, (d / 2 - 0.2) * sy, 0.13), (0.42, 0.42, 0.26), top=0.94)


def trunk(a, b, r, n=8):
    """A log with sawn ends."""
    limb("bark", a, b, r, r * 0.96, n=n)
    long = math.dist(a, b)
    way = [(b[i] - a[i]) / long for i in range(3)]
    for end, s in ((a, -1), (b, 1)):
        limb("logend", [end[i] - way[i] * 0.02 * s for i in range(3)], [end[i] + way[i] * 0.02 * s for i in range(3)], r * 0.8, n=n)


# --- Resource Stations
@shared
def wood_station():
    """A saw shed beside logs as long as itself, stacked between stakes."""
    plinth()
    # The shed, open to the logs, with the saw in it.
    x = -0.8
    for y in (-1.05, 0.0, 1.05):
        box("oak", (x - 0.4, y, 0.72), (0.12, 0.12, 1.04))
        box("oak", (x + 0.42, y, 0.72), (0.12, 0.12, 1.04))
    for i in range(6):
        box("board" if i % 2 else "oak", (x - 0.45, -0.92 + i * 0.37, 0.68), (0.05, 0.35, 0.92))
    slates(x, 0, 1.2, 2.3, 1.0, 0.5, turn=PI / 2, over=0.11, n=3, ends=0.1, ridge="side_color", eaves=None)
    extrude("oak", [(-0.05, 1.18), (0.05, 1.18), (0.05, 1.3), (-0.05, 1.3)], x - 0.46, x + 0.46)
    box("oak", (x + 0.05, -0.2, 0.52), (0.5, 1.5, 0.08))
    limb("steel", (x + 0.03, -0.6, 0.66), (x + 0.07, -0.6, 0.66), 0.34, n=14)
    limb("iron", (x - 0.02, -0.6, 0.66), (x + 0.12, -0.6, 0.66), 0.07, n=6)
    # The logs.
    r = 0.215
    for row, count in enumerate((4, 3, 2)):
        for i in range(count):
            lx = 0.52 + (i - (count - 1) / 2) * r * 2.04
            lz = 0.2 + r + row * r * 1.74
            slip = 0.07 * ((i * 2 + row) % 3 - 1)
            trunk((lx, -1.22 + slip, lz), (lx, 1.22 + slip, lz), r)
    for y in (-0.72, 0.72):
        for s in (1, -1):
            sx = 0.52 + s * 0.9
            if sx > 1.4:
                sx = 1.37
            box("oak", (sx, y, 0.66), (0.1, 0.12, 1.0))
            box("side_color", (sx, y, 1.2), (0.13, 0.15, 0.12))
        box("iron", (0.52, y, 1.17), (0.62, 0.07, 0.03))
        for s in (1, -1):
            limb("iron", (0.52 + 0.3 * s, y, 1.17), (0.52 + 0.86 * s, y, 0.62), 0.022, n=4)


@shared
def ore_station():
    """A hopper heaped with Ore on iron legs, a winding wheel over a shaft and a cart under the chute."""
    plinth()
    hx, hy = 0.42, 0.12
    # The hopper.
    for sx in (1, -1):
        for sy in (1, -1):
            limb("iron", (hx + 0.66 * sx, hy + 0.66 * sy, 0.2), (hx + 0.68 * sx, hy + 0.68 * sy, 1.35), 0.07, n=4)
        limb("iron", (hx + 0.66 * sx, hy - 0.66, 0.3), (hx + 0.66 * sx, hy + 0.66, 0.95), 0.03, n=4)
    square = lambda half, z: [(hx - half, hy - half, z), (hx + half, hy - half, z), (hx + half, hy + half, z), (hx - half, hy + half, z)]  # noqa: E731
    solid("platedark", square(0.3, 0.62), square(0.8, 1.32))
    solid("oak", square(0.82, 1.3), square(0.86, 1.5))
    for s in (1, -1):
        box("side_color", (hx + 0.85 * s, hy, 1.52), (0.13, 1.83, 0.09))
        box("side_color", (hx, hy + 0.85 * s, 1.52), (1.57, 0.13, 0.09))
        for t in (1, -1):
            box("iron", (hx + 0.855 * s, hy + 0.855 * t, 1.43), (0.18, 0.18, 0.3))
    lumps("ore", "oregleam", hx, hy, 1.46, 1.5, 1.5, 0.62, 20, 0.36, 4)
    # The chute and the cart that waits under it.
    box("platedark", (hx, -0.72, 0.66), (0.44, 0.62, 0.07), rot=(0.55, 0, 0))
    for y in (-1.22, -0.88):
        box("iron", (0, y, 0.245), (2.5, 0.05, 0.05))
    for i in range(7):
        box("oak", (-1.1 + i * 0.37, -1.05, 0.225), (0.12, 0.52, 0.03))
    box("platedark", (hx - 0.02, -1.05, 0.5), (0.62, 0.44, 0.3), top=1.15)
    for sx in (1, -1):
        for y in (-1.22, -0.88):
            limb("iron", (hx + 0.18 * sx, y - 0.03, 0.33), (hx + 0.18 * sx, y + 0.03, 0.33), 0.08, n=8)
    lumps("ore", "oregleam", hx - 0.02, -1.05, 0.62, 0.6, 0.42, 0.2, 6, 0.18, 7)
    # The shaft with its winding wheel.
    wx = -0.88
    for s in (1, -1):
        box("ashlar", (wx + 0.36 * s, 0.25, 0.3), (0.16, 0.88, 0.2))
        box("ashlar", (wx, 0.25 + 0.36 * s, 0.3), (0.56, 0.16, 0.2))
    box("black", (wx, 0.25, 0.225), (0.58, 0.58, 0.03))
    for s in (1, -1):
        for y in (-0.32, 0.82):
            limb("oak", (wx + 0.34 * s, y, 0.2), (wx + 0.12 * s, 0.25, 1.95), 0.07, n=4)
        box("oak", (wx + 0.24 * s, 0.25, 1.1), (0.07, 0.62, 0.09))
    limb("iron", (wx - 0.2, 0.25, 1.95), (wx + 0.2, 0.25, 1.95), 0.05, n=6)
    ring("iron", (wx, 0.25, 1.95), 0.36, 0.045, rot=(0, PI / 2, 0), n=14)
    for i in range(3):
        a = i * PI / 3
        limb("iron", (wx, 0.25 + 0.34 * C(a), 1.95 + 0.34 * SN(a)), (wx, 0.25 - 0.34 * C(a), 1.95 - 0.34 * SN(a)), 0.02, n=4)
    limb("black", (wx, 0.6, 1.9), (wx, 0.4, 0.3), 0.018, n=4)


@shared
def crystal_station():
    """Crystals that grow out of a rock, and a hoist on three legs that has one on its hook."""
    plinth()
    # Kerbs in the Side's colour, on the two sides that nothing stands in front of from above.
    for s in (1, -1):
        box("side_color", (1.31 * s, 0, 0.25), (0.15, 1.95, 0.1))
    cone("rockdark", (0.1, 0.05, 0.36), 1.02, 0.78, 0.34, n=9)
    cone("rockdark", (0.2, 0.1, 0.58), 0.72, 0.46, 0.2, rot=(0, 0, 0.4), n=8)
    for x, y, r, h, tilt, turn, m in (
        (0.3, 0.12, 0.3, 1.5, 0.1, 0.4, "crystal"), (0.72, 0.3, 0.2, 1.05, 0.5, 1.2, "crystallight"), (-0.02, 0.5, 0.2, 1.05, 0.5, 2.8, "crystaldeep"),
        (0.4, -0.4, 0.2, 0.95, 0.55, -0.3, "crystallight"), (-0.22, -0.08, 0.17, 0.85, 0.55, -1.9, "crystal"), (0.86, -0.2, 0.13, 0.62, 0.8, 0.8, "crystaldeep"),
        (0.38, 0.68, 0.13, 0.66, 0.8, 2.1, "crystal"),
    ):
        with at(x, y, 0.5, turn, tilt=(tilt, 0)):
            shard(m, (0, 0, h * 0.26), r, h, n=6)
    # The hoist stands with its legs outside the rock.
    top = (-0.5, -0.1, 2.12)
    for x, y in ((-1.18, 0.98), (-1.2, -1.0), (0.62, -1.12)):
        limb("oak", (x, y, 0.2), top, 0.075, 0.06, n=6)
        a = [x + (top[0] - x) * 0.6, y + (top[1] - y) * 0.6, 0.2 + (top[2] - 0.2) * 0.6]
        b = [x + (top[0] - x) * 0.74, y + (top[1] - y) * 0.74, 0.2 + (top[2] - 0.2) * 0.74]
        limb("side_color", a, b, 0.095, 0.09, n=6)
    ball("iron", top, 0.13, sub=1)
    limb("iron", top, (top[0], top[1], 1.5), 0.02, n=4)
    ring("iron", (top[0], top[1], 1.44), 0.09, 0.025, rot=(PI / 2, 0, 0), n=8)
    shard("crystallight", (top[0], top[1], 1.08), 0.15, 0.6, n=6)
    # A slatted box of what is ready to go, under an awning.
    with at(-0.72, 0.98, 0.2, 0.06):
        box("oak", (0, 0, 0.14), (0.86, 0.52, 0.28))
        for s in (1, -1):
            box("oak", (0.36 * s, 0, 0.16), (0.08, 0.57, 0.34))
        for i in range(5):
            shard("crystal" if i % 2 else "crystallight", (-0.26 + 0.13 * i, 0.1 * (-1) ** i, 0.34), 0.07, 0.34, rot=(0.5 * (-1) ** i, 0.3, i), n=5)
    for x in (-1.24, -0.18):
        for y, z in ((1.26, 0.92), (0.66, 1.12)):
            limb("oak", (x, y, 0.2), (x, y, z), 0.035, n=5)
    solid("side_color", *([(-1.32, 1.36, z), (-0.1, 1.36, z), (-0.1, 0.6, z + 0.25), (-1.32, 0.6, z + 0.25)] for z in (0.88, 0.93)))


@shared
def any_good_station():
    """A store under a flat roof, which is there for the icon on it, between bins of the Good."""
    plinth()
    y0, w, d, h = 0.12, 2.1, 1.12, 1.16
    box("ashlar", (0, y0, 0.32), (w + 0.1, d + 0.1, 0.26))
    box("plaster", (0, y0, 0.2 + h / 2), (w - 0.06, d - 0.06, h))
    for turn, wide, out in ((0, w, d / 2), (PI, w, d / 2), (PI / 2, d, w / 2), (-PI / 2, d, w / 2)):
        with at(0, y0, 0.42, turn):
            framed(0, -out + 0.03, 0, wide, h - 0.24, bays=4 if wide == w else 2, doors=(1, 2) if turn == 0 else ())
    box("oak", (0, y0 - d / 2, 0.76), (0.86, 0.09, 0.7))
    box("iron", (0, y0 - d / 2 - 0.02, 0.9), (0.8, 0.09, 0.05))
    # The roof: a slab of slate in a frame of oak, with the Side's colour on two edges.
    top = 0.2 + h
    box("oak", (0, y0, top + 0.05), (w + 0.42, d + 0.6, 0.12))
    box("shingle", (0, y0, top + 0.14), (w + 0.3, d + 0.48, 0.1))
    for s in (1, -1):
        box("side_color", (0, y0 + (d / 2 + 0.26) * s, top + 0.15), (w + 0.46, 0.12, 0.16))
        box("oak", ((w / 2 + 0.17) * s, y0, top + 0.14), (0.1, d + 0.42, 0.14))
    # Bins of the Good before it, and what is packed behind it.
    for i, x in enumerate((-0.86, 0.0, 0.86)):
        box("oak", (x, -1.0, 0.36), (0.78, 0.6, 0.32), top=1.06)
        lumps("goods", "goods", x, -1.0, 0.46, 0.76, 0.56, 0.26 + 0.05 * (i % 2), 9, 0.2, 11 + i)
    for i, x in enumerate((-0.92, -0.46, 0.5, 0.96)):
        cone("oak", (x, 1.07, 0.42), 0.18, 0.2, 0.44, n=9)
        cone("iron", (x, 1.07, 0.42), 0.205, 0.205, 0.06, n=9)
        cone("goods", (x, 1.07, 0.65), 0.17, 0.13, 0.07, n=9)


# --- Construction
@shared
def site_floor():
    """One metre of the ground of a Construction site: slabs on gravel."""
    box("ground", (0, 0, 0.09), (1, 1, 0.18))
    for i, (x, y, w, d) in enumerate(((-0.25, -0.24, 0.46, 0.46), (0.26, -0.29, 0.44, 0.36), (-0.27, 0.27, 0.4, 0.42), (0.24, 0.2, 0.46, 0.52))):
        box("ashlar" if i % 3 else "ashlardark", (x, y, 0.2), (w, d, 0.08), top=0.96)


@shared
def site_wall_bay():
    """One metre of a wall that isn't finished: it rises out of the ground as the site gets on."""
    rnd = random.Random(5)
    box("ashlardark", (0, 0.12, 0.7), (1, 0.18, 1.4))
    for row in range(5):
        for i in range(-1, 2):
            x = i * 0.5 + (0.25 if row % 2 else 0)
            a, b = max(-0.5, x - 0.235), min(0.5, x + 0.235)
            if b - a > 0.05:
                box("ashlar" if (row + i) % 3 else "ashlarlight", ((a + b) / 2, 0.12, 0.14 + row * 0.27), (b - a, 0.21 + 0.02 * rnd.random(), 0.24))
    # The edge in the Side's colour lies on the outer half of its top.
    for x, w, h in ((-0.3, 0.3, 0.14), (0.12, 0.2, 0.09)):
        box("ashlarlight", (x, 0.2, 1.35 + h / 2), (w, 0.1, h))
    box("oak", (-0.5, 0.19, 0.8), (0.13, 0.14, 1.6))


@shared
def site_frame():
    """The edge in the Side's colour that rises with the walls. One metre wide, for one metre of height."""
    for s in (1, -1):
        box("side_color", (0.475 * s, 0, 0.48), (0.07, 1.02, 0.12))
        box("side_color", (0, 0.475 * s, 0.48), (0.88, 0.07, 0.12))
        for t in (1, -1):
            box("side_color", (0.494 * s, 0.494 * t, 0.25), (0.03, 0.03, 0.5))


@shared
def scaffold_bay():
    """A bay of scaffolding, 2 m wide: a pole at its left end, a rail with a gangway on it, and a brace."""
    limb("pole", (-1, 0, 0), (-1, 0, 1.75), 0.055, 0.045, n=6)
    limb("pole", (-1.07, -0.05, 1.3), (1.07, -0.05, 1.3), 0.035, n=5)
    limb("pole", (-0.97, -0.05, 0.15), (0.95, -0.05, 1.27), 0.026, n=4)
    box("board", (0, 0.06, 1.35), (1.96, 0.14, 0.035))
    ring("iron", (-1, -0.02, 1.3), 0.06, 0.02, n=6)
    # A cloth over the rail, which only a Construction site has.
    box("side_color", (0, 0.05, 1.385), (0.62, 0.21, 0.03))
    box("side_color", (0, -0.1, 1.2), (0.62, 0.03, 0.4), rot=(-0.06, 0, 0))


@shared
def band_bay():
    """One metre of the stone foot under a building that was made taller, bound in brass."""
    box("ashlardark", (0, 0, 0.12), (1.0, 0.16, 0.24), top=0.98)
    box("brass", (0, 0, 0.27), (1.02, 0.2, 0.07), top=0.97)
    for x in (-0.25, 0.25):
        box("ashlarlight", (x, -0.03, 0.12), (0.42, 0.14, 0.16))
    box("iron", (-0.5, 0, 0.17), (0.13, 0.24, 0.34), top=0.9)


# --- What lies about
@shared
def pallet():
    for x in (-0.36, 0.0, 0.36):
        box("oak", (x, 0, 0.04), (0.1, 0.84, 0.08))
    for i in range(5):
        box("board", (0, -0.35 + i * 0.175, 0.1), (0.84, 0.14, 0.04))


@shared
def pile():
    """What is left where something broke or somebody fell: a Good, spilt out of its crate."""
    lumps("goods", "goods", 0.05, -0.02, 0, 1.25, 1.1, 0.46, 17, 0.27, 21)
    with at(-0.42, 0.28, 0.1, 0.5, tilt=(0.45, -0.3)):  # The crate, open on the side it spilt from.
        for s in (1, -1):
            box("board", (0, 0.25 * s, 0.22), (0.52, 0.05, 0.44))
            for x in (-0.23, 0.23):
                box("oak", (x, 0.28 * s, 0.22), (0.08, 0.05, 0.48))
        box("board", (-0.25, 0, 0.22), (0.05, 0.5, 0.44))
        box("board", (0, 0, 0.03), (0.5, 0.5, 0.05))
        box("goods", (-0.03, 0, 0.17), (0.42, 0.44, 0.24), top=0.8)
    for x, y, z, turn, long in ((0.5, 0.36, 0.1, 0.9, 0.62), (0.42, -0.48, 0.08, -0.35, 0.56), (-0.5, -0.42, 0.06, 0.4, 0.5)):
        box("board", (x, y, z), (long, 0.13, 0.04), rot=(0.12, -0.2, turn))


@shared
def waste_marks():
    """A cell where waste may lie: four pegs with a coloured head, and boards that keep it in on three sides."""
    for sx in (1, -1):
        for sy in (1, -1):
            limb("oak", (0.43 * sx, 0.43 * sy, 0), (0.43 * sx, 0.43 * sy, 0.32), 0.05, 0.045, n=5)
            cone("side_color", (0.43 * sx, 0.43 * sy, 0.345), 0.065, 0.045, 0.09, n=6)
        box("board", (0.45 * sx, 0, 0.09), (0.04, 0.8, 0.15))
    box("board", (0, 0.45, 0.09), (0.8, 0.04, 0.15))


@shared
def waste_load():
    lumps("goods", "goods", 0, 0, 0, 0.8, 0.8, 0.58, 26, 0.19, 31)
    ball("goods", (0, 0, 0.42), (0.16, 0.15, 0.13), sub=1)


@shared
def charcoal_clamp():
    """A mound of sods over smouldering wood, with a stack beside it that burns next."""
    turns = 14
    for r0, r1, z, h, m in ((0.9, 0.84, 0.0, 0.3, "earth"), (0.8, 0.66, 0.28, 0.32, "earth"), (0.64, 0.42, 0.58, 0.3, "earth"), (0.42, 0.24, 0.86, 0.2, "earth")):
        cone(m, (0, 0, z + h / 2), r0, r1, h, rot=(0, 0, z), n=turns)
    rnd = random.Random(8)
    for row, (r, z, n, lean) in enumerate(((0.84, 0.36, 13, 0.5), (0.66, 0.66, 10, 0.75), (0.44, 0.92, 7, 0.9))):
        for i in range(n):
            a = (i + 0.5 * (row % 2)) * 2 * PI / n
            if row == 0 and abs(a - 1.5 * PI) < 0.42 or rnd.random() < 0.12:
                continue
            box("sodlight" if (i + row) % 3 == 0 else "sod", (r * C(a), r * SN(a), z), (0.1, 2 * PI * r / n * 0.86, 0.26), rot=(0, -lean, a), top=0.88)
    # Wood shows at the foot; the smoke comes out of the crown.
    for i in range(18):
        a = i * PI / 9 + 0.1
        if abs(a - 1.5 * PI) > 0.4:
            limb("logend", (0.84 * C(a), 0.84 * SN(a), 0.09), (0.93 * C(a), 0.93 * SN(a), 0.08), 0.075, n=6)
    ring("side_color", (0, 0, 1.05), 0.29, 0.085, n=10)
    cone("black", (0, 0, 1.03), 0.24, 0.24, 0.06, n=10)
    ball("glow_ember", (0.02, 0, 1.05), (0.06, 0.05, 0.03), sub=1)
    # The mouth.
    for s in (1, -1):
        box("ashlarlight", (0.24 * s, -0.86, 0.2), (0.15, 0.24, 0.4))
    box("ashlarlight", (0, -0.85, 0.44), (0.66, 0.26, 0.12), top=0.9)
    box("black", (0, -0.84, 0.19), (0.34, 0.2, 0.36))
    box("glow_ember", (0, -0.93, 0.05), (0.26, 0.05, 0.07))
    # What is Side-coloured: the collar of the crown, a cloth over the wood at the back, and a screen against the wind.
    with at(0.64, 0.64, 0, -0.75):
        for i, (x, z) in enumerate(((-0.13, 0.1), (0.13, 0.1), (0.0, 0.29))):
            trunk((x, -0.24, z), (x, 0.24, z), 0.11, n=7)
        solid("side_color", *([(-0.17, y, 0.2), (0.0, y, 0.44), (0.17, y, 0.2), (0.14, y, 0.18), (0.0, y, 0.38), (-0.14, y, 0.18)] for y in (-0.15, 0.15)))
    with at(-0.68, 0.68, 0, PI / 4, tilt=(0.12, 0)):
        for x in (-0.36, 0.36):
            limb("bark", (x, 0.03, 0), (x, 0.03, 0.98), 0.035, n=5)
        box("side_color", (0, 0, 0.66), (0.8, 0.04, 0.56))


@shared
def wire_post():
    """The post with a lamp that a building without lamps of its own gets, once wires can reach it. The globe tells from above whether power comes."""
    limb("oak", (0, 0, 0), (0, 0, 2.5), 0.08, 0.055, n=7)
    cone("iron", (0, 0, 0.1), 0.13, 0.1, 0.2, n=7)
    for s in (1, -1):
        cone("firebrick", (0, 0.2 * s, 2.24), 0.055, 0.04, 0.12, n=7)
        limb("iron", (0, 0.05 * s, 1.95), (0, 0.18 * s, 2.14), 0.018, n=4)
    box("oak", (0, 0, 2.17), (0.08, 0.52, 0.07))
    cone("iron", (0, 0, 2.52), 0.07, 0.15, 0.1, n=8)
    ball("lamp_warm", (0, 0, 2.7), 0.19, sub=2)
    cone("iron", (0, 0, 2.9), 0.06, 0.02, 0.07, n=6)


@shared
@grounded
def bird():
    """A bird that glides, a metre from wing to wing, for flocks far off. It heads the way birds_sign.tscn blows it."""
    with at(r=1.19):
        solid("feather", [(-0.05, -0.2, 0.16), (0, -0.3, 0.17), (0.05, -0.2, 0.16), (0, 0.24, 0.16)], [(-0.02, -0.18, 0.22), (0, -0.24, 0.21), (0.02, -0.18, 0.22), (0, 0.1, 0.2)])
        for s in (1, -1):
            solid("feather", [(0.02 * s, -0.2, 0.18), (0.27 * s, -0.16, 0.31), (0.27 * s, 0.13, 0.3), (0.02 * s, 0.12, 0.18)], [(0.02 * s, -0.2, 0.2), (0.27 * s, -0.16, 0.33), (0.27 * s, 0.13, 0.315), (0.02 * s, 0.12, 0.195)])
            solid("feather", [(0.27 * s, -0.16, 0.31), (0.5 * s, 0.1, 0.24), (0.27 * s, 0.13, 0.3)], [(0.27 * s, -0.16, 0.33), (0.5 * s, 0.1, 0.25), (0.27 * s, 0.13, 0.315)])
