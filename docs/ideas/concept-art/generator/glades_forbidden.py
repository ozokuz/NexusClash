"""The Forbidden Glades and who lives in them. See roster_glades.py; Ruins and Relics are in
glades_relics.py.

The Colony That Was You has no model of its own: it is the opener's own buildings, darkened.
"""

import math
import random

from build_models import COLORS, PI, box, cone, human, limb, path
from build_models import shard as crystal
from glades_parts import NOBODY, K, P, glades
from pictures import at, ball, dyed, picture, pinned, ring, surface, without

COLORS.update({
    "giant": "7d8080", "giantdark": "5a5e62", "giantlight": "999c9a", "turf": "50643f", "root": "57432f", "rootdark": "3f3228",
    "leaf": "5a7f45", "wine": "743b48", "bone": "cfc6ab", "husk": "6d6a55", "huskdark": "45443a", "prison": "a88a4e",
    "star_cold": "4a5568", "steel": "8f9ba3", "ash": "4d4845",
})


# --- The Old Shoulder --------------------------------------------------------------


def _is_wood(m, middle):
    """The platform, the Crystal and the crates of the picture."""
    far = math.hypot(middle.x, middle.y * 1.5) > 5.9
    return far or m in ("wood", "woodlight", "bark", "mist", "steel", "lamp_blue")


def _pine(x, y, z, h):
    for i in range(3):
        cone("pine", (x, y, z + h * (0.2 + 0.26 * i)), h * (0.3 - 0.07 * i), 0.02, h * 0.42, n=6)


@glades
def giant_asleep():
    """The giant on his side, 7 by 5 and 3 high, with a wood on his back. His Lamp is the eye that is not quite shut."""
    with at(0, 0.3, 0, s=K), without(P, "crew", "lampman", "slab", "tufts", "light", "crate", "pine"), dyed(grass="turf", stone="giant", stonedark="giantdark", stonelight="giantlight"):
        P["R"].seed("old_shoulder")
        picture(P["old_shoulder"], lambda m, middle: None if _is_wood(m, middle) else (0, 0, 0))
    for x, y, z, h in ((-1.8, 0.45, 2.05, 1.0), (0.4, 1.5, 2.6, 1.3), (2.2, 1.3, 2.4, 1.5), (1.4, 2.0, 2.3, 1.7), (2.9, 1.7, 1.5, 1.4)):
        _pine(x, y, z, h)


@glades
def giant_crystals():
    """The Crystal in his spine: smaller with each load. They stand at the origin."""
    for x, y, r, h, t in ((-0.35, 0, 0.17, 0.95, -0.15), (0, 0.12, 0.22, 1.35, 0.05), (0.32, -0.02, 0.16, 0.85, 0.2), (-0.62, 0.2, 0.12, 0.6, -0.3), (0.6, 0.2, 0.12, 0.65, 0.3)):
        crystal("crystalglow", (x, y, h * 0.3), r, h, rot=(0.1, t, 0))


@glades
def giant_ladder():
    """The miners' platform with its ladder: 2.1 high, on 2 by 1."""
    with at(-0.7, 0.65, 0, s=K), without(P, "crew", "lampman", "slab", "tufts", "light", "crate"):
        P["R"].seed("old_shoulder")
        picture(P["old_shoulder"], lambda m, middle: (0, 0, 0) if m in ("wood", "woodlight", "bark") and abs(middle.x) < 2.4 and middle.y < 0 and not (m == "woodlight" and middle.z > 3.6) else None)


@glades
def giant_chains():
    """Two chains over him from peg to peg along Y, 5.6 long: Chain it down."""
    for x in (-0.9, 0.9):
        points = [(x, -2.7, 0.15), (x, -1.9, 1.6), (x, -0.8, 2.75), (x, 0.6, 3.0), (x, 1.8, 2.3), (x, 2.7, 0.15)]
        for a, b in zip(points, points[1:]):
            _chain(a, b, "steel", 0.58)
        for y in (-2.7, 2.7):
            box("side_color", (x, y, 0.18), (0.36, 0.36, 0.36), top=0.7)


