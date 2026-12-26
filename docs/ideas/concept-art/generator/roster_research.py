"""What Long Combined studies with and what its technologies build. See rosters.py.

The study buildings follow their pictures in docs/ideas/modes/art/research/models.py, made again at
the size of the game and for its camera. The buildings of the technologies have only an icon there,
so their look starts here. Nobody stands in them. What moves, or is shown and hidden, is a model of
its own, @pinned when it turns or hangs: see roster_colony.py.
"""

import math
import random

import bpy
import build_models
from build_models import COLORS, GLOW, PI

_others = dict(build_models.MODELS)
import roster_colony  # noqa: E402
from roster_colony import band, grounded, lit, pinned  # noqa: E402
from roster_logistics import (  # noqa: E402
    P, _barrel, _crate, _sack, at, ball, box, cone, limb, path, prism, ring, roof, surface,
)

# The parts above came with models of their own, which stay in colony.blend and logistics.blend.
build_models.MODELS.clear()
build_models.MODELS.update(_others)
shard, wheel = P["shard"], P["wheel"]

COLORS.update({
    "paper": "d8cfb6", "ink": "4b4a50", "board": "2f3a35", "brass": "9a7a42",
    "book1": "7a4540", "book2": "486072", "book3": "66704a", "book4": "8f794f",
})
BOOKS = ("book1", "book2", "book3", "book4")


def research(make):
    """Registers the decorated function as research_<its name>."""
    build_models.MODELS[f"research_{make.__name__}"] = (make, None)
    return make


# --- Study buildings ----------------------------------------------------------------


def _books(x, y, z, w, h=0.2, seed=1, d=0.12):
    """A row of books that stand along x."""
    rnd, q = random.Random(seed), 0.0
    while q < w - 0.05:
        b = rnd.uniform(0.06, 0.1)
        tall = h * rnd.uniform(0.75, 1)
        box(rnd.choice(BOOKS), (x - w / 2 + q + b / 2, y, z + tall / 2), (b - 0.012, d, tall))
        q += b


def _pile(x, y, z, n=3, r=0.0):
    """Books that lie on each other."""
    for k in range(n):
        box(BOOKS[(k + n) % 4], (x, y, z + 0.03 + k * 0.06), (0.24 - 0.02 * k, 0.17, 0.052), (0, 0, r + 0.35 * k))


def _desk(x, y, r=0.0, z=0.12):
    """A desk whose reader sits behind it, at +y, with papers, books and a lamp."""
    with at(x, y, z, r):
        box("plank", (0, 0, 0.42), (1.1, 0.52, 0.06))
        for s in (-1, 1):
            box("timberdark", (0.47 * s, 0, 0.2), (0.07, 0.42, 0.4))
        for dx, dy, q in ((0.02, -0.06, 0.2), (0.12, 0.08, -0.3), (-0.13, 0.1, 0.5)):
            box("paper", (dx, dy, 0.46), (0.2, 0.26, 0.02), (0, 0, q))
        _pile(-0.38, 0.05, 0.45, 3)
        cone("iron", (0.4, 0.05, 0.47), 0.07, 0.05, 0.04, n=7)
        limb("iron", (0.4, 0.05, 0.47), (0.4, 0.05, 0.66), 0.02, n=4)
        ball("lamp", (0.4, 0.05, 0.71), 0.075, sub=1)
        # The bench
        box("timber", (0, 0.44, 0.24), (0.8, 0.2, 0.05))
        for s in (-1, 1):
            box("timberdark", (0.33 * s, 0.44, 0.11), (0.06, 0.16, 0.22))


def _open_book(x, y, z, s=1.0, tilt=0.55):
    """The sign of every place of study: an open book to the front and one to the back, that lean
    on each other so that the camera reads them from either side."""
    for turn in (0, PI):
        with at(x, y, z, turn, s), at(0, -0.21, 0, tilt=(-tilt, 0)):
            for q in (-1, 1):
                box("side_color", (0.3 * q, 0.035, 0), (0.64, 0.05, 0.76), (0, 0, -0.2 * q))
                box("paper", (0.29 * q, -0.02, 0), (0.52, 0.07, 0.62), (0, 0, -0.2 * q))
                for k in range(4):
                    box("ink", (0.29 * q, -0.065, 0.2 - k * 0.13), (0.36 - 0.08 * (k == 3), 0.02, 0.035), (0, 0, -0.2 * q))


