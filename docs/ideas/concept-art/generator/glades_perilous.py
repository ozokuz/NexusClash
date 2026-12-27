"""The Perilous Glades and the creatures in them. See roster_glades.py.

A creature is a body with its legs apart, two and two, which swing about a point `pinned` above the
ground, so that the game can let it walk.
"""

import math
import random

from build_models import COLORS, PI, box, cone, human, limb, path
from glades_parts import NOBODY, K, P, glades
from pictures import at, ball, dyed, picture, pinned, ring, someone, surface, without

COLORS.update({
    "egg": "c4b896", "bone": "cfc6ab", "cloud": "687081", "clouddark": "4a5060", "cloudlight": "8a92a0",
    "fleshdark": "7d4a58", "flesh": "a3606e", "ash": "4d4845", "earth": "5d4c3c", "ship": "7f8a90", "shipdark": "525c63",
    "shipred": "8a4a42", "steel": "8f9ba3", "wine": "743b48", "grassdark": "4a5a40",
})


# --- The Lamp Mother ---------------------------------------------------------------

HIP = 3.95  # Where her legs begin: the point they swing about.


def _mother(legs):
    """0 is her body, 1 and 2 two legs each."""
    def by(m, middle):
        leg = abs(middle.x) > 0.85 and m in ("hidedark", "char")
        pair = 1 + ((middle.x > 0) == (middle.y > 0))
        return (0, 0, 0) if (pair == legs if leg else legs == 0) else None

    with at(s=K), without(P, "light"):
        P["R"].seed("stilt_mother")
        picture(P["stilt_mother"], by)


@glades
@pinned(0.0)
def lamp_mother():
    """As tall as an old pine: 5.2 m, with a lamp for a face. Her legs are apart."""
    _mother(0)


@glades
@pinned(0.0)
def lamp_mother_legs_a():
    _mother(1)


@glades
@pinned(0.0)
def lamp_mother_legs_b():
    _mother(2)


@glades
def mother_nest():
    """Woven from whole trees, on 4 by 4. The eggs are apart."""
    def by(m, middle):
        near = math.hypot(middle.x - 1.2, (middle.y + 1.1) * 1.1) < 2.4
        return (-1.2, 1.1, 0) if near and m in ("bark", "wood") and middle.z < 0.8 else None

    with at(s=K), without(P, *NOBODY, "stilt_mother"):
        P["R"].seed("stilt_nest")
        picture(P["stilt_nest"], by)
    cone("earth", (0, 0, 0.05), 1.05, 0.95, 0.1, n=11)


@glades
def mother_egg():
    """One of five, as big as a Worker's chest: 0.65 high. It glows from inside."""
    ball("egg", (0, 0, 0.32), (0.22, 0.22, 0.32), sub=2)
    for i in range(3):
        a = i * 2 * PI / 3 + 0.5
        ball("eggglow", (0.12 * math.cos(a), 0.12 * math.sin(a), 0.33), (0.12, 0.12, 0.2))


@glades
def mother_track():
    """Where she stepped: three toes, 0.8 long, to -Y."""
    for a in (-0.5, 0, 0.5):
        surface("mud", [(0, 0.1, 0.012), (-math.sin(a) * 0.35 - 0.07, -math.cos(a) * 0.35, 0.012), (-math.sin(a) * 0.75, -math.cos(a) * 0.75, 0.012), (-math.sin(a) * 0.35 + 0.07, -math.cos(a) * 0.35, 0.012)], [(0, 1, 2, 3)])


@glades
def mother_lamp():
    """Her lamp on a post, for whoever faced her: 3 m high, on 1 by 1."""
    box("stonedark", (0, 0, 0.1), (0.7, 0.7, 0.2), top=0.85)
    limb("bark", (0, 0, 0.15), (0, 0, 2.6), 0.09, 0.06, n=6)
    limb("bark", (0, 0, 2.45), (0, -0.4, 2.75), 0.045, n=5)
    ball("pale", (0, -0.42, 2.5), (0.24, 0.28, 0.3), sub=1)
    ball("glow_amber", (0, -0.6, 2.46), (0.15, 0.14, 0.2), sub=1)
    box("side_color", (0, 0, 1.7), (0.2, 0.2, 0.3))


# --- The Weaver Overhead -----------------------------------------------------------


@glades
@pinned(0.0)
def weaver():
    """The spider on her feet, 1.4 high. In her web she hangs with the head down: turn her by 90 about X."""
    with at(0, 0.15, 1.05, s=0.5, tilt=(-PI / 2, 0)), without(P, "light"):
        picture(P["weaver"], lambda m, middle: None if m == "hidedark" and abs(middle.x) > 0.3 else (0, 0, 0))