HIP = 2.7


def _leg(s):
    path("giant", [(0.95 * s, 0, HIP), (1.1 * s, -0.25, 1.5), (1.05 * s, 0.05, 0.4)], 0.62, 0.5, n=7)
    box("giantdark", (1.05 * s, -0.25, 0.25), (1.2, 1.7, 0.5), top=0.8)
    ball("turf", (1.05 * s, -0.5, 0.5), (0.45, 0.5, 0.12))


@glades
@pinned(0.0)
def giant():
    """The same giant on his feet, 7 high: he walks straight ahead. His legs are apart."""
    box("giantdark", (0, 0.1, 2.75), (2.5, 1.7, 1.0), top=1.15)
    box("giant", (0, 0.15, 4.1), (3.1, 2.1, 2.1), top=1.2)
    ball("turf", (0, 0.75, 4.9), (2.0, 1.25, 1.1), sub=2)
    with at(0, -0.75, 5.75):
        box("giant", (0, 0, 0), (2.0, 1.6, 2.1), top=0.85)
        box("giantlight", (0, -0.85, 0.45), (1.9, 0.4, 0.35), top=0.9)
        box("giantlight", (0, -0.98, -0.05), (0.42, 0.45, 0.9), top=0.6)
        for s in (-1, 1):
            box("glow_amber", (0.52 * s, -0.83, 0.12), (0.42, 0.1, 0.17))
            ball("giant", (1.05 * s, 0.1, 0), (0.25, 0.35, 0.45))
        box("giantdark", (0, -0.82, -0.6), (1.1, 0.14, 0.12))
        ball("turf", (0, 0.1, 1.0), (1.0, 0.8, 0.28))
    for s in (-1, 1):
        ball("giantlight", (2.05 * s, 0.1, 4.75), (0.75, 0.75, 0.65))
        path("giant", [(2.1 * s, 0.1, 4.7), (2.55 * s, 0, 3.2), (2.4 * s, -0.5, 1.9)], 0.5, 0.42, n=7)
        box("giantlight", (2.4 * s, -0.62, 1.55), (0.8, 0.9, 0.7), top=0.85)
        for i in range(3):
            limb("giantlight", (2.4 * s + (i - 1) * 0.25, -0.9, 1.3), (2.4 * s + (i - 1) * 0.25, -0.95, 0.85), 0.13, 0.1, n=5)
    for x, y, z, h in ((-0.9, 1.0, 5.6, 1.5), (0.8, 1.3, 5.6, 1.2), (0.1, 1.6, 5.3, 1.7)):
        _pine(x, y, z, h)
    for x, z, h in ((-0.35, 4.6, 0.9), (0.25, 4.3, 1.1), (0.6, 5.0, 0.7)):
        crystal("crystalglow", (x, 1.85, z), 0.17, h, rot=(-0.9, 0.2 * x, 0))


@glades
@pinned(0.0)
def giant_legs_a():
    _leg(-1)


@glades
@pinned(0.0)
def giant_legs_b():
    _leg(1)


# --- The Chained Star --------------------------------------------------------------


def _chain(a, b, m="rust", link=0.32):
    """Links in a straight row."""
    n = max(2, round(math.dist(a, b) / link))
    d = [(q - p) / n for p, q in zip(a, b)]
    turn, climb = math.atan2(d[1], d[0]), math.atan2(d[2], math.hypot(d[0], d[1]))
    for i in range(n):
        here = [p + v * (i + 0.5) for p, v in zip(a, d)]
        with at(*here, r=turn, tilt=(0, -climb)), at(tilt=(PI / 2 * (i % 2), 0)):
            ring(m, (0, 0, 0), link * 0.52, 0.045, n=6)


STAR = 3.0


@glades
@pinned(1.1)
def star():
    """The star about its own middle, 2.2 across: it turns and beats. Its Lamp is all of it."""
    rnd = random.Random(26)
    ball("star", (0, 0, 0), 0.78, sub=2)
    for _ in range(14):
        a, b = rnd.uniform(0, 6.28), rnd.uniform(-1.3, 1.3)
        d = (math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b))
        limb("star", [0.7 * v for v in d], [rnd.uniform(0.9, 1.1) * v for v in d], 0.13, 0, n=4)