@research
def study_hall():
    """A small timber hall under a shed roof, with two desks on the deck before it. 4 by 3."""
    box("stonedark", (0, 0, 0.05), (3.8, 2.8, 0.1))
    for i in range(9):
        box("plank" if i % 2 else "timber", (0, -1.2 + i * 0.3, 0.11), (3.66, 0.28, 0.05))
    # The hall: plaster in a frame, open to the front, with its books along the back of the opening
    box("plaster", (0, 1.12, 0.72), (3.3, 0.24, 1.2))
    for s in (-1, 1):
        box("plaster", (1.58 * s, 0.62, 0.72), (0.16, 1.2, 1.2))
        for y in (0.03, 1.2):
            high = 1.5 if y < 1 else 1.2
            box("timberdark", (1.6 * s, y, 0.11 + high / 2), (0.15, 0.13, high))
    box("timberdark", (0, 0.03, 1.56), (3.36, 0.14, 0.12))
    box("timberdark", (0, 0.03, 0.86), (0.13, 0.13, 1.5))
    box("timberdark", (0, 0.72, 0.78), (3.0, 0.5, 1.3))
    for k in range(3):
        box("timber", (0, 0.44, 0.24 + k * 0.4), (3.0, 0.2, 0.04))
        for s in (-1, 1):
            _books(0.76 * s, 0.42, 0.26 + k * 0.4, 1.36, 0.29, 3 * k + s)
    # The roof falls to the back
    slope = math.atan2(0.45, 1.5)
    with at(0, 0.62, 1.56, tilt=(-slope, 0)):
        box("slate", (0, 0, 0), (3.7, 1.66, 0.09))
        for x in (-1.2, 0, 1.2):
            box("slatelight", (x, 0, 0.06), (0.07, 1.68, 0.05))
        box("side_color", (-0.6, 0, 0.055), (0.56, 1.7, 0.04))
    for i in range(9):
        x = -1.62 + i * 0.405
        surface("side_color", [(x - 0.19, -0.2, 1.8), (x + 0.19, -0.2, 1.8), (x, -0.24, 1.5)], [(0, 1, 2), (2, 1, 0)])
    # The stove
    limb("iron", (1.3, 0.95, 1.2), (1.3, 0.95, 2.5), 0.09, n=8)
    cone("iron", (1.3, 0.95, 2.56), 0.18, 0.04, 0.12, n=8)
    lit(-0.9, 1.25, 0.8, 0.5, 0.4, PI)
    lit(0.7, 1.25, 0.8, 0.5, 0.4, PI)
    for s in (-1, 1):
        lit(1.67 * s, 0.65, 0.85, 0.46, 0.4, s * PI / 2)
    # The sign
    for x in (0.38, 0.82):
        limb("timberdark", (x, 0.2, 1.4), (x, 0.2, 2.1), 0.035, n=4)
    _open_book(0.6, 0.2, 2.16, 0.95)
    # Desks, and a board with what is being studied
    _desk(-1.05, -0.78)
    _desk(0.4, -0.78)
    with at(1.52, -0.86, 0.12, -0.5):
        for s in (-1, 1):
            limb("timber", (0.27 * s, 0, 0), (0.24 * s, 0.1, 1.0), 0.03, n=4)
            limb("timber", (0.24 * s, 0.4, 0), (0.24 * s, 0.1, 1.0), 0.025, n=4)
        with at(0, 0.03, 0.66, tilt=(-0.12, 0)):
            box("board", (0, 0, 0), (0.62, 0.05, 0.56))
            for k in range(3):
                box("paper", (-0.05, -0.035, 0.15 - k * 0.14), (0.4 - 0.1 * (k % 2), 0.02, 0.035))
    # The post of the bell that rings for a Breakthrough
    limb("timber", (-1.78, -1.25, 0.1), (-1.78, -1.25, 1.75), 0.05, n=5)
    limb("timber", (-1.78, -1.25, 1.68), (-1.4, -1.25, 1.68), 0.04, n=5)


def _clock(x, y, z, r, turn=0.0):
    """The face of a clock, whose hands are a model of their own at the front."""
    with at(x, y, z, turn):
        limb("timberdark", (0, 0.03, 0), (0, -0.05, 0), r * 1.16, n=16)
        limb("bone", (0, -0.05, 0), (0, -0.07, 0), r, n=16)
        for k in range(12):
            a = k * PI / 6
            box("ink", (r * 0.82 * math.sin(a), -0.075, r * 0.82 * math.cos(a)), (0.03, 0.02, 0.07), (0, a, 0))


