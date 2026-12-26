"""The Quiet Glades and the Covers of the Mineral Planet: salt and old walls. See roster_glades.py."""

import math
import random

from build_models import COLORS, PI, box, cone, limb, path
from glades_parts import NOBODY, K, P, glades
from pictures import at, ball, dyed, picture, pinned, ring, someone, surface, without

COLORS.update({
    "salt": "c9c6bd", "saltlight": "dedbd0", "saltdark": "a19c94", "pit": "3a3634",
    "wallstone": "8b8578", "wallstonedark": "6d685f", "wallstonelight": "a39d8e", "ivy": "4f6b45",
    "hide": "7a6857", "hidedark": "54473d", "web": "b9bac0", "springwater": "5f9c9c", "steam": "c8d2d2",
    "bush": "4d6b3d", "bushtop": "638249", "berry": "a03f57", "clay": "a06247",
})


# --- Salt crust --------------------------------------------------------------------


def _salt(seed, broken=False):
    """Plates of salt on 1 by 1, flat enough to walk over, with edges that stand up a little."""
    rnd = random.Random(seed)
    middle = (rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12))
    rim = [(-0.5, -0.5), (rnd.uniform(-0.2, 0.2), -0.5), (0.5, -0.5), (0.5, rnd.uniform(-0.2, 0.2)), (0.5, 0.5),
           (rnd.uniform(-0.2, 0.2), 0.5), (-0.5, 0.5), (-0.5, rnd.uniform(-0.2, 0.2))]
    for i in range(0, 8, 2):
        corners = [middle, rim[i - 1], rim[i], rim[i + 1]]
        cx, cy = (sum(c[j] for c in corners) / 4 for j in (0, 1))
        tip = rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05)
        inner = 0.72 if broken else 0.94
        top = []
        for x, y in corners:
            x, y = cx + (x - cx) * inner, cy + (y - cy) * inner
            lean = 0.45 * (abs(cx) + abs(cy) - abs(x) - abs(y)) if broken else 0
            top.append((x, y, max(0.02, 0.045 + tip[0] * (x - cx) * 2 + tip[1] * (y - cy) * 2 + lean)))
        low = [(x, y, 0) for x, y, _ in top]
        surface(rnd.choice(("salt", "salt", "saltlight", "saltdark")), top + low,
                [(0, 1, 2, 3)] + [(a, a + 4, (a + 1) % 4 + 4, (a + 1) % 4) for a in range(4)])
    if broken:
        box("pit", (0, 0, 0.012), (0.86, 0.86, 0.02))


@glades
def salt_crust_a():
    _salt(3)


@glades
def salt_crust_b():
    _salt(8)


@glades
def salt_crust_c():
    _salt(11)


@glades
def salt_crust_broken():
    """Where a loaded Cart fell through."""
    _salt(5, broken=True)


@glades
def salt_spire():
    """A tooth of salt, 1.9 high, that hides what stands behind it. Nobody walks through it."""
    rnd = random.Random(6)
    cone("saltdark", (0, 0, 0.1), 0.52, 0.34, 0.2, n=7)
    for x, y, r, h in ((-0.05, 0.05, 0.34, 1.9), (0.24, -0.1, 0.22, 1.2), (-0.22, -0.2, 0.19, 0.85), (0.1, 0.3, 0.2, 1.05)):
        cone(rnd.choice(("salt", "saltlight")), (x, y, h / 2), r, r * 0.22, h, rot=(rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), rnd.uniform(0, 2)), n=5)


# --- Old wall ----------------------------------------------------------------------


def _wall(seed, high, ivy=False, width=1.0, slit=False):
    """A cell of wall, 1 by 1, of courses of large stones."""
    rnd = random.Random(seed)
    z, row = 0.0, 0
    box("wallstonedark", (0, 0, high * 0.46), (width * 0.96, 0.84, high * 0.92))
    while z < high - 0.05:
        h = min(0.5, high - z)
        for side in (-1, 1):
            edge = -width / 2
            while edge < width / 2 - 0.01:
                w = min(rnd.uniform(0.42, 0.62), width / 2 - edge)
                w = width / 2 - edge if width / 2 - edge - w < 0.2 else w
                if not (slit and abs(edge + w / 2) < 0.2 and 0.9 < z < 1.5):
                    box(rnd.choice(("wallstone", "wallstone", "wallstonelight", "wallstonedark")),
                        (edge + w / 2, side * rnd.uniform(0.37, 0.4), z + h / 2), (w - 0.03, 0.2, h - 0.03))
                edge += w
        z, row = z + h, row + 1
    if ivy:
        for i in range(5):
            x = rnd.uniform(-0.4, 0.4)
            side = rnd.choice((-1, 1))
            box("ivy", (x, side * 0.5, rnd.uniform(0.3, high * 0.8)), (0.3, 0.05, rnd.uniform(0.3, 0.6)), rot=(0, rnd.uniform(-0.5, 0.5), 0))
        ball("ivy", (0.1, 0.1, high), (0.38, 0.4, 0.14))