@glades
@pinned(1.1)
def star_rings():
    """The two rings the chains hold."""
    ring("dark", (0, 0, 0), 1.02, 0.07, (0.45, 0.25, 0), 16)
    ring("dark", (0, 0, 0), 1.02, 0.07, (1.2, -0.5, 0.4), 16)


@glades
def star_cold():
    """Its cold heart, 0.6 high, when it was put out: as good as a Nexus Core."""
    ball("star_cold", (0, 0, 0.3), (0.28, 0.28, 0.3), sub=1)
    for i in range(3):
        ball("crystalglow", (0.2 * math.cos(i * 2.1), 0.2 * math.sin(i * 2.1), 0.33), (0.1, 0.1, 0.12))


@glades
def star_anchor():
    """One of four, on 1 by 1 and 1.7 high."""
    box("rockdark", (0, 0, 0.18), (1.05, 1.05, 0.36), top=0.85)
    box("rock", (0, 0, 0.8), (0.6, 0.6, 1.15), top=0.7)
    box("dark", (0, 0, 1.3), (0.52, 0.52, 0.14))
    ring("rust", (0, 0, 1.52), 0.17, 0.05, (PI / 2, 0, 0.7), 8)
    box("glow_amber", (0, -0.28, 0.8), (0.08, 0.05, 0.45))


@glades
@pinned(0.0)
def star_chain():
    """From an anchor at the origin up to the star, which stands 3.6 to -Y."""
    _chain((0, -0.1, 1.5), (0, -2.65, 2.65))


@glades
def star_chain_loose():
    """The same when it let go: it lies before its anchor, to -Y."""
    for i in range(6):
        ring("rust", (0.1 * (-1) ** i, -0.7 - i * 0.24, 0.07), 0.16, 0.04, (0.2 * (i % 3), 0.2, i), 6)