@research
def great_study_hall():
    """A stone hall with a second floor and a clock over the door, on the ground of the Study Hall. 4 by 3."""
    box("stonedark", (0, 0.1, 0.09), (3.8, 2.6, 0.18))
    box("stone", (0, 0.2, 0.8), (3.5, 2.1, 1.3))
    box("stonelight", (0, 0.2, 1.47), (3.62, 2.22, 0.1))
    box("plaster", (0, 0.2, 1.95), (3.4, 2.0, 0.9))
    for x in (-1.7, -0.85, 0.85, 1.7):
        for y in (-0.81, 1.21):
            box("stonelight", (x, y * 1.05 - 0.01, 0.8), (0.16, 0.1, 1.3))
            box("timberdark", (x, y, 1.95), (0.11, 0.08, 0.9))
    for s in (-1, 1):
        box("timberdark", (1.71 * s, 0.2, 1.95), (0.06, 0.11, 0.9))
        for y in (-0.4, 0.75):
            lit(1.77 * s, y, 0.85, 0.42, 0.86, s * PI / 2, "stonedark")
            lit(1.71 * s, y, 1.98, 0.4, 0.42, s * PI / 2)
    # Tall windows, with the shelves dark against the light
    for x in (-1.28, 1.28):
        for y, turn in ((-0.86, 0), (1.26, PI)):
            with at(x, y, 0.84, turn):
                box("stonedark", (0, 0, 0), (0.74, 0.06, 1.02))
                box("lamp", (0, -0.03, 0), (0.62, 0.04, 0.9))
                for k in range(3):
                    box("timberdark", (0, -0.06, -0.38 + k * 0.29), (0.62, 0.03, 0.035))
                    _books(0, -0.06, -0.37 + k * 0.29, 0.5, 0.17, 7 * k + 2, 0.03)
            lit(x, y * 0.95 + 0.02, 1.98, 0.56, 0.44, turn)
    lit(0, 1.27, 0.84, 0.5, 0.86, PI, "stonedark")
    lit(0, 1.21, 1.98, 0.5, 0.44, PI)
    prism("plaster", (0, 0.2, 2.38), (3.34, 1.96, 0.95))
    roof("slate", 0, 0.2, 2.36, 3.4, 2.0, 1.0, 0.1, 0.2, ribs=2)
    band(-1.12, 0.2, 2.36, 2.0, 1.0, 0.2, 0.4)
    for x in (-0.62, 1.55):
        box("stone", (x, 0.55, 3.25), (0.34, 0.34, 0.8))
        box("stonedark", (x, 0.55, 3.66), (0.44, 0.44, 0.1))
        box("black", (x, 0.55, 3.72), (0.22, 0.22, 0.03))
    _open_book(0.98, 0.2, 3.66, 0.8)
    # The tower, its clock on both sides and the belfry under its spire
    box("stone", (0, -0.86, 1.75), (0.96, 0.7, 3.2))
    box("stonelight", (0, -0.86, 3.38), (1.06, 0.8, 0.1))
    for s in (-1, 1):
        box("stonelight", (0.45 * s, -1.21, 1.75), (0.13, 0.08, 3.16))
        for y in (-1.14, -0.58):
            limb("timberdark", (0.42 * s, y, 3.4), (0.42 * s, y, 3.95), 0.05, n=4)
    _clock(0, -1.22, 2.72, 0.36)
    _clock(0, -0.5, 3.0, 0.28, PI)
    box("side_color", (0, -0.86, 4.32), (1.16, 0.9, 0.78), top=0.05)
    box("timberdark", (0, -0.86, 3.94), (1.2, 0.94, 0.07))
    ball("brass", (0, -0.86, 4.78), 0.08, sub=1)
    # The door, its steps and two lamps
    box("stonelight", (0, -1.23, 0.72), (0.68, 0.08, 1.1))
    box("timberdark", (0, -1.27, 0.68), (0.5, 0.05, 1.0))
    box("lamp", (0, -1.3, 0.98), (0.4, 0.03, 0.26))
    box("side_color", (0, -1.27, 1.62), (0.6, 0.05, 0.3))
    for k in range(4):
        box("paper", (-0.18 + 0.12 * k, -1.3, 1.62), (0.07, 0.03, 0.16))
    for k in range(2):
        box("stonelight", (0, -1.32 - 0.12 * k + 0.02, 0.13 - 0.07 * k), (0.9, 0.16, 0.07))
    for s in (-1, 1):
        limb("iron", (0.72 * s, -1.28, 0.1), (0.72 * s, -1.28, 0.95), 0.03, n=5)
        ball("lamp", (0.72 * s, -1.28, 1.03), 0.1, sub=1)