def _weaver_legs(first):
    for i, (a, reach) in enumerate(((-0.95, 1.35), (-0.35, 1.45), (0.3, 1.45), (0.85, 1.4))):
        for s in (-1, 1):
            if (i + (s > 0)) % 2 != first:
                continue
            c, n = math.cos(a) * s, math.sin(a)
            path("hidedark", [(0.2 * s, n * 0.2, 1.0), (c * reach * 0.5, n * reach * 0.5, 1.5), (c * reach * 0.85, n * reach * 0.85, 0.75), (c * reach, n * reach, 0)], 0.075, 0.025, n=5)


@glades
def weaver_legs_a():
    _weaver_legs(0)


@glades
def weaver_legs_b():
    _weaver_legs(1)


def _web(threads):
    def by(m, middle):
        if m == "web":
            return (0, -1.6, 0) if threads and middle.y > 1.4 else None
        return (0, -1.6, 0) if not threads and m == "bark" and abs(middle.x) > 0.9 and 1.3 < middle.y < 3.2 else None

    with at(s=0.52), without(P, *NOBODY, "crate", "lantern", "weaver", "rock"):
        picture(P["weaver_overhead"], by)


@glades
def web_trees():
    """The two old trees that hold the web, 6 wide and 4.2 high."""
    _web(False)


@glades
@pinned(0.0)
def web_threads():
    """The web itself. Gone when she was smoked out."""
    _web(True)


@glades
@pinned(1.45)
def cocoon():
    """Somebody in a cocoon, whose boots move: it hangs from the origin on 0.5 of thread."""
    limb("web", (0, 0, 0), (0, 0, -0.55), 0.015, n=4)
    ball("web", (0, 0, -0.95), (0.24, 0.23, 0.48), sub=1)
    for i in range(3):
        ring("pale", (0, 0, -0.75 - 0.18 * i), 0.2 + 0.04 * (i == 1), 0.02, (0.2, 0.2 - 0.15 * i, 0), 8)
    for x in (-0.07, 0.07):
        box("dark", (x, -0.02, -1.38), (0.1, 0.13, 0.14))


# --- Nobody Turned It Off ----------------------------------------------------------


def _plates(m, middle):
    return middle.y < -1.75 and m in ("steel", "rust") and middle.z < 1.2


@glades
def old_foundry():
    """The foundry, on 4 by 3. Its Lamp is the fire: dark when it stopped."""
    with at(0, -0.1, 0, s=K), without(P, *NOBODY):
        picture(P["nobody_turned_it_off"], lambda m, middle: None if m == "smoke" or _plates(m, middle) else (0, 0, 0))


@glades
def foundry_plates():
    """The pile that nobody ordered."""
    with at(s=K), without(P, *NOBODY):
        picture(P["nobody_turned_it_off"], lambda m, middle: (-1.2, 2.2, -0.12) if _plates(m, middle) else None)


