"""What walks in a Map event: The Stalled Colossus, The Road Eater, The Walking Oak and the boars of The
Boar Year. See roster_events.py. As in glades_perilous.py, legs that move are apart."""

import math
import random

from build_models import COLORS, PI, box, cone, limb, path
from events_parts import P, events
from pictures import at, ball, dyed, picture, pinned, ring, without

COLORS.update({
    "worm": "8a6257", "wormlight": "a9897a", "fungusin": "7d4a50", "oak": "65784a", "oakdark": "4c6246", "boar": "5a4a3d", "boardark": "3c332c",
})


# --- The Stalled Colossus ----------------------------------------------------------

STEEL = 0.75  # It is as big as in the picture by this: 4.8 high on its knees, 6 on its feet.


def _of_knees(m, middle):
    """Its feet, shins, knees and thighs."""
    return abs(middle.x) < 1.6 and middle.y < 0 and middle.z < 2.6 and m in ("iron", "rust") or abs(abs(middle.x) - 1) < 0.2 and abs(middle.z - 2.1) < 0.1


def _colossus(m, middle):
    if m in ("woodlight", "side_color") or m == "black" and middle.z < 1 or m == "dark" and middle.x < -3:
        return None
    return (0, 0, 0)


@events
def colossus_stalled():
    """The machine on its knees, on 5 by 4. Its Lamp is the fire and its eye: dark when it is cold."""
    with at(s=STEEL), without(P, "patch", "guy"), dyed(flame="lamp_red"):
        picture(P["stalled_colossus"], _colossus)


@events
@pinned(0.0)
def colossus():
    """The same on its feet: without its legs, which are apart."""
    with at(0, 0, 1.0, s=STEEL), without(P, "patch", "guy"), dyed(flame="lamp_red"):
        picture(P["stalled_colossus"], lambda m, middle: None if _of_knees(m, middle) and middle.z < 2.9 else _colossus(m, middle))


def _colossus_leg(s):
    x = 0.8 * s
    path("rust", [(x, 0.4, 2.35), (x * 1.1, 0.1, 1.45), (x * 1.1, 0.3, 0.5)], 0.36, 0.3, n=8)
    ball("iron", (x * 1.1, 0.05, 1.45), 0.42, sub=1)
    box("iron", (x * 1.1, 0.05, 0.25), (0.95, 1.5, 0.5), top=0.85)


@events
@pinned(0.0)
def colossus_legs_a():
    """The left leg, which swings about 2.3 above the ground."""
    _colossus_leg(-1)


@events
@pinned(0.0)
def colossus_legs_b():
    _colossus_leg(1)


@events
def colossus_ladder():
    """The ladder to its boiler, 2.1 high."""
    for x in (-0.17, 0.17):
        limb("woodlight", (x, -0.4, 0), (x, 0.4, 2.1), 0.035, n=5)
    for i in range(7):
        limb("woodlight", (-0.18, -0.32 + 0.105 * i, 0.2 + 0.276 * i), (0.18, -0.32 + 0.105 * i, 0.2 + 0.276 * i), 0.026, n=4)


@events
def colossus_wreck():
    """120 Metal lying in somebody's yard, on 6 by 5: on its face, its head rolled away."""
    with at(0, 1.6, 0.9, tilt=(PI / 2 - 0.05, 0)), without(P, "patch", "guy"), at(s=STEEL):
        picture(P["stalled_colossus"], lambda m, middle: None if _colossus(m, middle) is None or _of_knees(m, middle) or m == "flame" or middle.z > 4.95 or middle.z < 2.0 and middle.y < 0.4 else (0, 0, -1.2))
    with at(-0.5, -2.3, 0.35, r=0.6, s=STEEL, tilt=(0.4, 0.5)):
        box("rust", (0, 0, 0), (1.05, 1.05, 0.9), top=0.82)
        box("iron", (0, -0.5, -0.33), (0.95, 0.35, 0.3))
        box("black", (0, -0.5, 0.08), (0.75, 0.08, 0.16))
    for s in (-1, 1):
        limb("rust", (0.7 * s, 1.6, 0.35), (0.9 * s, 2.5, 0.25), 0.32, 0.27, n=8)
        box("iron", (1.0 * s, 2.75, 0.4), (0.7, 0.4, 0.8), rot=(0, 0.2 * s, 0), top=0.85)


# --- The Road Eater ----------------------------------------------------------------


@events
@pinned(0.0)
def road_eater():
    """The worm out of its hole, 2.6 high over the road at -X; move it down by 3 to hide it. The Cart in its mouth is apart."""
    with at(-0.8, 0, 0, s=0.68), without(P, "patch", "guy", "crate", "wheel", "sack"):
        picture(P["road_eater"], lambda m, middle: (0, 0, 0) if m in ("worm", "wormlight", "black", "fungusin", "bone") or m == "stonedark" and middle.z > 0.5 else None)
    for z in (-0.5, -1.4, -2.3):
        limb("wormlight" if z == -1.4 else "worm", (0.12, 0.27, z + 0.55), (0.12, 0.27, z - 0.4), 0.68, 0.68, n=11)


# --- The Walking Oak ---------------------------------------------------------------

OAK_LEGS = (
    [(-0.3, -0.1, 2.3), (-1.3, -0.5, 2.0), (-1.9, -0.9, 0.9), (-2.4, -1.2, 0.1)], [(0.7, -0.4, 2.2), (1.3, -1.2, 1.6), (1.35, -1.55, 0.6), (1.7, -1.9, 0.1)],
    [(0.0, 0.6, 2.2), (-0.7, 1.2, 1.5), (-0.9, 1.6, 0.1)], [(1.0, 0.3, 2.3), (1.9, 0.6, 1.8), (2.3, 0.9, 0.8), (2.9, 1.0, 0.1)],
)
OAK = 0.72