@research
@pinned
def clock_hands():
    """The two hands of the clock at ten past ten. They turn on their pin."""
    limb("ink", (0, 0, 0), (0, -0.03, 0), 0.04, n=6)
    for a, long, w in ((-PI / 3, 0.2, 0.05), (PI / 3, 0.29, 0.035)):
        box("ink", (long / 2 * math.sin(a), -0.02, long / 2 * math.cos(a)), (w, 0.02, long), (0, a, 0))


DOME = 1.18  # The radius of the dome.


def _segment(k, j, r=DOME, n=16, rows=5):
    a, up = 2 * PI * k / n - PI / 2, PI / 2 * j / rows
    return r * math.cos(up) * math.cos(a), r * math.cos(up) * math.sin(a), 0.12 + r * math.sin(up)


def _dome(ks, r, colour, top=5):
    """Strips of a dome, each colour(k) from its foot up to row `top`; the front is between -1 and 1."""
    for k in ks:
        for j in range(top):
            corners = [_segment(k, j, r), _segment(k + 1, j, r), _segment(k + 1, j + 1, r), _segment(k, j + 1, r)]
            faces = [(0, 1, 2)] if j == 4 else [(0, 1, 2, 3)]
            surface(colour(k), corners[:3] if j == 4 else corners, faces)
            surface("dark", [_segment(q, i, r - 0.05) for q, i in ((k, j), (k, j + 1), (k + 1, j + 1), (k + 1, j))], [(0, 1, 2, 3)])


@research
def observatory():
    """A round tower on a rock, whose dome is a model of its own. 3 by 3."""
    rnd = random.Random(4)
    cone("stonedark", (0, 0, 0.17), 1.44, 1.2, 0.34, n=11)
    for k in range(9):
        a = k * 2 * PI / 9 + 0.3
        q = rnd.uniform(0.2, 0.32)
        ball("sodrock", ((1.42 - q) * math.cos(a), (1.42 - q) * math.sin(a), 0.14), (q, q, q * 1.1), (k, k, 0), sub=1)
    cone("stone", (0, 0, 1.2), 1.1, 0.98, 1.9, n=14)
    cone("stonelight", (0, 0, 1.12), 1.1, 1.09, 0.1, n=14)
    cone("stonelight", (0, 0, 2.18), 1.1, 1.16, 0.12, n=14)
    ring("brass", (0, 0, 2.26), 1.14, 0.06, n=16)
    # Windows all round
    for k in (1, 2, 4, 5, 6, 8, 9):
        a = k * PI / 5 - PI / 2
        lit(1.0 * math.cos(a), 1.0 * math.sin(a), 1.62, 0.26, 0.36, a + PI / 2, "stonedark")
    # The stair along the wall to the door
    for k in range(8):
        a = -PI / 2 - 1.25 + k * 0.15
        box("plank", (1.18 * math.cos(a), 1.18 * math.sin(a), 0.36 + k * 0.1), (0.22, 0.34, 0.05), (0, 0, a + PI / 2))
        limb("timberdark", (1.32 * math.cos(a), 1.32 * math.sin(a), 0.1), (1.32 * math.cos(a), 1.32 * math.sin(a), 0.62 + k * 0.1), 0.02, n=4)
    box("plank", (0, -1.2, 1.1), (0.62, 0.42, 0.06))
    box("timberdark", (0, -1.03, 1.5), (0.46, 0.12, 0.78))
    box("black", (0, -1.08, 1.47), (0.34, 0.06, 0.68))
    ball("lamp", (0.34, -1.16, 1.78), 0.08, sub=1)
    box("side_color", (0, -1.09, 1.98), (0.6, 0.06, 0.16))


@research
@grounded
def observatory_dome():
    """The dome with its slit to the front. It turns round the middle of the tower."""
    cone("brass", (0, 0, 0.06), DOME + 0.02, DOME + 0.02, 0.12, n=16)
    cone("dark", (0, 0, 0.125), DOME - 0.06, DOME - 0.06, 0.02, n=16)
    _dome(range(1, 15), DOME, lambda k: "side_color" if k % 4 in (1, 2) else "slate")
    for k in (-1, 1):
        path("brass", [_segment(k, j, DOME + 0.02) for j in range(6)], 0.045, n=4)
    ball("brass", (0, 0, 0.12 + DOME), (0.2, 0.2, 0.1), sub=1)


@research
@grounded
def observatory_shutter():
    """The two leaves that close the slit."""
    _dome((-1, 0), DOME + 0.03, lambda k: "iron")
    path("brass", [_segment(0, j, DOME + 0.05) for j in range(6)], 0.03, n=4)
    for j in (1, 2, 3):
        path("steel", [_segment(k, j, DOME + 0.05) for k in (-1, 0, 1)], 0.025, n=4)