def _merlon(x, high, w=0.46):
    box("wallstonelight", (x, 0, high + 0.05), (w * 2.05, 0.98, 0.1))
    for y in (-0.33, 0.33):
        box("wallstone", (x - w * 0.45, y, high + 0.27), (w, 0.26, 0.36))


@glades
def old_wall_a():
    _wall(2, 2.0)
    _merlon(0, 2.0)


@glades
def old_wall_b():
    _wall(4, 1.78, ivy=True)


@glades
def old_wall_c():
    _wall(6, 2.0, slit=True)
    _merlon(0, 2.0)


@glades
def old_wall_rest():
    """What stays where six Workers took it down: flat enough to walk over."""
    rnd = random.Random(9)
    for _ in range(9):
        s = rnd.uniform(0.1, 0.24)
        box(rnd.choice(("wallstone", "wallstonedark", "wallstonelight")), (rnd.uniform(-0.38, 0.38), rnd.uniform(-0.38, 0.38), 0.03),
            (s, s * 0.7, 0.07), rot=(0, 0, rnd.uniform(0, 3)))


@glades
def old_wall_gate():
    """The one gate, 3 by 1: whoever passes goes through the middle cell. Its leaves are apart."""
    for s in (-1, 1):
        with at(s, 0, 0):
            _wall(12 + s, 2.3)
        box("wallstonelight", (s, 0, 2.35), (1.04, 0.98, 0.1))
        for x in (-0.33, 0.33):
            for y in (-0.33, 0.33):
                box("wallstone", (s + x, y, 2.56), (0.32, 0.26, 0.34))
        # Hinges, and a lamp that somebody still lights
        for z in (0.45, 1.35):
            box("dark", (s * 0.51, -0.3, z), (0.06, 0.12, 0.12))
        box("dark", (s * 0.72, -0.54, 1.72), (0.12, 0.14, 0.05))
        box("glow_amber", (s * 0.72, -0.56, 1.58), (0.11, 0.11, 0.2))
    for i in range(7):
        a = PI * (i + 0.5) / 7
        box("wallstonelight" if i == 3 else "wallstone", (0.58 * math.cos(a), 0, 1.72 + 0.36 * math.sin(a)), (0.24, 0.8, 0.26), rot=(0, PI / 2 - a, 0))
    box("wallstonedark", (0, 0, 2.27), (1.2, 0.72, 0.22))
    box("wallstonelight", (0, 0, 2.4), (1.1, 0.8, 0.08))


@glades
def old_wall_leaf():
    """The left leaf of the gate, 0.5 wide. It turns about the origin and reaches to +X."""
    for i in range(3):
        box("bark", (0.09 + i * 0.165, 0, 0.88), (0.155, 0.08, 1.7))
    for z in (0.45, 1.35):
        box("dark", (0.24, -0.045, z), (0.48, 0.03, 0.09))
        box("dark", (0.24, 0.045, z), (0.48, 0.03, 0.09))
    ring("dark", (0.42, -0.08, 0.9), 0.07, 0.018, rot=(PI / 2, 0, 0), n=8)


# --- The Stuck Merchant ------------------------------------------------------------


def _merchant(m, middle):
    return math.hypot(middle.x + 1.15, middle.y + 1.35) < 0.75


def _beside(m, middle):
    """What stands beside the wagon."""
    return middle.y < -0.95 and middle.x > -0.6 or middle.x < -1.55 and middle.y < 0


@glades
def merchant_wagon():
    """The wagon in the mud, on 4 by 3."""
    with at(0, -0.1, 0, s=0.72), without(P, "crew", "slab", "plot", "tufts", "light"), dyed(paper="bone"):
        picture(P["stuck_merchant"], lambda m, middle: None if _merchant(m, middle) or _beside(m, middle) else (0, 0, 0))
    n = 13
    rnd = random.Random(2)
    rim = [(math.cos(i * 2 * PI / n) * 1.85 * rnd.uniform(0.86, 1.04), math.sin(i * 2 * PI / n) * 1.35 * rnd.uniform(0.86, 1.04)) for i in range(n)]
    surface("mud", [(0, 0, 0.06)] + [(x * 0.85, y * 0.85, 0.05) for x, y in rim] + [(x, y, 0) for x, y in rim],
            [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)] + [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)])
    # The tracks that go in and don't come out
    for y in (-0.55, 0.65):
        box("mud", (-1.75, y, 0.02), (0.5, 0.16, 0.05))