@glades
def star_ground():
    """The burnt ground on 8 by 8, and dead trees that lean away from it."""
    rnd = random.Random(4)
    n = 16
    surface("char", [(0, 0, 0.02)] + [(math.cos(i * 2 * PI / n) * rnd.uniform(1.6, 2.3), math.sin(i * 2 * PI / n) * rnd.uniform(1.6, 2.3), 0.01) for i in range(n)],
            [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
    for i in range(12):
        if i % 3 == 1:
            continue
        a, r, h = i * PI / 6 + 0.26, rnd.uniform(3.2, 3.5), rnd.uniform(1.3, 2.2)
        c, s = math.cos(a), math.sin(a)
        limb("char", (r * c, r * s, 0), ((r + 0.25) * c, (r + 0.25) * s, h), 0.11, 0.03, n=5)
        for k, t in ((0.5, 0.5), (0.7, -0.45)):
            limb("char", ((r + 0.25 * k) * c, (r + 0.25 * k) * s, h * k), ((r + 0.4) * math.cos(a + t * 0.25), (r + 0.4) * math.sin(a + t * 0.25), h * (k + 0.3)), 0.05, 0.015, n=4)


# --- The Door That Knocks ----------------------------------------------------------

LEAN = 0.38  # The door lies back by 22 degrees.


def _door(part):
    """0 is the rock with the frame, 1 the leaf, 2 one lock."""
    with at(0, 0, 0, s=K, tilt=(-LEAN if part == 0 else 0, 0)):
        if part == 0:
            limb("rockdark", (0, 0.1, 1.95), (0, 0.55, 1.95), 2.15, n=16)
            limb("black", (0, 0.06, 1.95), (0, 0.12, 1.95), 1.8, n=16)
            for i in range(16):
                a = i * PI / 8
                box("dark", (2.0 * math.cos(a), 0.02, 1.95 + 2.0 * math.sin(a)), (0.3, 0.26, 0.42), rot=(0, -a, 0))
        elif part == 1:
            limb("steel", (0, -0.12, 1.95), (0, 0.06, 1.95), 1.78, n=16)
            limb("dark", (0, -0.17, 1.95), (0, -0.1, 1.95), 1.3, n=16)
            limb("steel", (0, -0.22, 1.95), (0, -0.15, 1.95), 1.17, n=16)
            for x, z, r in ((0.35, 2.45, 0.33), (-0.45, 2.2, 0.26), (0.1, 1.5, 0.3), (0.6, 1.75, 0.18)):
                ball("steel", (x, -0.2, z), (r * 1.15, 0.16, r * 1.15))
        else:
            box("dark", (0, -0.2, 0), (0.62, 0.3, 0.62))
            limb("brass", (0, -0.32, 0), (0, -0.42, 0), 0.22, n=8)
            limb("glow_red", (0, -0.4, 0), (0, -0.46, 0), 0.12, n=7)


@glades
def knocking_door_rock():
    """The rock and the round frame, on 4 by 3 and 2.6 high. The leaf and the locks are apart."""
    for x, y, r in ((-2.0, 1.0, 1.3), (2.0, 1.0, 1.4), (0, 2.6, 1.9), (-2.4, 0, 0.7), (2.5, -0.1, 0.75), (-0.9, 2.6, 1.7), (1.1, 2.5, 1.8)):
        ball("rockdark" if x < 0 else "rock", (x * K, y * K, r * 0.45 * K), (r * K, r * 0.85 * K, r * 0.9 * K), rot=(x, y, r), sub=1)
    _door(0)


@glades
@pinned(0.0)
def knocking_door():
    """The leaf, dented from inside, upright: it swings about its left edge, x = -1.1."""
    _door(1)


@glades
@pinned(0.3)
def door_lock():
    """One of three. Its Lamp is dark when it is open."""
    _door(2)


@glades
@pinned(0.0)
def door_weld():
    """Two beams across it, for good: Weld it shut. In the plane of the leaf."""
    for s in (-1, 1):
        box("rust", (0, -0.3, 1.2), (2.7, 0.12, 0.26), rot=(0, 0.6 * s, 0))
    box("side_color", (0, -0.4, 1.2), (0.4, 0.06, 0.4))


@glades
@pinned(0.0)
def warden():
    """A machine that thanks you and guards a building: 2 high. Its Lamp is its face."""
    box("dark", (0, 0, 1.0), (0.55, 0.45, 0.35))
    cone("steel", (0, 0, 1.45), 0.35, 0.5, 0.65, n=8)
    ring("brass", (0, 0, 1.7), 0.47, 0.05, n=10)
    ball("steel", (0, 0, 1.85), (0.33, 0.33, 0.26))
    limb("dark", (0, -0.24, 1.85), (0, -0.34, 1.85), 0.15, n=8)
    limb("glow_amber", (0, -0.33, 1.85), (0, -0.37, 1.85), 0.1, n=8)
    for s in (-1, 1):
        ball("dark", (0.55 * s, 0, 1.6), 0.18)
        path("steel", [(0.58 * s, 0, 1.55), (0.68 * s, -0.05, 1.1), (0.62 * s, -0.35, 0.8)], 0.1, 0.08, n=6)
    box("brass", (0.62, -0.45, 1.0), (0.09, 0.09, 1.7))
    cone("steel", (0.62, -0.45, 1.98), 0.14, 0, 0.32, n=4)
    box("steel", (-0.66, -0.45, 0.95), (0.6, 0.1, 0.85), rot=(0, 0, 0.2), top=0.8)


def _warden_leg(s):
    path("steel", [(0.2 * s, 0, 0.9), (0.24 * s, -0.08, 0.5), (0.22 * s, 0.02, 0.1)], 0.11, 0.09, n=6)
    box("dark", (0.22 * s, -0.06, 0.06), (0.24, 0.4, 0.12))


@glades
@pinned(0.0)
def warden_legs_a():
    _warden_leg(-1)


@glades
@pinned(0.0)
def warden_legs_b():
    _warden_leg(1)


@glades
def husk():
    """One of ten hungry things: a dry skin that runs bent. A Unit's size."""
    with at(s=K):
        limb("huskdark", (0.14, 0.12, 0.8), (0.2, -0.05, 0.05), 0.08, 0.05, n=5, mir=True)
        path("husk", [(0, 0.15, 0.8), (0, 0.05, 1.15), (0, -0.25, 1.4)], 0.17, 0.2, n=6)
        for i in range(3):
            ring("huskdark", (0, 0.08 - 0.09 * i, 0.98 + 0.13 * i), 0.19, 0.025, (0.5, 0, 0), 7)
        ball("husk", (0, -0.45, 1.5), (0.17, 0.22, 0.18))
        ball("black", (0, -0.62, 1.44), (0.1, 0.08, 0.11))
        for s in (-1, 1):
            ball("glow_green", (0.08 * s, -0.62, 1.58), 0.035)
            path("huskdark", [(0.2 * s, -0.2, 1.35), (0.42 * s, -0.45, 1.05), (0.25 * s, -0.85, 1.0)], 0.06, 0.04, n=5)
            for a in (-0.08, 0, 0.08):
                limb("bone", (0.25 * s + a, -0.85, 1.0), (0.24 * s + a * 1.4, -1.03, 0.94), 0.02, 0.004, n=4)


@glades
def prisoner():
    """Who knows where all Relics are: with a beard and one end of a chain. A Unit's size."""
    with at(s=K):
        human("skin", "prison", "prison", (0.38, -0.3, 0.95), (-0.38, -0.3, 0.95), w=0.9, head=0.17, hz=1.64)
        for z in (0.95, 1.2):
            box("bone", (0, 0, z), (0.42, 0.3, 0.09), top=1.05)
        cone("bone", (0, -0.17, 1.38), 0.02, 0.15, 0.46, rot=(-0.15, 0, 0), n=6)
        for i in range(4):
            ring("dark", (0.24 + 0.14 * i, 0.1 + 0.05 * i, 0.05), 0.09, 0.025, (0.3 * i, 0, i), 6)


# --- Where It Is Later -------------------------------------------------------------


def _later(keep):
    with at(0, -0.1, 0, s=K), without(P, *NOBODY, "place", "rock"):
        picture(P["where_it_is_later"], lambda m, middle: (0, 0, 0) if keep(m, middle) else None)


def _hand(m, middle):
    return m == "dark" and middle.z > 2 or m == "brass" and math.hypot(middle.x, middle.z - 2.25) < 0.1


@glades
def later_clock():
    """The stone clock, 4 by 2 and 3.4 high, between a tree in leaf and the same tree dead. You walk through it."""
    _later(lambda m, middle: not _hand(m, middle) and m not in ("shaft", "lamp_violet", "bone"))


@glades
@pinned(0.0)
def later_hand_long():
    """Up at 0, turned about Z at its centre."""
    limb("dark", (0, 0, 0), (0, 0, 0.85), 0.05, 0.015, n=5)
    ball("brass", (0, -0.03, 0), 0.09)


@glades
@pinned(0.0)
def later_hand_short():
    limb("dark", (0, 0, 0), (0, 0, 0.6), 0.055, 0.025, n=5)


@glades
@pinned(1.1)
def later_time():
    """What is in the ring while time runs: a Lamp about its middle, turned about Z. Hide it to see through."""
    for i in range(3):
        a = i * 2 * PI / 3
        points = [(r * math.cos(a + r * 1.9), 0, r * math.sin(a + r * 1.9)) for r in (0.12, 0.35, 0.6, 0.85, 1.02)]
        path("glow_violet", points, 0.05, 0.02, n=4)
    for i in range(9):
        a = i * 2 * PI / 9
        ball("glow_violet", (0.75 * math.cos(a), 0.04, 0.75 * math.sin(a)), 0.035)


@glades
def old_worker():
    """Who walked in this morning. A Unit's size, with a beard and a stick."""
    with at(s=K):
        human("skin", "canvas", "brown", (0.35, -0.5, 1.05), (-0.35, -0.2, 0.8), w=0.9, head=0.17, hz=1.62)
        cone("bone", (0, -0.17, 1.36), 0.02, 0.14, 0.48, rot=(-0.15, 0, 0), n=6)
        ball("bone", (0, 0.04, 1.72), (0.17, 0.17, 0.12))
        limb("woodlight", (0.35, -0.52, 0), (0.35, -0.5, 1.15), 0.03, n=5)


# --- The Green Heart ---------------------------------------------------------------


def _heart(heart):
    def by(m, middle):
        inner = m == "lamp_green" or m == "leafdark" and math.hypot(middle.x, middle.y - 0.2) < 0.9 and 1.4 < middle.z < 3.3
        return None if m == "shaftgreen" or inner != heart else (0, -0.2, -2.3) if heart else (0, -0.2, 0)

    with at(s=K), without(P, *NOBODY, "place"):
        P["R"].seed("green_heart")
        picture(P["green_heart"], by)


@glades
def green_heart_cage():
    """The roots that hold it, on 4 by 4 and 2.7 high."""
    _heart(False)


@glades
@pinned(0.8)
def green_heart():
    """The heart about its own middle: scale it up and down by a tenth for its beat. Its Lamp is dark when it is dead."""
    _heart(True)


# --- The Empty Court ---------------------------------------------------------------


@glades
def court_floor():
    """Two round steps, 4 by 4, with papers on them."""
    cone("stonedark", (0, 0, 0.06), 1.95, 1.9, 0.12, n=16)
    cone("rock", (0, 0.05, 0.16), 1.7, 1.66, 0.09, n=16)
    for x, y, r in ((0.45, -0.95, 0.4), (-0.1, -0.85, 1.7), (0.3, -0.7, 2.6)):
        box("bone", (x, y, 0.215), (0.15, 0.19, 0.01), rot=(0, 0, r))


@glades
def court_chair():
    """The ordinary wooden chair that is empty."""
    with at(s=0.7):
        box("woodlight", (0, 0, 0.45), (0.75, 0.7, 0.12))
        box("woodlight", (0, 0.33, 1.05), (0.75, 0.1, 1.3), top=0.85)
        for x in (-0.32, 0.32):
            for y in (-0.29, 0.29):
                limb("wood", (x, y, 0), (x, y, 0.45), 0.045, n=4)


@glades
def juror():
    """One of seven on a stone seat, 1.5 high with the head, which is apart."""
    with at(s=K):
        box("stonedark", (0, 0.2, 0.5), (0.85, 0.85, 1.0))
        box("stonedark", (0, 0.55, 1.4), (0.85, 0.2, 1.9), top=0.85)
        box("stone", (0, 0.1, 1.45), (0.62, 0.42, 1.0), top=1.15)
        box("stone", (0, -0.25, 0.98), (0.6, 0.7, 0.28))
        box("stone", (0, -0.55, 0.55), (0.55, 0.24, 0.75))
        cone("stonelight", (0, 0.05, 2.02), 0.34, 0.2, 0.22, n=7)
        path("stone", [(0.4, 0.1, 1.8), (0.46, -0.15, 1.35), (0.3, -0.45, 1.2)], 0.11, 0.09, n=5, mir=True)


def _juror_head(look):
    with at(s=K):
        ball("stonelight", (0, 0, 0.17), (0.2, 0.21, 0.25))
        if look == 0:
            cone("stone", (0, 0.03, 0.38), 0.3, 0.05, 0.45, n=6)
        elif look == 1:
            path("stonelight", [(0.13, 0, 0.32), (0.4, 0, 0.62), (0.34, -0.05, 0.92)], 0.055, 0.02, n=5, mir=True)
        else:
            box("stone", (0, 0.02, 0.4), (0.42, 0.36, 0.12))
        for s in (-1, 1):
            ball("glow_amber", (0.08 * s, -0.19, 0.19), 0.04)


@glades
@pinned(0.1)
def juror_head_a():
    """All heads turn about Y to whoever steps before the chair. The Lamp is their eyes."""
    _juror_head(0)


@glades
@pinned(0.1)
def juror_head_b():
    _juror_head(1)


@glades
@pinned(0.1)
def juror_head_c():
    _juror_head(2)