@research
@grounded
def observatory_telescope():
    """The telescope that looks out of the open slit."""
    limb("brass", (0, 0.1, 0.5), (0, -0.95, 1.38), 0.17, 0.2, n=10)
    limb("dark", (0, -0.55, 1.044), (0, -0.62, 1.103), 0.23, n=10)
    limb("brass", (0, -0.95, 1.38), (0, -1.12, 1.52), 0.24, 0.26, n=10)
    limb("lamp_blue", (0, -1.12, 1.522), (0, -1.13, 1.53), 0.21, n=10)
    box("dark", (0, 0.05, 0.3), (0.3, 0.3, 0.5))


@research
def field_laboratory():
    """A canvas over a workbench, with instruments that point out of its open front. 2 by 2."""
    cone("dirt", (0, 0, 0.02), 0.98, 0.9, 0.04, n=11)
    # The canvas falls from two high poles at the front to two low ones, with one wall at the back.
    high, low = 1.5, 0.92
    for s in (-1, 1):
        limb("timber", (0.78 * s, -0.36, 0), (0.78 * s, -0.36, high), 0.035, n=5)
        limb("timber", (0.78 * s, 0.76, 0), (0.78 * s, 0.76, low), 0.035, n=5)
        limb("sack", (0.78 * s, -0.36, high), (0.9 * s, -0.88, 0.05), 0.012, n=3)
        limb("timberdark", (0.9 * s, -0.9, 0), (0.9 * s, -0.87, 0.14), 0.025, n=4)
    tilt = math.atan2(high - low, 1.12)
    with at(0, 0.2, (high + low) / 2 + 0.03, tilt=(-tilt, 0)):
        for i in range(5):
            box("side_color" if i in (1, 3) else "canvas", (-0.68 + i * 0.34, 0, 0), (0.34, 1.4, 0.035))
        box("canvasdark", (0, -0.7, -0.05), (1.7, 0.02, 0.12))
    box("canvasdark", (0, 0.78, low / 2 + 0.05), (1.56, 0.03, low - 0.1))
    # The bench: a microscope, jars and notes
    box("plank", (-0.18, 0.3, 0.46), (1.1, 0.42, 0.05))
    for x in (-0.66, 0.3):
        box("timberdark", (x, 0.3, 0.23), (0.05, 0.34, 0.44))
    box("paper", (-0.1, 0.2, 0.495), (0.22, 0.16, 0.015), (0, 0, 0.3))
    for x, c in ((-0.58, "book2"), (-0.45, "healgreen"), (-0.32, "book1")):
        cone(c, (x, 0.38, 0.56), 0.05, 0.05, 0.13, n=7)
        cone("bone", (x, 0.38, 0.64), 0.03, 0.03, 0.03, n=6)
    # A scope on three legs and a rod in the ground, before the tent
    for k in range(3):
        a = k * 2 * PI / 3 + PI / 2
        limb("timber", (-0.32 + 0.2 * math.cos(a), -0.52 + 0.2 * math.sin(a), 0.02), (-0.32, -0.52, 0.62), 0.022, n=4)
    limb("brass", (-0.32, -0.34, 0.74), (-0.32, -0.74, 0.6), 0.07, 0.09, n=8)
    limb("lamp_blue", (-0.32, -0.74, 0.6), (-0.32, -0.75, 0.597), 0.075, n=8)
    limb("copper", (0.42, -0.62, 0), (0.42, -0.62, 0.8), 0.022, n=5)
    ring("brass", (0.42, -0.62, 0.86), 0.1, 0.022, (PI / 2, 0, 0), 10)
    ball("lamp_blue", (0.42, -0.62, 0.86), 0.05, sub=1)
    path("coal", [(0.42, -0.62, 0.3), (0.5, -0.2, 0.05), (0.34, 0.2, 0.44)], 0.014, n=4)
    # A lamp on a pole, and the chest that the tent travels in
    ball("lamp", (0.78, -0.44, 1.12), 0.075, sub=1)
    box("timber", (0.62, 0.3, 0.17), (0.4, 0.62, 0.28))
    for y in (0.1, 0.5):
        box("iron", (0.62, y, 0.17), (0.42, 0.05, 0.3))