@glades
def merchant_goods():
    """What was carried out of the wagon to make it lighter."""
    with at(-0.5, 1.05, 0, s=0.72), without(P, "crew", "slab", "plot", "tufts", "light"), dyed(side_color="moss"):
        picture(P["stuck_merchant"], lambda m, middle: (0, 0, -0.08) if _beside(m, middle) and middle.x > -1 else None)


@glades
def merchant():
    """The Trader with an umbrella and a notebook. A Unit's size."""
    someone(P["stuck_merchant"], -1.15, -1.35, 0.1, -0.15, reach=0.75)


# --- The Kettle Spring -------------------------------------------------------------



def _spring(water):
    def by(m, middle):
        if m in ("snow", "bluice", "ice", "mist", "rust", "skin", "canvas", "side_color", "dark", "glow_amber", "bark", "wood", "glow_blue", "lamp", "lamp_blue"):
            return None
        if m == "stonedark" and middle.x < -2.8:
            return None
        return (0, 0, 0) if (m == "springwater") == water else None

    with at(-0.42, -0.3, 0, s=0.6), without(P, *NOBODY, "crate", "lantern"):
        P["R"].seed("kettle_spring")
        picture(P["kettle_spring"], by)


@glades
def kettle_spring():
    """Three pools of stone, one above the other, on 4 by 4. They are dry: the water is apart."""
    _spring(False)
    for x, y, z, r in ((1.6, 1.7, 1.7, 1.15), (-0.6, 0.6, 1.05, 1.35), (1.7, -0.7, 0.55, 1.3)):
        cone("stonedark", (-0.42 + 0.6 * x, -0.3 + 0.6 * y, 0.6 * z - 0.04), 0.6 * r, 0.6 * r, 0.03, n=13)


@glades
@pinned(0.0)
def kettle_spring_water():
    _spring(True)


@glades
def kettle_pipe():
    """The Generator of the Steam pipe: a pipe out of the lowest pool to a wheel, 2 by 1."""
    path("rust", [(1.0, 0.05, 0.3), (0.55, 0.05, 0.42), (0.1, 0.05, 0.42)], 0.09, n=7)
    box("stonedark", (-0.35, 0, 0.12), (0.95, 0.8, 0.24), top=0.95)
    limb("rust", (-0.35, -0.3, 0.55), (-0.35, 0.3, 0.55), 0.32, n=12)
    for y in (-0.31, 0.31):
        limb("dark", (-0.35, y - 0.02, 0.55), (-0.35, y + 0.02, 0.55), 0.35, n=12)
    limb("dark", (-0.6, 0.1, 0.8), (-0.6, 0.1, 1.35), 0.07, n=7)
    box("side_color", (-0.35, -0.02, 0.87), (0.5, 0.42, 0.08))
    ball("glow_blue", (-0.12, -0.02, 0.98), 0.09)
    ring("brass", (0.55, 0.05, 0.42), 0.13, 0.03, rot=(0, PI / 2, 0), n=9)


@glades
def kettle_bathhouse():
    """A roof for bathers and a fence with towels, before and over the lowest pool, 3 by 2."""
    for x in (-1.2, 1.2):
        for y, h in ((-0.6, 1.35), (0.75, 1.75)):
            limb("bark", (x, y, 0), (x, y, h), 0.06, n=6)
    for i in range(6):
        box("wood" if i % 2 else "woodlight", (-1.15 + i * 0.46, 0.08, 1.62), (0.44, 1.75, 0.06), rot=(0.29, 0, 0))
    for x in (-1.0, 1.0):
        for z in (0.2, 0.5):
            limb("bark", (x - 0.35, -0.72, z), (x + 0.35, -0.72, z), 0.03, n=4)
        box("side_color", (x - 0.12, -0.75, 0.4), (0.26, 0.07, 0.36))
        box("canvas", (x + 0.2, -0.75, 0.43), (0.22, 0.07, 0.3))
    box("woodlight", (0, -0.62, 0.05), (1.1, 0.5, 0.06))