@glades
def foundry_burst():
    """What the blast leaves, on 4 by 4: put an Ore Deposit in its middle."""
    rnd = random.Random(8)
    n = 14
    surface("char", [(0, 0, 0.02)] + [(math.cos(i * 2 * PI / n) * rnd.uniform(1.5, 2), math.sin(i * 2 * PI / n) * rnd.uniform(1.5, 2), 0.01) for i in range(n)],
            [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
    for i in range(10):
        a = i * 2 * PI / 10
        r = rnd.uniform(1.0, 1.3)
        ball("ash", (r * math.cos(a), r * math.sin(a), 0.06), (0.36, 0.3, rnd.uniform(0.15, 0.3)), rot=(0, 0, a))
    for a, h, m in ((0.4, 0.9, "rust"), (2.2, 0.6, "rust"), (3.6, 1.1, "rockdark"), (5.0, 0.7, "dark")):
        x, y = 1.35 * math.cos(a), 1.35 * math.sin(a)
        box(m, (x, y, h / 2 - 0.1), (0.75, 0.12, h), rot=(0.3 * math.sin(a), 0.25, a + PI / 2), top=0.7)
    limb("rust", (-1.5, -0.9, 0.18), (-0.9, -1.5, 0.22), 0.2, n=8)
    limb("stonedark", (1.4, -0.9, 0.15), (1.75, 0.3, 0.15), 0.15, n=7)


# --- The Penned Storm --------------------------------------------------------------


@glades
def storm_floor():
    """The ring of the pen and its burnt middle, on 4 by 4."""
    n = 20
    for r1, r2, m, z in ((0, 1.2, "rockdark", 0.03), (1.2, 1.36, "brass", 0.05), (1.36, 1.7, "rock", 0.03)):
        ring_of = [(math.cos(i * 2 * PI / n) * r, math.sin(i * 2 * PI / n) * r, z if r != 1.7 else 0) for r in (r1, r2) for i in range(n)]
        surface(m, ring_of, [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)])
    ball("char", (-0.3, -0.5, 0.03), (0.3, 0.26, 0.03))


@glades
def storm_mast():
    """One of four, bent to +X where the storm is. It falls about its foot."""
    box("stonedark", (0, 0, 0.18), (0.46, 0.46, 0.36), top=0.8)
    limb("dark", (0, 0, 0.3), (0.1, 0, 2.65), 0.085, 0.05, n=6)
    for z in (0.85, 1.2, 1.55, 1.9):
        cone("brass", (0.04 * z, 0, z), 0.14, 0.14, 0.06, n=8)
    path("dark", [(0.1, 0, 2.6), (0.32, 0, 2.85), (0.52, 0, 2.78)], 0.045, 0.028, n=5)
    ball("glow_violet", (0.54, 0, 2.76), 0.09)


@glades
@pinned(0.5)
def storm_cloud():
    """The storm, 1.9 across, about its own middle."""
    rnd = random.Random(5)
    for i in range(15):
        a, r, z = i * 2.4, rnd.uniform(0.15, 0.62), rnd.uniform(-0.25, 0.3)
        k = rnd.uniform(0.26, 0.42)
        ball("clouddark" if z < 0 else "cloud" if i % 3 else "cloudlight", (r * math.cos(a), r * math.sin(a), z), (k * 1.2, k * 1.1, k * 0.8), rot=(rnd.random(), 0, rnd.random()), sub=1)
    for a in (0.6, 2.7, 4.6):
        ball("glow_violet", (0.62 * math.cos(a), 0.62 * math.sin(a), -0.2), (0.12, 0.12, 0.07))


@glades
@pinned(0.0)
def storm_bolt():
    """A strike from the cloud to the ground, 1.75 long, down to the origin."""
    rnd = random.Random(2)
    points = [(rnd.uniform(-0.16, 0.16) * (0 < i < 5), rnd.uniform(-0.1, 0.1) * (0 < i < 5), i * 0.35) for i in range(6)]
    path("glow_violet", points, 0.025, 0.05, n=4)
    path("glow_violet", [points[3], (points[3][0] - 0.3, 0.05, 0.75), (points[3][0] - 0.38, 0, 0.45)], 0.03, 0.012, n=4)


@glades
def storm_crystals():
    """What grew where it hit."""
    for x, y, h, t in ((0.2, -0.1, 0.5, 0.1), (-0.5, 0.35, 0.65, -0.15), (0.6, 0.5, 0.55, 0.2), (-0.7, -0.35, 0.4, 0.1), (0.35, -0.65, 0.35, -0.2), (0.05, 0.6, 0.45, 0.12)):
        cone("crystalglow", (x, y, h * 0.35), 0.1, 0.12, h * 0.7, rot=(t, t, x), n=5)
        cone("crystalglow", (x + t * h * 0.5, y - t * h * 0.5, h * 0.82), 0.12, 0, h * 0.4, rot=(t, t, x), n=5)


@glades
def storm_ground():
    """The Generator of Ground it, beside a mast: 1 by 1."""
    box("stonedark", (0, 0, 0.08), (0.8, 0.8, 0.16))
    box("side_color", (0, 0, 0.42), (0.56, 0.56, 0.5), top=0.9)
    for x in (-0.16, 0.16):
        limb("brass", (x, 0, 0.66), (x, 0, 0.95), 0.07, n=7)
        ball("glow_violet", (x, 0, 1.0), 0.09)
    path("rust", [(0, 0.28, 0.3), (0, 0.5, 0.1), (0, 0.75, 0.06)], 0.045, n=5)


# --- Roll Call ---------------------------------------------------------------------


@glades
def grave():
    """One of twelve, 0.6 by 1, with its stone behind."""
    box("mud", (0, 0.05, 0.05), (0.42, 0.72, 0.1), top=0.85)
    box("stonelight", (0, 0.44, 0.3), (0.34, 0.1, 0.6), rot=(0.06, 0.04, 0), top=0.85)


@glades
def grave_open():
    """The same with nobody in it."""
    box("char", (0, 0.03, 0.012), (0.42, 0.68, 0.02))
    for x, y in ((-0.28, -0.1), (0.29, 0.1), (0.27, -0.2)):
        ball("mud", (x, y, 0.04), (0.12, 0.17, 0.08))
    box("stonelight", (0, 0.44, 0.3), (0.34, 0.1, 0.6), rot=(0.06, -0.05, 0), top=0.85)


@glades
def standing_dead():
    """A dead soldier who waits for his name. A Unit's size, with a helmet and a list of nothing to do."""
    with at(s=K), dyed(glow_green="lamp_green"):
        picture(P["standing_dead"])
        cone("steel", (0, -0.02, 1.8), 0.2, 0.1, 0.14, n=8)


def _roll_bell(m, middle):
    return math.hypot(middle.x, middle.y - 1.7) < 0.3 and middle.z < 3.3 and m in ("brass", "dark")


@glades
def roll_frame():
    """The frame of the bell that counts, on 2 by 1."""
    with at(s=K), without(P, *NOBODY, "standing_dead"):
        picture(P["roll_call"], lambda m, middle: (0, -1.7, 0) if middle.y > 1.2 and not _roll_bell(m, middle) and m in ("bark", "wood", "dark") and abs(middle.x) < 1.3 else None)


@glades
@pinned(0.8)
def roll_bell():
    """The bell: it swings about the origin, where it hangs."""
    with at(s=K), without(P, *NOBODY, "standing_dead"):
        picture(P["roll_call"], lambda m, middle: (0, -1.7, -3.3) if _roll_bell(m, middle) else None)


@glades
def roll_list():
    """The list of names on a stand. Whoever reads it stands before it."""
    limb("bark", (0, 0, 0), (0, 0, 0.75), 0.04, n=5)
    box("bark", (0, 0, 0.03), (0.36, 0.3, 0.06))
    box("wood", (0, 0, 0.8), (0.42, 0.32, 0.04), rot=(-0.5, 0, 0))
    surface("bone", [(-0.15, -0.19, 0.74), (0.15, -0.19, 0.74), (0.15, 0.1, 0.9), (-0.15, 0.1, 0.9)], [(0, 1, 2, 3)])
    surface("bone", [(-0.15, -0.19, 0.74), (0.15, -0.19, 0.74), (0.12, -0.24, 0.2), (-0.13, -0.24, 0.25)], [(3, 2, 1, 0), (0, 1, 2, 3)])


# --- The Mushroom Choir ------------------------------------------------------------


@glades
def mushroom_choir():
    """The singers, on 4 by 3. Their Lamp is the song: dark when they are silent."""
    with at(0, -0.15, 0, s=K), without(P, *NOBODY):
        P["R"].seed("mushroom_choir")
        picture(P["mushroom_choir"], lambda m, middle: None if m in ("skin", "side_color", "canvas", "brown", "dark") or m == "lamp" and _spore(middle) or m in ("bone", "char") and middle.z < 1.55 or m == "bone" and middle.x * middle.y > 0.4 else (0, 0, 0))


def _spore(middle):
    """Sparks in the air: they are small, and not under a cap."""
    caps = ((0, 0.95, 3.3), (-1.45, 0.75, 2.4), (1.5, 0.75, 2.7), (-0.6, -0.1, 1.6), (0.85, -0.15, 1.9), (1.9, -0.6, 1.0), (-1.9, -0.35, 1.15), (0.2, -0.7, 0.8))
    return all(math.hypot(middle.x - x, middle.y - y) > 0.3 or abs(middle.z - z) > 0.25 for x, y, z in caps)


@glades
def choir_burnt():
    """What Burn it leaves of them."""
    for x, y, h in ((0, 0.45, 1.2), (-0.9, 0.3, 0.8), (0.93, 0.3, 0.95), (-0.37, -0.2, 0.5), (0.53, -0.25, 0.6), (1.18, -0.5, 0.3), (-1.18, -0.35, 0.35)):
        cone("char", (x, y, h / 2), 0.16 * h + 0.06, 0.08 * h + 0.03, h, rot=(0.05, 0.08 * x, 0), n=6)
        ball("ash", (x + 0.1, y - 0.1, 0.03), (0.3, 0.26, 0.05))


@glades
def choir_herbs():
    """A clump of the Herbs between them."""
    for i in range(7):
        a = i * 2.4
        cone("goods", (0.16 * math.cos(a), 0.16 * math.sin(a), 0.15), 0.07, 0, 0.32, rot=(-0.5 * math.sin(a), 0.5 * math.cos(a), 0), n=4)


@glades
def sleeper():
    """Somebody who heard the second verse. Nobody's Unit, sitting."""
    with dyed(side_color="wine"):
        someone(P["mushroom_choir"], -1.0, -0.95, 0.1, -0.25, reach=0.9, high=1.3, keep=lambda m, middle: m in ("skin", "wine", "canvas", "brown", "dark"))


# --- The King of Here --------------------------------------------------------------


def _toll(part):
    """0 is the gate with its fence, 1 the bars in it, 2 the throne."""
    def by(m, middle):
        king = middle.z > 2.86 and middle.y > 0.4 and math.hypot(middle.x, middle.y - 1.0) < 0.75 and m not in ("woodlight",) and not (m == "wine" and abs(middle.z - 3.8) < 0.02)
        king = king or m == "woodlight" and 0.45 < abs(middle.x) < 0.65 and middle.y < 1.0 and middle.z > 2.9
        guards = -1.4 < middle.y < -0.5 and abs(middle.x) > 1.55 and m not in ("bark", "lamp")
        if king or guards or middle.y < -1.3 or m == "lamp" and part != 0:
            return None
        of = 2 if middle.y > 0.5 else 1 if m in ("dark", "brass") and abs(middle.x) < 1.15 and middle.z < 2.9 and middle.y > -0.35 else 0
        return ((0, -1.4, 0) if of == 2 else (0, 0.2, 0)) if of == part else None

    with at(s=K), without(P, *NOBODY):
        picture(P["toll_king"], by)


@glades
def toll_gate():
    """A gate and three fence posts on each side, 3 by 1. That is the border."""
    _toll(0)


@glades
@pinned(0.0)
def toll_bars():
    """The bars of the gate. Whoever may pass, they go up by 1.4."""
    _toll(1)


@glades
def toll_throne():
    """The high chair on its platform, 2 by 1, seat at 2.1."""
    _toll(2)


@glades
def king():
    """King Osbert the Only. A Unit's size, with a crown."""
    someone(P["toll_king"], 0, 1.0, 2.82, -0.05, reach=0.95, keep=lambda m, middle: middle.z > 2.83 and middle.y < 1.3 and not (m == "wine" and middle.y > 1.2) and not (m == "woodlight" and middle.y > 0.9))


@glades
def king_subject():
    """One of his twelve, with a spear and a pot for a helmet. A Unit's size."""
    with at(s=K):
        human("skin", "canvas", "brown", (0.35, -0.3, 0.9), (-0.38, -0.35, 1.2), w=0.95, head=0.17, hz=1.65)
        box("brown", (0, 0, 0.84), (0.46, 0.33, 0.1))
        cone("steel", (0, -0.02, 1.8), 0.2, 0.1, 0.14, n=8)
        limb("wood", (-0.38, -0.35, 0), (-0.38, -0.35, 2.1), 0.03, n=4)
        cone("steel", (-0.38, -0.35, 2.22), 0.06, 0, 0.28, n=4)


# --- The Answering Well ------------------------------------------------------------


@glades
def answering_well():
    """The well, 2 by 2. What answers glows in it: its Lamp."""
    with at(s=K), without(P, *NOBODY):
        P["R"].seed("answering_well")
        picture(P["answering_well"], lambda m, middle: None if m in ("shaftgreen", "wine", "side_color") or m in ("canvas", "dark") and middle.z < 0.5 or m == "wood" and middle.x < -1.3 and middle.z < 0.5 else (0, 0, 0))


@glades
def well_lid():
    """Ten Stone and silence: it lies on the well."""
    for i in range(3):
        box("stonedark" if i % 2 else "stone", (-0.42 + i * 0.42, 0, 0.05), (0.4, 1.35 - 0.25 * (i != 1), 0.1), rot=(0, 0, 0.03 * i))
    box("stone", (0.1, 0.05, 0.17), (0.5, 0.4, 0.16), rot=(0, 0, 0.4), top=0.8)


@glades
def well_hat():
    """One hat in the row, for each Worker who answered."""
    cone("side_color", (0, 0, 0.015), 0.17, 0.155, 0.03, n=9)
    cone("side_color", (0, 0, 0.07), 0.11, 0.08, 0.1, n=8)


# --- The Long Walk Home ------------------------------------------------------------


@glades
def courier_ship():
    """A courier's ship, nose in the earth, on 6 by 4. The engine at its stern is apart. It lies along X, its nose at -X."""
    with at(0.1, 0, 0.42, r=0.06, tilt=(0.16, 0.13)):
        rings = ((-2.3, 0.1, 0), (-1.7, 0.42, 0.03), (-0.7, 0.62, 0.06), (0.7, 0.62, 0.08), (1.7, 0.5, 0.1))
        n = 9
        verts = [(x, r * 1.1 * math.cos(i * 2 * PI / n), z + r * 0.85 * math.sin(i * 2 * PI / n)) for x, r, z in rings for i in range(n)]
        for k, m in enumerate(("shipdark", "ship", "ship", "shipdark")):
            surface(m, verts[k * n:(k + 2) * n], [(i, n + i, n + (i + 1) % n, (i + 1) % n)[::-1] for i in range(n)])
        surface("dark", [(x, y, z) for x, y, z in verts[4 * n:]], [tuple(range(n))[::-1], tuple(range(n))])
        for x in (-0.7, 0.7):
            ring("shipred", (x, 0, 0.07), 0.6, 0.05, rot=(0, PI / 2, 0), n=10)
        # The cockpit and lights that still burn
        box("dark", (-1.35, 0, 0.42), (0.6, 0.5, 0.2), top=0.7)
        for x in (-0.25, 0.05, 0.35):
            for s in (-1, 1):
                box("glow_amber", (x, 0.58 * s, 0.32), (0.16, 0.12, 0.13), rot=(0.7 * s, 0, 0))
        # One wing left, one torn off, and a fin
        surface("shipred", [(-0.4, -0.6, 0), (0.7, -0.6, 0), (1.0, -1.7, 0.12), (0.45, -1.75, 0.12)], [(0, 1, 2, 3), (3, 2, 1, 0)])
        surface("shipred", [(0.0, 0.6, 0), (0.7, 0.6, 0), (0.6, 0.95, 0.03), (0.25, 0.85, 0.03)], [(3, 2, 1, 0), (0, 1, 2, 3)])
        surface("shipred", [(0.9, 0, 0.6), (1.65, 0, 0.55), (1.85, 0, 1.25), (1.5, 0, 1.25)], [(0, 1, 2, 3), (3, 2, 1, 0)])
        # The hold, open
        box("shipdark", (0.15, 0, 0.62), (0.9, 0.62, 0.06))
        box("black", (0.15, 0, 0.66), (0.76, 0.48, 0.02))
    surface("shipred", [(1.0, 1.7, 0.03), (2.0, 1.45, 0.03), (2.1, 1.85, 0.2), (1.5, 2.0, 0.12)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    rnd = random.Random(7)
    for i in range(11):
        t = i / 10
        for s in (-1, 1):
            if t > 0.12 or s > 0:
                x = -2.6 + 5.2 * t
                ball("earth", (x, s * (0.35 + 0.6 * min(1, t * 3)) + rnd.uniform(-0.05, 0.05), 0.05), (0.34, 0.26, rnd.uniform(0.15, 0.3) + 0.12 * (t < 0.2)), rot=(0, 0, x))


@glades
@pinned(0.0)
def courier_engine():
    """Its engine: a drum on 1 by 1 that glows, and ticks. Strong enough to be a Generator, light enough to carry."""
    limb("shipdark", (-0.35, 0, 0.42), (0.3, 0, 0.42), 0.36, 0.3, n=9)
    limb("glow_red", (0.3, 0, 0.42), (0.36, 0, 0.42), 0.24, n=9)
    for x in (-0.2, 0.05):
        ring("brass", (x, 0, 0.42), 0.36, 0.035, rot=(0, PI / 2, 0), n=9)
    for y in (-0.22, 0.22):
        box("dark", (0, y, 0.05), (0.6, 0.08, 0.1))
    limb("dark", (-0.1, 0, 0.75), (-0.1, 0, 0.92), 0.06, n=5)


@glades
def courier_cargo():
    """Sealed cargo, 1 by 1."""
    for x, y, z, s in ((-0.22, 0, 0, 0.42), (0.24, 0.08, 0, 0.38), (-0.02, 0.02, 0.41, 0.34)):
        box("ship", (x, y, z + s / 2), (s, s, s))
        box("shipred", (x, y, z + s / 2), (s * 1.04, s * 0.2, s * 1.04))
        box("goods", (x, y - s * 0.52, z + s * 0.5), (s * 0.4, 0.02, s * 0.3))