@research
@pinned
def field_laboratory_packed():
    """The chest and the rolled canvas on two poles, for one Worker before and one behind it."""
    for s in (-1, 1):
        limb("timberdark", (0.2 * s, -0.78, 0), (0.2 * s, 0.78, 0), 0.025, n=5)
    box("timber", (0, 0, 0.13), (0.46, 0.72, 0.26))
    for y in (-0.24, 0.24):
        box("iron", (0, y, 0.13), (0.48, 0.05, 0.28))
    limb("canvas", (0.0, -0.44, 0.35), (0.0, 0.44, 0.35), 0.12, n=9)
    for y in (-0.2, 0.2):
        limb("side_color", (0, y - 0.05, 0.35), (0, y + 0.05, 0.35), 0.13, n=9)
    limb("brass", (0.17, -0.3, 0.31), (0.17, 0.25, 0.31), 0.045, 0.06, n=7)
    limb("copper", (-0.17, -0.5, 0.29), (-0.17, 0.5, 0.29), 0.02, n=4)


@research
def testing_range():
    """A walled yard: a stand at its left end, a scorched target at its right one, a bunker before it. 5 by 4."""
    box("stonedark", (0, 0, 0.05), (4.8, 3.8, 0.1))
    box("dirt", (0, 0, 0.1), (4.6, 3.6, 0.04))
    for x, y, w, d in ((-0.9, -0.1, 1.9, 0.5), (0.7, 0.35, 1.3, 0.36)):
        cone("earthdark", (x, y, 0.125), 0.5, 0.42, 0.02, n=9)
    # Walls behind and at the end that is shot at, thickest there
    for i in range(5):
        h = 1.05 + 0.1 * (i % 2) + 0.25 * (i == 4)
        box("stone" if i % 2 else "concrete", (-1.92 + i * 0.96, 1.68, 0.1 + h / 2), (0.94, 0.24, h))
        box("timber", (-1.92 + i * 0.96, 1.68, 0.14 + h), (0.98, 0.34, 0.08))
    for i in range(3):
        y = 1.05 - i * 0.92
        box("concrete", (2.2, y, 0.78), (0.36, 0.9, 1.36))
        box("side_color", (2.2, y, 1.49), (0.46, 0.93, 0.08))
    box("coal", (2.0, 0.25, 0.8), (0.05, 1.1, 0.9), (0.2, 0, 0))
    box("coal", (2.0, 0.25, 0.75), (0.06, 0.7, 1.2), (-0.35, 0, 0))
    # The target, and what is left of the last ones
    for y in (-0.12, 0.62):
        limb("timberdark", (1.6, y, 0.1), (1.6, y, 1.0), 0.05, n=5)
    box("timberdark", (1.6, 0.25, 0.8), (0.1, 0.9, 0.9))
    for r, c in ((0.4, "bone"), (0.27, "red"), (0.13, "bone")):
        limb(c, (1.6, 0.25, 0.8), (1.545 - (0.4 - r) * 0.06, 0.25, 0.8), r, n=14)
    for x, y, r in ((1.2, -0.35, 0.3), (1.75, -0.6, 1.0), (1.3, 0.95, 2.0), (1.05, 0.7, 0.7)):
        box("timberdark", (x, y, 0.15), (0.32, 0.08, 0.05), (0.1, 0.1, r))
    # The stand
    for x in (-1.75, -0.75):
        for s in (-1, 1):
            limb("iron", (x, 0.25 + 0.42 * s, 0.1), (x, 0.25 + 0.2 * s, 0.62), 0.05, n=5)
        box("iron", (x, 0.25, 0.62), (0.14, 0.62, 0.1))
    box("iron", (-1.25, 0.25, 0.6), (1.3, 0.16, 0.1))
    # The bunker with its slit, behind sandbags
    box("concrete", (-1.5, -1.25, 0.4), (1.3, 0.8, 0.6))
    box("concrete", (-1.5, -1.25, 0.78), (1.46, 0.96, 0.14))
    box("side_color", (-1.5, -1.25, 0.86), (0.5, 0.97, 0.04))
    for y, d in ((-0.84, 1), (-1.66, -1)):
        box("black", (-1.5, y, 0.56), (0.9, 0.04, 0.16))
        box("lamp", (-1.5, y + 0.01 * d, 0.56), (0.8, 0.04, 0.1))
    for k in range(2):
        for i in range(4 - k):
            ball("sack", (-0.65 + (i + k / 2) * 0.3, -0.95, 0.19 + k * 0.15), (0.18, 0.12, 0.09), sub=1)
    # What it eats
    _crate(0.75, -1.3, 0.12, 0.5)
    for i in range(3):
        cone("brass", (1.3 + 0.2 * i, -1.25 - 0.06 * (i % 2), 0.28), 0.075, 0.075, 0.32, n=7)
        cone("copper", (1.3 + 0.2 * i, -1.25 - 0.06 * (i % 2), 0.52), 0.075, 0.0, 0.16, n=7)
    # The mast that warns the neighbours
    limb("timberdark", (-2.2, 1.35, 0.1), (-2.2, 1.35, 2.3), 0.045, n=5)
    box("side_color", (-1.9, 1.35, 2.05), (0.56, 0.035, 0.4))