def _is_root(m, middle):
    return m == "bark" and middle.z < 2.35 and math.hypot(middle.x - 0.35, middle.y - 0.1) > 0.35


@events
@pinned(0.0)
def walking_oak():
    """The oldest tree of the forest, 5.6 high, with lanterns: its Lamp. It walks on its roots, which are apart."""
    with at(-0.2, 0, 0, s=OAK), without(P, "patch", "guy"):
        picture(P["walking_oak"], lambda m, middle: None if _is_root(m, middle) or m == "dirt" else (0, 0, 0))


def _oak_roots(pair):
    with at(-0.2, 0, 0, s=OAK):
        for i, points in enumerate(OAK_LEGS):
            if (i in (0, 3)) != (pair == 0):
                continue
            path("bark", points, 0.42, 0.13, n=7)
            (x0, y0, _), (x, y, z) = points[-2:]
            t = math.atan2(y - y0, x - x0)
            for a in (-0.8, 0, 0.8):
                limb("bark", (x, y, z + 0.12), (x + 0.6 * math.cos(t + a), y + 0.6 * math.sin(t + a), 0.05), 0.11, 0.02, n=5)


@events
@pinned(0.0)
def walking_oak_legs_a():
    """Two roots that step together. They swing about 1.6 above the ground."""
    _oak_roots(0)


@events
@pinned(0.0)
def walking_oak_legs_b():
    _oak_roots(1)


@events
def oak_felled():
    """What it is when somebody fells it: 200 Wood, on 6 by 3."""
    rnd = random.Random(9)
    path("bark", [(2.2, 0, 0.5), (0.6, 0.1, 0.55), (-1.0, -0.1, 0.5)], 0.6, 0.38, n=9)
    limb("woodlight", (2.2, 0, 0.5), (2.24, 0, 0.5), 0.56, n=9)
    for a, b in (((-0.6, 0, 0.5), (-1.8, -0.9, 0.7)), ((-0.8, 0, 0.5), (-2.2, 0.6, 0.6)), ((0.2, 0.1, 0.6), (-0.4, 1.0, 1.1))):
        limb("bark", a, b, 0.2, 0.08)
    for x, y, r in ((-1.9, -0.95, 0.75), (-2.3, 0.5, 0.8), (-1.3, 0.1, 0.7), (-0.5, 1.05, 0.55)):
        ball("oak" if y > 0 else "oakdark", (x, y, r * 0.6), (r, r * 0.9, r * 0.65), rot=(0, 0, x), sub=1)
    cone("bark", (2.75, 0.75, 0.2), 0.62, 0.55, 0.4, n=9)
    cone("woodlight", (2.75, 0.75, 0.41), 0.52, 0.52, 0.03, n=9)
    for _ in range(5):
        box("woodlight", (2.5 + rnd.uniform(-0.3, 0.3), rnd.uniform(-0.6, 0.2), 0.03), (0.14, 0.07, 0.04), rot=(0, 0, rnd.random() * 3))


# --- The Boar Year -----------------------------------------------------------------


@events
@pinned(0.0)
def boar():
    """One of a great many, 0.7 high and 1.1 long: few triangles, for they come as a herd."""
    ball("boar", (0, 0.08, 0.42), (0.235, 0.45, 0.25), sub=1)
    ball("boardark", (0, -0.15, 0.52), (0.21, 0.27, 0.22))
    limb("boar", (0, -0.3, 0.45), (0, -0.62, 0.3), 0.16, 0.08, n=6)
    for i in range(4):
        cone("boardark", (0, -0.3 + 0.17 * i, 0.72 - 0.03 * i), 0.06, 0, 0.14, rot=(-0.5, 0, 0), n=4)
    for s in (-1, 1):
        cone("boardark", (0.12 * s, -0.33, 0.62), 0.05, 0, 0.13, rot=(0.2, 0.4 * s, 0), n=4)
        cone("bone", (0.08 * s, -0.58, 0.34), 0.022, 0, 0.12, rot=(0.3, 0.4 * s, 0), n=4)
    limb("boardark", (0, 0.5, 0.5), (0.05, 0.6, 0.35), 0.02, 0.012, n=4)


def _boar_legs(pair):
    for i, y in enumerate((-0.2, 0.32)):
        s = 1 if (i + pair) % 2 else -1
        limb("boardark", (0.12 * s, y, 0.35), (0.12 * s, y - 0.02, 0), 0.06, 0.035, n=5)


@events
@pinned(0.0)
def boar_legs_a():
    _boar_legs(0)


@events
@pinned(0.0)
def boar_legs_b():
    _boar_legs(1)


@events
def eaten_field():
    """What they leave of a cell of Berries or a farm. It gives more in the next cycle."""
    for i in range(4):
        for j in range(3):
            ball("dirt", (-0.36 + 0.24 * i, -0.3 + 0.3 * j, 0.01), (0.12, 0.13, 0.05), rot=(0, 0, i + j))
    for x, y, a in ((-0.2, 0.15, 0.6), (0.25, -0.2, 2.0), (0.1, 0.3, 1.2)):
        limb("leafdark", (x, y, 0.04), (x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), 0.1), 0.02, 0.008, n=4)
    ring("boardark", (0.3, 0.25, 0.03), 0.05, 0.03, n=6)