# --- The Quiet Herd ----------------------------------------------------------------

LEG_PIN = 0.75


def _mosshorn(legs):
    """The parts of the beast of the picture. `legs` is 0 for its body, 1 and 2 for two legs each."""
    def by(m, middle):
        dx, dy = middle.x - 0.75, middle.y - 0.5
        if math.hypot(dx, dy) > 3 or m == "white":
            return None
        c, s = math.cos(1.2), math.sin(1.2)
        x, y = dx * c - dy * s, dx * s + dy * c
        leg = middle.z < 1.02 and 0.45 < abs(x) < 0.75 and min(abs(y + 0.8), abs(y - 1.3)) < 0.12 and m in ("hidedark", "char")
        pair = 1 + ((x > 0) == (y > 0))
        return (-0.75, -0.5, -0.1) if (pair == legs if leg else legs == 0) else None

    with at(r=1.2, s=K):
        with without(P, *NOBODY, "rock"):
            P["R"].seed("mosshorn")
            picture(P["quiet_herd"], by)


@glades
@pinned(0.0)
def mosshorn():
    """Gentle, slow and as big as a hut: 1.9 high. Its legs are apart, two and two."""
    _mosshorn(0)


@glades
@pinned(0.0)
def mosshorn_legs_a():
    _mosshorn(1)


@glades
@pinned(0.0)
def mosshorn_legs_b():
    _mosshorn(2)


@glades
def herd_fence():
    """A cell of the fence that keeps them in."""
    for x in (-0.46, 0.04):
        limb("bark", (x, 0, 0), (x, 0, 0.95), 0.05, n=5)
    for z, t in ((0.35, 0.03), (0.72, -0.03)):
        limb("wood", (-0.52, -0.05, z - t), (0.52, -0.05, z + t), 0.04, n=4)


# --- The Star Floor ----------------------------------------------------------------


def _star(part):
    """0 is the stone, 1 the brass and light set into it, 2 the instrument in the middle."""
    def by(m, middle):
        near = math.hypot(middle.x - 0.25, middle.y - 0.5) < 1.1 and middle.z > 0.5
        of = 2 if near and m in ("brass", "steel", "lamp_blue", "stonelight", "clay") else 1 if m in ("brass", "lamp_blue") else 0
        if of != part or m == "bone":
            return None
        return (-0.25, -0.5, 0) if of == 2 else (0, 0, 0)

    with at(s=0.72), without(P, *NOBODY, "rock"):
        picture(P["star_floor"], by)


@glades
def star_floor():
    """A round floor and what is left of its walls, on 4 by 4."""
    _star(0)


@glades
@pinned(0.0)
def star_floor_brass():
    """The sky set into it. Gone after Pull up the brass."""
    _star(1)


@glades
@pinned(0.0)
def star_floor_instrument():
    """Rings about a blue lamp. It turns about Z."""
    _star(2)


# --- The Orchard in Rows -----------------------------------------------------------


def _bush(seed):
    rnd = random.Random(seed)
    for x, y, r, z in ((0, 0, 0.36, 0.3), (0.16, 0.1, 0.24, 0.52), (-0.14, -0.08, 0.22, 0.5)):
        ball("bush" if r > 0.3 else "bushtop", (x, y, z), (r, r, r * 0.85), rot=(rnd.random(), 0, rnd.random() * 3), sub=1)
    limb("bark", (0, 0, 0), (0, 0, 0.3), 0.06, n=5)
    for i in range(9):
        a, z = i * 2.4 + rnd.random(), rnd.uniform(0.2, 0.62)
        r = 0.33 - 0.3 * max(0, z - 0.3)
        box("goods", (r * math.cos(a) * 0.95, r * math.sin(a) * 0.95, z), (0.09, 0.09, 0.09), rot=(0.6, 0.6, a))


@glades
def old_bush_a():
    """An old Berry bush, 0.8 across. Its berries are Goods."""
    with dyed(goods="goods"):
        _bush(3)


@glades
def old_bush_b():
    _bush(8)


@glades
def orchard_marker():
    """The stone at the end of the rows, which point at the nearest Perilous Glade (to -Y)."""
    box("stonedark", (0, 0, 0.06), (0.5, 0.5, 0.12), top=0.9)
    box("stone", (0, 0, 0.42), (0.26, 0.26, 0.62), top=0.8)
    cone("stonelight", (0, -0.06, 0.8), 0.12, 0, 0.3, rot=(PI / 2, 0, 0), n=4)