@research
@pinned
def test_gun():
    """A riveted barrel on the stand, that fires along +x. It stands on its pin and kicks back along x."""
    limb("steel", (-0.62, 0, 0.36), (0.3, 0, 0.36), 0.31, 0.27, n=12)
    for x in (-0.5, -0.1, 0.22):
        limb("timberdark", (x - 0.05, 0, 0.36), (x + 0.05, 0, 0.36), 0.33, n=12)
    limb("dark", (0.3, 0, 0.36), (0.95, 0, 0.36), 0.12, 0.1, n=10)
    limb("brass", (0.88, 0, 0.36), (1.0, 0, 0.36), 0.15, n=10)
    limb("black", (1.0, 0, 0.36), (1.005, 0, 0.36), 0.09, n=10)
    ball("steel", (-0.62, 0, 0.36), (0.18, 0.28, 0.28), sub=2)
    for x in (-0.35, 0.05):
        box("iron", (x, 0, 0.06), (0.16, 0.5, 0.14))


@research
@pinned
def test_engine():
    """An Engine that runs on the stand in place of the gun until something gives."""
    box("iron", (-0.1, 0, 0.12), (1.0, 0.5, 0.2))
    box("grey", (-0.15, 0, 0.4), (0.8, 0.44, 0.4))
    for x in (-0.4, -0.15, 0.1):
        for s in (-1, 1):
            box("steel", (x, 0.16 * s, 0.64), (0.18, 0.2, 0.26), (-0.4 * s, 0, 0))
            limb("copper", (x, 0.25 * s, 0.55), (x, 0.36 * s, 0.3), 0.04, n=5)
    limb("dark", (0.25, 0, 0.42), (0.36, 0, 0.42), 0.3, n=14)
    limb("brass", (0.36, 0, 0.42), (0.38, 0, 0.42), 0.16, n=12)
    path("dark", [(-0.5, 0, 0.5), (-0.72, 0, 0.62), (-0.72, 0, 1.05)], 0.07, n=7)


def _archive(cover):
    """The mound with a front of stone and a round opening at -0.45, whose door opens to the right. 4 by 3."""
    rnd = random.Random(2)
    ball(cover, (0, 0.35, 0.02), (1.88, 1.06, 1.12), sub=3)
    for k in range(9 if cover == "sod" else 15):
        a, up = rnd.uniform(0.1, PI - 0.1), rnd.uniform(0.3, 1.2)
        p = (1.86 * math.cos(up) * math.cos(a), 0.35 + 1.04 * math.cos(up) * math.sin(a), 1.1 * math.sin(up))
        if cover == "sod":
            for q in (-1, 0, 1):
                cone("moss", (p[0] + 0.05 * q, p[1], p[2] + 0.05), 0.035, 0, 0.18, (0, 0.3 * q, 0), n=4)
        else:
            ball("stonedark", p, rnd.uniform(0.08, 0.16), (k, k, 0), sub=1)
    # A rib of stone over the back in the Side's colour, and the vent
    for k in range(12):
        a = PI * (k + 0.5) / 12
        y = 0.35 + 1.05 * math.cos(a)
        if y > -0.45:
            box("side_color", (-0.45, y, 0.02 + 1.12 * math.sin(a)), (0.4, 0.33, 0.12), (a - PI / 2, 0, 0))
    limb("iron", (0.8, 0.75, 0.7), (0.8, 0.75, 1.35), 0.07, n=7)
    cone("iron", (0.8, 0.75, 1.4), 0.15, 0.04, 0.1, n=7)
    # The front, stepped, with a lintel, round a hole that is black inside
    box("stone", (0.05, -0.62, 0.72), (2.9, 0.44, 1.44))
    for s in (-1, 1):
        box("stone", (0.05 + 1.62 * s, -0.55, 0.48), (0.4, 0.4, 0.96))
        box("stonelight", (0.05 + 1.62 * s, -0.55, 0.98), (0.46, 0.46, 0.07))
        ball("lamp", (0.05 + 1.3 * s, -0.62, 1.7), 0.12, sub=1)
        cone("iron", (0.05 + 1.3 * s, -0.62, 1.58), 0.12, 0.09, 0.08, n=7)
    box("stonedark", (0.05, -0.62, 1.49), (3.1, 0.62, 0.14))
    box("side_color", (0.75, -0.86, 0.9), (0.5, 0.04, 0.8))
    ring("bone", (0.75, -0.89, 1.0), 0.12, 0.03, (PI / 2, 0, 0), 10)
    box("bone", (0.75, -0.89, 0.75), (0.05, 0.03, 0.3))
    box("bone", (0.8, -0.89, 0.65), (0.12, 0.03, 0.05))
    limb("iron", (-0.45, -0.8, 0.72), (-0.45, -0.88, 0.72), 0.68, n=20)
    limb("black", (-0.45, -0.88, 0.72), (-0.45, -0.885, 0.72), 0.58, n=20)
    box("stonedark", (-0.45, -1.16, 0.05), (1.5, 0.6, 0.1))


@research
def archive_vault():
    _archive("sod")


@research
def archive_vault_rock():
    """The Archive Vault of a world without soil."""
    _archive("sodrock")


@research
@grounded
def archive_copies():
    """One shelf of rolled copies behind the door. The scene shows a row for each third that is full."""
    box("timber", (0, 0.0, 0.0), (0.92, 0.1, 0.035))
    for i in range(6):
        c = ("paper", "book2", "paper", "book1", "paper", "book4")[i]
        limb(c, (-0.38 + i * 0.152, 0.04, 0.085), (-0.38 + i * 0.152, -0.06, 0.085), 0.066, n=8)


@research
@pinned
def archive_door():
    """The round door, shut, on the hinge at its right side. It is thicker than it needs to be."""
    with at(-0.7, 0, 0):
        limb("steel", (0, 0.04, 0.22), (0, -0.16, 0.22), 0.64, 0.6, n=20)
        limb("iron", (0, -0.16, 0.22), (0, -0.19, 0.22), 0.46, n=20)
        ring("brass", (0, -0.24, 0.22), 0.3, 0.035, (PI / 2, 0, 0), 14)
        for k in range(3):
            a = k * PI / 3
            limb("brass", (0.29 * math.cos(a), -0.24, 0.22 + 0.29 * math.sin(a)), (-0.29 * math.cos(a), -0.24, 0.22 - 0.29 * math.sin(a)), 0.02, n=4)
        ball("brass", (0, -0.25, 0.22), 0.07, sub=1)
        for k in range(8):
            a = k * PI / 4 + 0.2
            ball("dark", (0.53 * math.cos(a), -0.17, 0.22 + 0.53 * math.sin(a)), 0.04, sub=1)
        # The bolts, seen when it stands open
        for k in range(5):
            a = PI / 2 + k * PI / 4
            limb("brass", (0.5 * math.cos(a), 0.08, 0.22 + 0.5 * math.sin(a)), (0.6 * math.cos(a), 0.08, 0.22 + 0.6 * math.sin(a)), 0.035, n=5)
        limb("dark", (0, 0.04, 0.22), (0, 0.1, 0.22), 0.5, n=16)
    limb("dark", (0, -0.02, -0.12), (0, -0.02, 0.56), 0.07, n=8)


# --- Small things that are carried --------------------------------------------------


@research
def parcel_paper():
    """A bundle of notes with a ribbon in the colour of its branch. It fits where a parcel fits."""
    for k in range(4):
        box("paper", (0, 0, 0.022 + k * 0.032), (0.3, 0.24, 0.026), (0, 0, 0.1 * (-1) ** k))
    limb("paper", (-0.13, 0.03, 0.17), (0.13, 0.03, 0.17), 0.045, n=8)
    limb("bone", (-0.12, -0.06, 0.165), (0.12, -0.06, 0.165), 0.038, n=8)
    box("goods", (0, 0, 0.09), (0.06, 0.27, 0.18))
    ball("goods", (0, -0.06, 0.21), (0.05, 0.05, 0.03), sub=1)


@research
def parcel_sample():
    """An open crate with packing straw, in which a piece of the Good lies under glass."""
    box("plank", (0, 0, 0.09), (0.32, 0.3, 0.18))
    for x in (-0.15, 0.15):
        for y in (-0.14, 0.14):
            box("timberdark", (x, y, 0.1), (0.05, 0.05, 0.2))
    box("hay", (0, 0, 0.185), (0.27, 0.25, 0.03))
    ball("goods", (0, 0, 0.24), (0.075, 0.075, 0.07), sub=1)
    cone("glass", (0, 0, 0.27), 0.11, 0.09, 0.17, n=10)
    ball("brass", (0, 0, 0.365), 0.03, sub=1)
