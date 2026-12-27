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
from build_models import COLORS, GHOST, GLOW, PI, mat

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
GLOW["lamp_dust"] = "b48cff"
COLORS["poollight"] = "8fdcf2"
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


# --- What the first technologies build ----------------------------------------------


def hung(h):
    """As @pinned, for what reaches further than half a metre below the point it turns on: that lies `h` up."""
    def wrap(make):
        @grounded
        def made():
            with at(0, 0, h):
                make()

        made.__name__ = make.__name__
        return made

    return wrap


@research
def deep_pit():
    """A headframe over a shaft in what was a Deposit. 3 by 3; its hole is 0.7 behind the middle."""
    rnd = random.Random(8)
    cone("earth", (0, 0, 0.05), 1.42, 1.34, 0.1, n=12)
    for k in range(13):
        a = k * 2 * PI / 13
        if abs(a - 1.5 * PI) > 0.5:
            q = rnd.uniform(0.14, 0.26)
            ball("sodrock" if k % 3 else "stone", (1.22 * math.cos(a), 1.22 * math.sin(a), 0.12), (q, q, q * 0.9), (k, k, k), sub=1)
    # The shaft, timbered
    box("black", (0, 0.25, 0.12), (0.98, 0.98, 0.06))
    for s in (-1, 1):
        box("timber", (0.55 * s, 0.25, 0.18), (0.16, 1.26, 0.18))
        box("timber", (0, 0.25 + 0.55 * s, 0.2), (1.26, 0.16, 0.18))
    # The headframe with its two back legs
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb("timber", (0.62 * sx, 0.25 + 0.62 * sy, 0.1), (0.3 * sx, 0.25 + 0.3 * sy, 2.35), 0.065, n=5)
        limb("timberdark", (0.45 * sx, 1.3, 0.05), (0.26 * sx, 0.55, 2.3), 0.055, n=5)
        limb("timberdark", (0.55 * sx, -0.29, 0.5), (0.43 * sx, 0.68, 1.45), 0.035, n=4)
    for z, w in ((0.95, 0.98), (1.65, 0.8)):
        for s in (-1, 1):
            box("timberdark", (0, 0.25 + w / 2 * s, z), (w, 0.07, 0.08))
            box("timberdark", (w / 2 * s, 0.25, z), (0.07, w, 0.08))
    for s in (-1, 1):
        box("timberdark", (0.17 * s, 0.25, 2.4), (0.09, 0.86, 0.12))
    for s in (-1, 1):  # A roof in two halves, so that the wheel shows between them.
        box("side_color", (0.42 * s, 0.25, 2.5), (0.5, 1.1, 0.06), (0, 0.5 * s, 0))
        box("timberdark", (0, 0.25 + 0.36 * s, 2.5), (0.5, 0.07, 0.07))
    limb("sack", (0, 0.25, 0.1), (0, 0.25, 2.4), 0.018, n=4)
    # The winch and the lamp
    box("timberdark", (0.95, -0.35, 0.3), (0.5, 0.6, 0.12))
    limb("timber", (0.72, -0.35, 0.46), (1.18, -0.35, 0.46), 0.15, n=9)
    for x in (0.7, 1.2):
        limb("iron", (x - 0.02, -0.35, 0.46), (x + 0.02, -0.35, 0.46), 0.22, n=10)
    limb("timberdark", (-1.05, -0.6, 0.08), (-1.05, -0.6, 1.3), 0.04, n=5)
    limb("timberdark", (-1.05, -0.6, 1.25), (-0.75, -0.6, 1.25), 0.03, n=4)
    ball("lamp", (-0.75, -0.6, 1.12), 0.1, sub=1)


@research
def deep_pit_planks():
    """The Planks that hold the roof up, stacked beside the shaft. No Planks, no pit."""
    for k in range(4):
        for i in range(3):
            box("woodlight" if (i + k) % 3 else "plank", ((i - 1) * 0.15, 0, 0.04 + k * 0.075), (0.135, 0.8, 0.06))


@research
def deep_pit_ore():
    """A heap of what comes up."""
    cone("goods", (0, 0, 0.12), 0.36, 0.14, 0.24, n=8)
    for x, y, z, r in ((0.18, -0.12, 0.12, 0.11), (-0.16, 0.12, 0.14, 0.12), (0.04, 0.02, 0.26, 0.11), (-0.12, -0.2, 0.08, 0.09)):
        ball("goods", (x, y, z), r, (x * 9, y * 9, 0), sub=1)


@research
@pinned
def deep_pit_wheel():
    """The wheel over the shaft. It turns about x."""
    ring("iron", (0, 0, 0), 0.32, 0.045, (0, PI / 2, 0), 14)
    for k in range(3):
        a = k * PI / 3
        limb("timber", (0, 0.31 * math.cos(a), 0.31 * math.sin(a)), (0, -0.31 * math.cos(a), -0.31 * math.sin(a)), 0.022, n=4)
    limb("iron", (-0.2, 0, 0), (0.2, 0, 0), 0.045, n=7)


@research
@grounded
def deep_pit_cage():
    """The tub that rises from the shaft along its rope."""
    cone("plank", (0, 0, 0.2), 0.2, 0.26, 0.4, n=9)
    for z, r in ((0.08, 0.225), (0.33, 0.262)):
        ring("iron", (0, 0, z), r, 0.02, n=9)
    cone("goods", (0, 0, 0.42), 0.23, 0.1, 0.12, n=8)
    for s in (-1, 1):
        limb("iron", (0.25 * s, 0, 0.38), (0, 0, 0.72), 0.015, n=4)


@research
def deep_pit_fallen():
    """What is left when the Planks stop: a crater with the headframe in it, which nobody owns. 3 by 3."""
    rnd = random.Random(11)
    cone("earth", (0, 0, 0.05), 1.42, 1.36, 0.1, n=12)
    cone("earthdark", (0, 0.1, 0.105), 1.0, 1.0, 0.03, n=11)
    cone("black", (0.05, 0.15, 0.125), 0.55, 0.55, 0.02, n=9)
    for k in range(16):
        a, r, q = k * 2 * PI / 16, rnd.uniform(0.8, 1.2), rnd.uniform(0.12, 0.28)
        ball("sodrock" if k % 3 else "stone", (r * math.cos(a), 0.05 + r * math.sin(a), 0.12), (q, q, q * 0.8), (k, k, k), sub=1)
    for a, b in (((-0.9, -0.5, 0.15), (0.3, 0.5, 0.75)), ((0.8, -0.6, 0.12), (-0.2, 0.4, 0.5)), ((0.95, 0.6, 0.2), (-0.1, 0.1, 0.9)), ((-0.6, 0.85, 0.1), (0.1, -0.2, 0.35))):
        limb("timber", a, b, 0.06, n=5)
    ring("iron", (0.35, -0.75, 0.14), 0.3, 0.04, (0.25, 0.1, 0), 12)


# --- The Great Wheel ---


def _gear_house(y=0.55, d=1.2):
    """What the three Great Wheels share: a house of gears whose shafts reach the edges left, right and behind.
    Its middle is at y, and it is d deep."""
    box("stonedark", (0, 0.45, 0.07), (2.8, 1.9, 0.14))
    box("stone", (0, y, 0.6), (1.5, d, 1.0))
    box("stonelight", (0, y, 1.12), (1.62, d + 0.12, 0.09))
    for s in (-1, 1):
        limb("iron", (0.7 * s, y, 0.55), (1.44 * s, y, 0.55), 0.06, n=7)
        limb("brass", (1.3 * s, y, 0.55), (1.42 * s, y, 0.55), 0.26, n=10)
        for k in range(8):
            a = k * PI / 4
            box("brass", (1.36 * s, y + 0.29 * math.cos(a), 0.55 + 0.29 * math.sin(a)), (0.1, 0.09, 0.09), (a, 0, 0))
        box("timber", (1.05 * s, y, 0.3), (0.14, 0.3, 0.36))
    limb("iron", (0, y + d / 2 - 0.1, 0.55), (0, 1.44, 0.55), 0.06, n=7)
    limb("brass", (0, 1.3, 0.55), (0, 1.42, 0.55), 0.26, n=10)
    for k in range(8):
        a = k * PI / 4
        box("brass", (0.29 * math.cos(a), 1.36, 0.55 + 0.29 * math.sin(a)), (0.09, 0.1, 0.09), (0, -a, 0))
    for s in (-1, 1):
        lit(0.76 * s, y - 0.2, 0.75, 0.24, 0.3, s * PI / 2)


@research
def great_wheel_water():
    """The Great Wheel on a shore: its front half stands in the Water. 3 by 3."""
    _gear_house(0.9, 0.86)
    roof("slate", 0, 0.9, 1.16, 1.5, 0.86, 0.5, 0.08, 0.12, ribs=1)
    band(0, 0.9, 1.16, 0.86, 0.5, 0.12, 0.6)
    # The two posts that carry the wheel
    for s in (-1, 1):
        for y in (-0.05, -1.05):
            limb("timber", (0.62 * s, y, 0), (0.62 * s, -0.55, 0.92), 0.07, n=5)
        box("timberdark", (0.62 * s, -0.55, 0.92), (0.16, 0.24, 0.2))
        box("stonedark", (0.62 * s, -0.55, 0.05), (0.24, 1.3, 0.1))


def _spokes(m, r, x, n, w=0.03):
    for k in range(n):
        a = k * PI / n
        limb(m, (x, r * math.cos(a), r * math.sin(a)), (x, -r * math.cos(a), -r * math.sin(a)), w, n=4)


@research
@hung(1.0)
def wheel_water():
    """A wheel with twelve paddles. It turns about x, and dips a hand under the ground."""
    for x in (-0.36, 0.36):
        ring("timber", (x, 0, 0), 0.8, 0.05, (0, PI / 2, 0), 18)
        _spokes("timberdark", 0.8, x, 4)
    for k in range(12):
        a = k * PI / 6
        box("plank", (0, 0.84 * math.cos(a), 0.84 * math.sin(a)), (0.76, 0.28, 0.04), (a, 0, 0))
    limb("iron", (-0.68, 0, 0), (0.68, 0, 0), 0.08, n=8)


@research
def great_wheel_wind():
    """The Great Wheel on a windy ridge: a tower over the gears. 3 by 3."""
    _gear_house()
    cone("limewash", (0, 0.5, 2.0), 0.62, 0.42, 1.75, n=10)
    for k in range(3):
        a = -PI / 2 + k * 2 * PI / 3
        lit(0.52 * math.cos(a), 0.5 + 0.52 * math.sin(a), 1.95, 0.2, 0.3, a + PI / 2)
    cone("side_color", (0, 0.5, 3.12), 0.56, 0.05, 0.52, n=10)
    cone("timberdark", (0, 0.5, 2.86), 0.56, 0.56, 0.06, n=10)
    limb("iron", (0, 0.5, 2.6), (0, -0.3, 2.6), 0.06, n=7)
    box("timberdark", (0, 0.05, 2.6), (0.2, 0.3, 0.2))


@research
@hung(1.75)
def wheel_wind():
    """Six sails that turn about y."""
    limb("iron", (0, 0.1, 0), (0, -0.14, 0), 0.13, n=9)
    ball("brass", (0, -0.16, 0), 0.09, sub=1)
    for k in range(6):
        with at(0, 0, 0, tilt=(0, k * PI / 3)):
            limb("timber", (0, 0, 0), (0, 0, 1.6), 0.035, 0.02, n=4)
            surface("canvas", [(0.02, 0, 0.35), (0.02, 0, 1.55), (0.5, 0.12, 1.4), (0.28, 0.07, 0.35)], [(0, 1, 2, 3), (3, 2, 1, 0)])
            surface("side_color", [(0.02, -0.01, 1.2), (0.02, -0.01, 1.55), (0.5, 0.11, 1.4), (0.44, 0.095, 1.12)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    ring("timber", (0, 0, 0), 1.0, 0.02, (PI / 2, 0, 0), 18)


@research
def great_wheel_steam():
    """The Great Wheel over a steam vent: a cowl round a wheel that lies flat. 3 by 3."""
    _gear_house()
    cone("sodrock", (0, -0.7, 0.14), 0.78, 0.62, 0.28, n=10)
    cone("black", (0, -0.72, 0.285), 0.42, 0.42, 0.02, n=10)
    for k in range(4):
        a = k * PI / 2 + PI / 4
        limb("iron", (0.6 * math.cos(a), -0.72 + 0.6 * math.sin(a), 0.1), (0.5 * math.cos(a), -0.72 + 0.5 * math.sin(a), 1.2), 0.05, n=5)
    cone("copper", (0, -0.72, 0.72), 0.44, 0.62, 0.62, n=14)
    cone("black", (0, -0.72, 1.035), 0.6, 0.6, 0.02, n=14)
    ring("brass", (0, -0.72, 1.05), 0.64, 0.05, n=16)
    limb("iron", (0, 0.4, 1.3), (0, 0.4, 1.62), 0.07, n=7)
    box("iron", (0, -0.2, 1.62), (0.14, 1.3, 0.1))
    box("side_color", (0, 0.55, 1.24), (1.5, 1.2, 0.16), top=0.8)


@research
@hung(0.3)
def wheel_steam():
    """Eight blades that lie flat over the vent and turn about the upright."""
    cone("iron", (0, 0, 0), 0.14, 0.1, 0.24, n=9)
    for k in range(8):
        a = k * PI / 4
        box("brass" if k % 4 else "limewash", (0.44 * math.cos(a), 0.44 * math.sin(a), 0), (0.64, 0.26, 0.035), (0.5, 0, a))
    ring("iron", (0, 0, 0), 0.76, 0.03, n=18)


@research
def wheel_lock():
    """The beam and chain that hold any Great Wheel through a Storm. It stands beside the wheel, 1.5 wide."""
    for s in (-1, 1):
        limb("timberdark", (0.72 * s, -0.14, 0), (0.72 * s, 0.05, 0.75), 0.05, n=5)
        limb("timberdark", (0.72 * s, 0.24, 0), (0.72 * s, 0.05, 0.75), 0.05, n=5)
    for i in range(7):
        box("red" if i % 2 else "limewash", (-0.72 + i * 0.24, 0.05, 0.8), (0.24, 0.15, 0.15))
    for k in range(5):
        ring("iron", (0, -0.05, 0.68 - k * 0.12), 0.06, 0.02, (PI / 2 if k % 2 else 0, 0, PI / 2 if k % 2 else 0), 7)


@research
def boiler_house():
    """A riveted boiler on a brick fire, with a gauge that the camera reads from both sides. 3 by 3."""
    box("stonedark", (0, 0, 0.06), (2.85, 2.85, 0.12))
    box("brick", (0, 0.1, 0.45), (2.3, 1.5, 0.7))
    box("stonedark", (0, 0.1, 0.82), (2.4, 1.6, 0.07))
    limb("grey", (-1.2, 0.1, 1.35), (0.75, 0.1, 1.35), 0.66, n=16)
    ball("grey", (0.75, 0.1, 1.35), (0.3, 0.64, 0.64), sub=2)
    for x in (-1.1, -0.45, 0.2, 0.7):
        limb("iron", (x - 0.05, 0.1, 1.35), (x + 0.05, 0.1, 1.35), 0.69, n=16)
        for k in range(10):
            a = k * PI / 9
            box("stonelight", (x, 0.1 + 0.69 * math.cos(a), 1.35 + 0.69 * math.sin(a)), (0.05, 0.05, 0.05), (a, 0, 0))
    limb("side_color", (-0.92, 0.1, 1.35), (-0.62, 0.1, 1.35), 0.685, n=16)
    limb("dark", (-1.22, 0.1, 1.35), (-1.2, 0.1, 1.35), 0.6, n=16)
    # The chimney at the left end, and the valve
    box("brick", (-1.0, 0.95, 1.5), (0.5, 0.5, 2.9), top=0.85)
    box("stonedark", (-1.0, 0.95, 2.98), (0.56, 0.56, 0.14))
    box("black", (-1.0, 0.95, 3.06), (0.3, 0.3, 0.03))
    limb("brass", (0.55, 0.1, 1.95), (0.55, 0.1, 2.25), 0.07, n=7)
    cone("brass", (0.55, 0.1, 2.3), 0.14, 0.1, 0.1, n=8)
    # The fire doors, before and behind
    for y, d in ((-0.68, -1), (0.87, 1)):
        for x in ((-0.45, 0.45) if d < 0 else (0.2,)):
            box("iron", (x, y, 0.42), (0.6, 0.08, 0.52))
            box("lamp", (x, y + 0.04 * d, 0.42), (0.44, 0.04, 0.34))
            for q in (-0.12, 0, 0.12):
                box("iron", (x + q, y + 0.07 * d, 0.42), (0.03, 0.02, 0.36))
    # Fuel, and the pulley whose belts reach out
    for x, y, q in ((0.95, -1.1, 0.22), (1.15, -0.95, 0.18), (0.75, -1.2, 0.16), (1.0, -1.05, 0.2)):
        ball("coal", (x, y, 0.2 + 0.4 * (q == 0.2)), q, (x * 5, y * 5, 0), sub=1)
    limb("iron", (1.0, 0.1, 1.35), (1.3, 0.1, 1.35), 0.07, n=7)
    limb("timber", (1.2, 0.1, 1.35), (1.38, 0.1, 1.35), 0.4, n=14)
    # The post of the gauge
    limb("iron", (-0.12, 0.1, 1.95), (-0.12, 0.1, 2.2), 0.09, n=7)


@research
@pinned
def boiler_gauge():
    """A dial with a green part and a red one. The needle is apart: it turns on the same pin."""
    limb("brass", (0, 0.05, 0), (0, -0.05, 0), 0.5, n=20)
    limb("limewash", (0, -0.05, 0), (0, -0.06, 0), 0.44, n=20)
    for k in range(16):
        a = -2.2 + 4.4 * (k + 0.5) / 16
        m = "healgreen" if k < 9 else "gold" if k < 12 else "red"
        box(m, (0.34 * math.sin(a), -0.065, 0.34 * math.cos(a)), (0.1, 0.02, 0.14), (0, a, 0))


@research
@pinned
def boiler_needle():
    """The needle, straight up. It turns 126 degrees to either side."""
    box("black", (0, -0.085, 0.13), (0.045, 0.02, 0.44), top=0.4)
    limb("black", (0, -0.05, 0), (0, -0.11, 0), 0.07, n=8)


@research
@grounded
def boiler_crack():
    """A crack over the boiler with fire in it, for the last minute before the blast."""
    points = [(-0.35, -0.58, 1.02), (-0.2, -0.66, 1.25), (-0.38, -0.62, 1.5), (-0.12, -0.45, 1.75), (-0.25, -0.2, 1.97), (-0.02, 0.1, 2.03), (-0.2, 0.42, 1.94)]
    path("lamp_storm", points, 0.045, n=4)
    path("lamp_storm", [points[2], (-0.6, -0.55, 1.62), (-0.52, -0.4, 1.8)], 0.035, n=4)
    path("lamp_storm", [points[4], (0.12, -0.12, 2.0)], 0.035, n=4)


@research
def waystation():
    """Three shelves under half a roof, open to the camera, and a sign of how far it still is. 2 by 2."""
    box("stonedark", (0, 0, 0.05), (1.8, 1.7, 0.1))
    box("plank", (0, 0.05, 0.11), (1.66, 1.4, 0.04))
    for x in (-0.76, 0.76):
        limb("timber", (x, 0.66, 0.1), (x, 0.66, 1.6), 0.05, n=5)
        limb("timber", (x, -0.02, 0.1), (x, -0.02, 1.3), 0.045, n=5)
    box("side_color", (0, 0.42, 1.54), (1.8, 0.84, 0.07), (0.42, 0, 0))
    for x in (-0.6, 0, 0.6):
        box("timberdark", (x, 0.42, 1.59), (0.05, 0.86, 0.04), (0.42, 0, 0))
    # Three bays, deep enough for a parcel at the front of each
    box("timberdark", (0, 0.7, 0.55), (1.5, 0.05, 0.9))
    for k in range(4):
        box("timber", (-0.75 + k * 0.5, 0.12, 0.35), (0.05, 1.1, 0.5))
    box("plank", (0, 0.12, 0.36), (1.5, 1.1, 0.05))
    # The signpost
    limb("timber", (0.5, -0.7, 0), (0.5, -0.7, 1.5), 0.045, n=5)
    for z, q, d in ((1.36, 0.25, 1), (1.14, -0.5, -1)):
        with at(0.5, -0.7, z, q):
            box("limewash", (0.13 * d, -0.05, 0), (0.5, 0.05, 0.17))
            box("limewash", (0.38 * d, -0.05, 0), (0.12, 0.05, 0.12), (0, PI / 4, 0))
            for k in range(3):
                box("ink", ((0.02 + 0.12 * k) * d, -0.08, 0), (0.06, 0.02, 0.07))
    ball("lamp", (0.5, -0.7, 1.58), 0.09, sub=1)


@research
def cellar_hatch():
    """The way down to a Storm Cellar, against the wall of any building, which is behind it. 1 by 1."""
    box("stone", (0, 0, 0.12), (0.94, 0.94, 0.24))
    prism("stonedark", (0, 0.24, 0.24), (0.94, 0.46, 0.2))
    box("lamp", (0, -0.05, 0.245), (0.7, 0.7, 0.02))
    for k in range(3):
        box("stonelight", (0, 0.16 - k * 0.2, 0.25), (0.66, 0.06, 0.03))
    for s in (-1, 1):
        box("stonelight", (0.41 * s, -0.05, 0.28), (0.1, 0.84, 0.1))
    box("side_color", (0, -0.44, 0.3), (0.94, 0.08, 0.1))


@research
@pinned
def cellar_leaf():
    """The left leaf of the hatch, shut, from its hinge along +x."""
    box("timber", (0.18, 0, 0.02), (0.35, 0.72, 0.05))
    for y in (-0.22, 0.22):
        box("iron", (0.17, y, 0.05), (0.33, 0.06, 0.025))
    ring("iron", (0.29, 0, 0.06), 0.05, 0.015, n=7)


@research
def storm_pole():
    """A Storm Catcher for lightning: a tall pole between two jars. 2 by 2, 5.6 high."""
    cone("concrete", (0, 0, 0.08), 0.92, 0.86, 0.16, n=10)
    limb("dark", (0, 0, 0.1), (0, 0, 4.6), 0.1, 0.055, n=7)
    for k in range(4):
        a = k * PI / 2 + PI / 4
        limb("iron", (0.74 * math.cos(a), 0.74 * math.sin(a), 0.12), (0.06 * math.cos(a), 0.06 * math.sin(a), 2.3), 0.025, n=4)
    for z in (3.0, 3.25, 3.5, 3.75):
        ring("copper", (0, 0, z), 0.22, 0.05, n=11)
    box("side_color", (0, 0, 2.35), (0.3, 0.3, 0.5), top=0.8)
    limb("copper", (0, 0, 4.5), (0, 0, 5.3), 0.05, 0.03, n=6)
    for k in range(6):
        a = k * PI / 3
        limb("brass", (0, 0, 5.2), (0.36 * math.cos(a), 0.36 * math.sin(a), 5.5), 0.022, n=4)
    for s in (-1, 1):
        cone("iron", (0.52 * s, 0, 0.22), 0.27, 0.27, 0.14, n=10)
        cone("glass", (0.52 * s, 0, 0.62), 0.24, 0.24, 0.68, n=10)
        cone("iron", (0.52 * s, 0, 1.0), 0.26, 0.2, 0.1, n=10)
        path("copper", [(0.52 * s, 0, 1.02), (0.42 * s, 0, 1.5), (0.08 * s, 0, 2.6)], 0.025, n=4)


@research
@grounded
def storm_pole_full():
    """What lightning leaves in the jars."""
    for s in (-1, 1):
        cone("lamp_blue", (0.52 * s, 0, 0.6), 0.18, 0.18, 0.56, n=9)
    ring("lamp_blue", (0, 0, 2.75), 0.17, 0.05, n=10)


@research
def storm_basin():
    """A Storm Catcher for rain: a wide funnel of boards over a tap. 2 by 2."""
    n = 10
    for k in range(4):
        a = k * PI / 2 + PI / 4
        box("stonedark", (0.6 * math.cos(a), 0.6 * math.sin(a), 0.06), (0.26, 0.26, 0.12), (0, 0, a))
        limb("timber", (0.6 * math.cos(a), 0.6 * math.sin(a), 0.1), (0.64 * math.cos(a), 0.64 * math.sin(a), 0.72), 0.055, n=5)
    lower = [(0.42 * math.cos(k * 2 * PI / n), 0.42 * math.sin(k * 2 * PI / n), 0.5) for k in range(n)]
    upper = [(0.95 * math.cos(k * 2 * PI / n), 0.95 * math.sin(k * 2 * PI / n), 1.06) for k in range(n)]
    inner = [(0.89 * math.cos(k * 2 * PI / n), 0.89 * math.sin(k * 2 * PI / n), 1.06) for k in range(n)]
    floor = [(0.36 * math.cos(k * 2 * PI / n), 0.36 * math.sin(k * 2 * PI / n), 0.56) for k in range(n)]
    for k in range(n):
        q = (k + 1) % n
        surface("side_color" if k % 5 == 2 else "plank" if k % 2 else "timber", [lower[k], lower[q], upper[q], upper[k]], [(0, 1, 2, 3)])
        surface("timberdark", [floor[k], inner[k], inner[q], floor[q]], [(0, 1, 2, 3)])
        limb("side_color" if k % 5 < 2 else "iron", upper[k], upper[q], 0.045, n=5)
    surface("timberdark", lower, [tuple(reversed(range(n)))])
    surface("dark", floor, [tuple(range(n))])
    limb("copper", (0, 0, 0.52), (0, 0, 0.3), 0.07, n=7)
    limb("copper", (0, 0, 0.32), (0, -0.3, 0.32), 0.05, n=6)
    ring("red", (0, -0.2, 0.42), 0.07, 0.02, n=8)
    cone("plank", (0, -0.42, 0.13), 0.13, 0.16, 0.24, n=8)


@research
@grounded
def storm_basin_full():
    """Water nearly to the rim."""
    cone("water", (0, 0, 0.92), 0.76, 0.8, 0.04, n=10)
    for x, y in ((0.3, 0.2), (-0.25, -0.3)):
        ring("poollight", (x, y, 0.945), 0.15, 0.012, n=10)


@research
def storm_net():
    """A Storm Catcher for the dust of the Mineral Planet: a net across the wind, over a trough. 2 by 2."""
    box("iron", (0, 0.05, 0.1), (1.7, 0.7, 0.2))
    box("dark", (0, 0.05, 0.205), (1.56, 0.56, 0.02))
    for s in (-1, 1):
        limb("timber", (0.86 * s, 0.05, 0), (0.86 * s, 0.05, 2.3), 0.055, n=5)
        limb("timberdark", (0.86 * s, 0.82, 0), (0.86 * s, 0.05, 1.7), 0.035, n=4)
        limb("sack", (0.86 * s, -0.86, 0.03), (0.86 * s, 0.05, 2.2), 0.014, n=3)
        box("side_color", (0.86 * s, 0.05, 2.36), (0.17, 0.17, 0.3))
    limb("timber", (-0.86, 0.05, 2.2), (0.86, 0.05, 2.2), 0.04, n=5)

    def sag(x, z):
        return 0.05 + 0.34 * math.cos(x * PI / 1.72) * math.sin((z - 0.25) / 1.95 * PI)

    for k in range(8):
        z = 0.27 + k * 0.27
        path("sack", [(x, sag(x, z), z) for x in (-0.86, -0.43, 0, 0.43, 0.86)], 0.014, n=3)
    for k in range(9):
        x = -0.76 + k * 0.19
        path("sack", [(x, sag(x, z), z) for z in (0.25, 0.9, 1.55, 2.2)], 0.014, n=3)


@research
@grounded
def storm_net_full():
    """Crystal dust, thick in the net and in the trough."""
    rnd = random.Random(5)
    for k in range(26):
        x, z = rnd.uniform(-0.7, 0.7), rnd.uniform(0.35, 1.95)
        y = 0.03 + 0.34 * math.cos(x * PI / 1.72) * math.sin((z - 0.25) / 1.95 * PI)
        shard("lamp_dust" if k % 3 else "purple", (x, y, z), rnd.uniform(0.05, 0.09), rnd.uniform(0.14, 0.24), (rnd.uniform(-1, 1), k, 0))
    for k in range(9):
        shard("lamp_dust" if k % 2 else "purple", (-0.66 + k * 0.165, 0.05 + 0.1 * (-1) ** k, 0.24), 0.08, 0.26, (0.5 * (-1) ** k, 0.4, k))


@research
def lee_wall():
    """A tall wall that leans into the wind, which comes from the front. 4 by 1; its ends are flush."""
    for i in range(4):
        x = -1.5 + i
        box("stone" if i % 2 else "stonedark", (x, -0.02, 0.2), (1.0, 0.92, 0.4))
        with at(x, -0.32, 0.36, tilt=(-0.22, 0)):
            for k in range(6):
                m = "stonedark" if (i * 3 + k * 2) % 7 == 0 else "stonelight" if (i + k * 3) % 8 == 3 else "stone"
                box(m, (0, 0, 0.17 + k * 0.33), (1.0, 0.2, 0.325))
            box("timber", (0, 0, 2.05), (1.0, 0.3, 0.12))
            box("side_color", (0, -0.03, 2.16), (0.999, 0.26, 0.12))
    # The buttresses behind it, where it is calm
    for x in (-1.5, -0.5, 0.5, 1.5):
        surface("timberdark", [(x - 0.07, 0.46, 0.4), (x + 0.07, 0.46, 0.4), (x + 0.07, 0.2, 2.1), (x - 0.07, 0.2, 2.1)], [(0, 1, 2, 3)])
        limb("timber", (x, 0.42, 0.35), (x, 0.08, 2.2), 0.07, n=5)
        limb("timber", (x, 0.38, 0.75), (x, -0.16, 0.9), 0.045, n=4)
        box("stonelight", (x, 0.38, 0.45), (0.3, 0.2, 0.12))


@research
def field_camp():
    """A long tent for eight with a fire before it. 3 by 3."""
    cone("dirt", (0, 0, 0.02), 1.46, 1.38, 0.04, n=12)
    prism("canvas", (0, 0.45, 0.04), (2.5, 1.5, 1.35))
    a = math.atan2(1.35, 0.75)
    for s in (-1, 1):
        for x in (-0.75, 0.75):
            box("side_color", (x, 0.45 + 0.385 * s, 0.73), (0.3, 1.55, 0.03), (-s * a, 0, 0))
        for x in (-1.2, 0, 1.2):
            limb("sack", (x, 0.45 + 0.4 * s, 0.7), (x, 0.45 + 0.92 * s, 0.04), 0.012, n=3)
    limb("timber", (-1.38, 0.45, 1.38), (1.38, 0.45, 1.38), 0.04, n=5)
    for s in (-1, 1):
        limb("timber", (1.3 * s, 0.45, 0), (1.3 * s, 0.45, 1.5), 0.045, n=5)
        surface("black", [(1.257 * s, 0.45 - 0.4 * s, 0.05), (1.257 * s, 0.45 + 0.4 * s, 0.05), (1.257 * s, 0.45, 1.0)], [(0, 1, 2)])
    # The fire, with a pot over it, and seats
    for k in range(8):
        q = k * PI / 4
        ball("stone", (0.05 + 0.27 * math.cos(q), -0.85 + 0.27 * math.sin(q), 0.08), 0.085, (k, k, 0), sub=1)
    for k in range(3):
        q = k * 2 * PI / 3
        limb("bark", (0.05 + 0.2 * math.cos(q), -0.85 + 0.2 * math.sin(q), 0.06), (0.05, -0.85, 0.22), 0.04, n=5)
        limb("timberdark", (0.05 + 0.36 * math.cos(q), -0.85 + 0.36 * math.sin(q), 0.02), (0.05, -0.85, 0.86), 0.02, n=4)
    cone("dark", (0.05, -0.85, 0.46), 0.1, 0.14, 0.16, n=8)
    for x, y, r in ((-0.65, -0.9, 0.2), (0.72, -0.95, -0.3)):
        with at(x, y, 0.13, r):
            limb("bark", (0, -0.25, 0), (0, 0.25, 0), 0.11, n=7)
    # The food
    _crate(-1.0, -0.55, 0.03, 0.34)
    _sack(1.05, -0.5, 0.03, 0.17)


@research
@grounded
def field_camp_fire():
    """The fire, a model of its own as it goes out."""
    for x, y, h, r in ((0, 0, 0.36, 0.1), (0.08, 0.05, 0.24, 0.07), (-0.07, 0.04, 0.22, 0.07), (0.0, -0.08, 0.26, 0.07)):
        cone("lamp", (x, y, 0.1 + h / 2), r, 0.0, h, (y, -x, 0), n=6)


@research
@grounded
def field_camp_flaps():
    """The flaps over both ends, tied shut for a Storm, with sacks along the edge."""
    for s in (-1, 1):
        surface("canvasdark", [(1.275 * s, -0.7 * s, 0.03), (1.275 * s, 0.7 * s, 0.03), (1.275 * s, 0, 1.3)], [(0, 1, 2)])
        for k in range(4):
            box("sack", (1.285 * s, 0, 0.2 + k * 0.24), (0.02, 0.2, 0.035))
        for i in range(8):
            ball("sack", (-1.05 + i * 0.3, 0.84 * s, 0.09), (0.17, 0.1, 0.09), sub=1)


@research
def border_stone():
    """A carved stone that leans a little, with a rune that lights up when somebody crosses. 1 by 1."""
    cone("earth", (0, 0, 0.03), 0.46, 0.38, 0.06, n=9)
    for k in range(5):
        a = k * 1.3
        ball("stonedark", (0.34 * math.cos(a), 0.34 * math.sin(a), 0.07), 0.09, (k, k, 0), sub=1)
    with at(0, 0, 0, tilt=(0.05, 0.04)):
        box("stone", (0, 0, 0.66), (0.52, 0.34, 1.3), top=0.72)
        prism("stonelight", (0, 0, 1.3), (0.375, 0.245, 0.16))
        box("side_color", (0, 0, 0.98), (0.47, 0.33, 0.15), top=0.95)
        for s in (-1, 1):
            with at(0, 0, 0, 0 if s < 0 else PI):
                box("lamp", (0, -0.165, 0.62), (0.05, 0.04, 0.4))
                box("lamp", (0.08, -0.165, 0.72), (0.15, 0.04, 0.05), (0, 0.6, 0))
                box("lamp", (-0.08, -0.17, 0.56), (0.15, 0.04, 0.05), (0, 0.6, 0))


@research
def sounding_line():
    """Three legs over the spot, with a reel for the line. 2 by 2; the weight and the reel are apart."""
    cone("earth", (0, 0, 0.02), 0.5, 0.42, 0.04, n=10)
    cone("black", (0, 0, 0.045), 0.17, 0.17, 0.02, n=9)
    ring("iron", (0, 0, 0.06), 0.2, 0.03, n=10)
    for k in range(3):
        a = k * 2 * PI / 3 + PI / 2
        limb("timber", (0.84 * math.cos(a), 0.84 * math.sin(a), 0), (0.05 * math.cos(a), 0.05 * math.sin(a), 2.2), 0.05, 0.04, n=5)
    cone("iron", (0, 0, 2.2), 0.13, 0.1, 0.16, n=8)
    limb("sack", (0, 0, 0.05), (0, 0, 2.1), 0.018, n=4)
    ring("brass", (0, 0, 2.06), 0.09, 0.025, (0, PI / 2, 0), 9)
    box("side_color", (0.0, 0.0, 2.36), (0.03, 0.03, 0.3))
    surface("side_color", [(0, 0, 2.5), (0, 0, 2.24), (0.42, 0, 2.36)], [(0, 1, 2), (2, 1, 0)])
    # The listener's horn and the board of what lies below
    limb("brass", (0.55, -0.55, 0.05), (0.55, -0.55, 0.45), 0.03, n=5)
    cone("brass", (0.55, -0.55, 0.55), 0.04, 0.17, 0.22, n=10)
    box("timber", (-0.6, -0.58, 0.24), (0.5, 0.34, 0.05), (0.35, 0, 0))
    box("paper", (-0.6, -0.59, 0.27), (0.42, 0.27, 0.02), (0.35, 0, 0))
    for x in (-0.78, -0.42):
        box("timberdark", (x, -0.54, 0.1), (0.05, 0.22, 0.2))
    box("timberdark", (0, 0.58, 0.62), (0.44, 0.06, 0.1))
    for s in (-1, 1):
        box("timberdark", (0.2 * s, 0.5, 0.68), (0.04, 0.2, 0.2))


@research
@hung(0.25)
def sounding_reel():
    """The reel, which turns about x."""
    limb("sack", (-0.13, 0, 0), (0.13, 0, 0), 0.11, n=9)
    for s in (-1, 1):
        limb("timber", (0.13 * s, 0, 0), (0.15 * s, 0, 0), 0.18, n=10)
    path("iron", [(0.15, 0, 0), (0.28, 0, 0), (0.28, 0, 0.18), (0.38, 0, 0.18)], 0.018, n=4)


@research
@grounded
def sounding_weight():
    """The weight, with its point on the ground. It rises along the line."""
    cone("dark", (0, 0, 0.14), 0.02, 0.15, 0.28, n=8)
    cone("dark", (0, 0, 0.4), 0.15, 0.13, 0.24, n=8)
    ring("brass", (0, 0, 0.42), 0.145, 0.025, n=9)


@research
@pinned
def sounding_packed():
    """The three legs tied round the weight, on one shoulder. It lies along y."""
    for x, z in ((-0.06, 0), (0.06, 0), (0, 0.09)):
        limb("timber", (x, -0.62, z), (x, 0.62, z), 0.045, 0.035, n=5)
    for y in (-0.36, 0.3):
        limb("side_color", (0, y - 0.05, 0.03), (0, y + 0.05, 0.03), 0.125, n=8)
    limb("dark", (0, -0.12, 0.03), (0, 0.18, 0.03), 0.15, n=8)


@research
def buried_deposit():
    """A place the Sounding Line found: broken ground, a stake, and bits of the Good that lies below. 2 by 2."""
    rnd = random.Random(3)
    cone("earth", (0, 0, 0.03), 0.95, 0.85, 0.06, n=11)
    cone("earthdark", (0.05, 0.05, 0.07), 0.5, 0.45, 0.03, n=9)
    for k in range(9):
        a, q = k * 2 * PI / 9, rnd.uniform(0.1, 0.2)
        ball("earth" if k % 2 else "dirt", (0.72 * math.cos(a), 0.72 * math.sin(a), 0.06), (q * 1.3, q, q * 0.8), (0, 0, k), sub=1)
    for k in range(7):
        a, r = rnd.uniform(0, 2 * PI), rnd.uniform(0.05, 0.42)
        ball("goods", (0.05 + r * math.cos(a), 0.05 + r * math.sin(a), 0.1), rnd.uniform(0.07, 0.13), (k, k, k), sub=1)
    limb("timber", (0.6, 0.45, 0), (0.6, 0.45, 1.1), 0.035, n=5)
    box("side_color", (0.8, 0.45, 0.95), (0.36, 0.03, 0.24))


@research
def common_store():
    """One round roof for everything, with a door for each side of the colony. 5 by 5."""
    cone("stonedark", (0, 0, 0.08), 2.42, 2.36, 0.16, n=16)
    cone("brick", (0, 0, 0.75), 2.05, 2.0, 1.2, n=16)
    cone("stonelight", (0, 0, 1.38), 2.1, 2.1, 0.1, n=16)
    cone("slate", (0, 0, 1.86), 2.36, 0.95, 0.92, n=16)
    cone("timberdark", (0, 0, 1.4), 2.38, 2.38, 0.06, n=16)
    for k in range(16):
        a = (k + 0.5) * PI / 8
        limb("slatelight", (2.33 * math.cos(a), 2.33 * math.sin(a), 1.47), (0.95 * math.cos(a), 0.95 * math.sin(a), 2.34), 0.035, n=4)
    # The upper ring, all windows, under a cap in the Side's colour
    cone("timber", (0, 0, 2.5), 0.86, 0.86, 0.4, n=16)
    for k in range(8):
        a = k * PI / 4
        lit(0.86 * math.cos(a), 0.86 * math.sin(a), 2.52, 0.34, 0.22, a + PI / 2)
    cone("side_color", (0, 0, 2.98), 1.08, 0.16, 0.6, n=16)
    ball("brass", (0, 0, 3.32), 0.13, sub=1)
    # Eight doors under porches, four wide ones and four narrow
    for k in range(8):
        with at(0, 0, 0, k * PI / 4):
            w = 0.95 if k % 2 == 0 else 0.6
            box("stonelight", (0, -2.0, 0.68), (w + 0.24, 0.14, 1.1))
            box("timberdark", (0, -2.07, 0.62), (w, 0.06, 0.96))
            box("lamp", (0, -2.1, 0.96), (w * 0.8, 0.04, 0.2))
            for q in (-1, 1):
                box("iron", (0.25 * w * q, -2.1, 0.5), (0.05, 0.04, 0.6))
            if k % 2 == 0:
                box("side_color", (0, -2.2, 1.3), (w + 0.4, 0.46, 0.08), (0.35, 0, 0))
                box("plank", (0, -2.22, 0.13), (w + 0.2, 0.36, 0.1))
    for a, make in ((0.4, _crate), (2.7, _crate), (4.3, _crate)):
        make(2.12 * math.cos(a), 2.12 * math.sin(a), 0.16, 0.3)
    for a in (1.2, 3.55, 5.1):
        _barrel(2.14 * math.cos(a), 2.14 * math.sin(a), 0.16, 0.14, 0.38)


# --- Signs that a technology is at work ----------------------------------------------

# Small things that stand beside, or on, what exists already. None is a building.


def _sign(m, w, h, z=0.85):
    """A post with a board that leans back; what is made inside `with _sign(...):` lies on its front."""
    limb("timber", (0, 0.05, 0), (0, 0.05, z), 0.04, n=5)
    box("timberdark", (0, 0, z), (w + 0.08, 0.05, h + 0.08), (-0.45, 0, 0))
    box(m, (0, -0.022, z - 0.012), (w, 0.05, h), (-0.45, 0, 0))
    return at(0, -0.03, z, tilt=(-0.45, 0))


@research
def sign_swing():
    """Swing Crews: two arrows, for a building that shares its crew with another."""
    with _sign("limewash", 0.6, 0.36):
        for s in (-1, 1):
            box("side_color", (0, -0.03, 0.08 * s), (0.34, 0.03, 0.06))
            for q in (-1, 1):
                box("side_color", (0.16 * s, -0.03, 0.08 * s + 0.045 * q), (0.17, 0.03, 0.055), (0, 0.75 * q * s, 0))


@research
def sign_rations():
    """Ration Cards: the board beside a store. The loaves are apart: half of one is Short, three are a Feast."""
    _sign("board", 0.72, 0.42)


def _loaf(x, half=False):
    with at(0, -0.03, 0.85, tilt=(-0.45, 0)):
        if half:
            limb("hay", (x + 0.02, -0.05, 0), (x - 0.08, -0.05, 0), 0.14, 0.07, n=8)
            limb("bone", (x + 0.02, -0.05, 0), (x + 0.03, -0.05, 0), 0.12, n=8)
        else:
            ball("hay", (x, -0.05, 0), (0.12, 0.06, 0.16), sub=2)
            for z in (-0.06, 0.03):
                box("bone", (x, -0.115, z), (0.13, 0.03, 0.025), (0, 0.4, 0))


@research
@grounded
def sign_rations_short():
    _loaf(0, True)


@research
@grounded
def sign_rations_normal():
    _loaf(0)


@research
@grounded
def sign_rations_feast():
    for x in (-0.23, 0, 0.23):
        _loaf(x)


@research
def sign_contract():
    """Standing Contracts: a scroll with a seal, before a Market Post or an HQ. "goods" is what was promised."""
    with _sign("paper", 0.4, 0.5, 0.95):
        for z in (-0.26, 0.26):
            limb("paper", (-0.23, -0.02, z), (0.23, -0.02, z), 0.05, n=7)
        for k in range(3):
            box("ink", (-0.02, -0.03, 0.14 - k * 0.09), (0.26 - 0.06 * (k == 2), 0.02, 0.03))
        ball("red", (0.1, -0.04, -0.14), (0.06, 0.03, 0.06), sub=1)
        box("goods", (-0.1, -0.05, -0.14), (0.12, 0.06, 0.12))


@research
def sign_post():
    """Standing Army: the shield of a post, with a rack that food and Ammo are brought to."""
    limb("timber", (0, 0.05, 0), (0, 0.05, 1.12), 0.045, n=5)
    with at(0, 0, 1.15, tilt=(-0.4, 0)):
        box("side_color", (0, 0, 0.05), (0.42, 0.06, 0.36))
        surface("side_color", [(-0.21, -0.03, -0.13), (0.21, -0.03, -0.13), (0, -0.03, -0.38)], [(0, 1, 2), (2, 1, 0)])
        for q in (-1, 1):
            for z in (-0.06, 0.08):
                box("limewash", (0.08 * q, -0.035, z), (0.2, 0.03, 0.06), (0, 0.65 * q, 0))
    box("plank", (0, 0.12, 0.2), (0.8, 0.3, 0.05))
    for x in (-0.35, 0.35):
        box("timberdark", (x, 0.12, 0.1), (0.06, 0.26, 0.2))
    _sack(-0.2, 0.12, 0.22, 0.1)
    box("iron", (0.18, 0.12, 0.3), (0.26, 0.2, 0.15))


@research
def sign_rush():
    """Rush Order: a red flag, a lamp and a stamp in the ground before the one that is served."""
    limb("timberdark", (0, 0, 0), (0, 0, 2.3), 0.045, n=5)
    surface("red", [(0.02, 0, 2.2), (0.02, 0, 1.6), (0.75, 0, 1.9)], [(0, 1, 2), (2, 1, 0)])
    ball("lamp_storm", (0, 0, 2.4), 0.13, sub=2)
    ring("side_color", (0, 0, 0.05), 0.4, 0.05, n=14)
    for k in range(4):
        a = k * PI / 2 + PI / 4
        limb("timberdark", (0.3 * math.cos(a), 0.3 * math.sin(a), 0), (0, 0, 0.6), 0.025, n=4)


@research
def convoy_pennant():
    """Convoys: the pennant of a Cart that travels in one, 0.75 high. It stands on the edge of the bed."""
    limb("timberdark", (0, 0, 0), (0, 0, 0.75), 0.014, n=4)
    surface("side_color", [(0, 0, 0.74), (0, 0, 0.5), (0, 0.4, 0.62)], [(0, 1, 2), (2, 1, 0)])


@research
@pinned
def levy_pitchfork():
    """Citizen Levy: what a Worker holds while the bell counts. It is held at its pin and points to -Y."""
    limb("timber", (0, 0.45, -0.05), (0, -0.4, 0.05), 0.018, n=5)
    box("steel", (0, -0.41, 0.052), (0.18, 0.025, 0.025))
    for x in (-0.08, 0, 0.08):
        limb("steel", (x, -0.41, 0.052), (x, -0.64, 0.09), 0.013, 0.005, n=4)


# --- What the later technologies build ------------------------------------------------


@research
def everburning_furnace():
    """One fire with a door of its own for Metal (left), Glass (front) and Steel (right). 5 by 5, 5.4 high."""
    cone("stonedark", (0, 0, 0.1), 2.45, 2.38, 0.2, n=12)
    cone("firebrick", (0, 0, 1.0), 1.75, 1.45, 1.7, n=12)
    cone("iron", (0, 0, 1.9), 1.53, 1.49, 0.16, n=12)
    cone("firebrick", (0, 0, 2.7), 1.4, 0.8, 1.5, n=12)
    cone("side_color", (0, 0, 3.5), 0.9, 0.88, 0.24, n=12)
    cone("firebrick", (0, 0, 4.3), 0.76, 0.62, 1.5, n=12)
    cone("stonedark", (0, 0, 5.12), 0.7, 0.84, 0.24, n=12)
    cone("lamp", (0, 0, 5.24), 0.6, 0.6, 0.04, n=12)
    for z, r in ((0.7, 1.68), (1.3, 1.58), (2.4, 1.22), (2.9, 1.0), (4.0, 0.72), (4.55, 0.66)):
        cone("firebricklight", (0, 0, z), r + 0.03, r + 0.01, 0.07, n=12)
    # Slits between the ribs, so that the fire shows from every side
    for k in range(12):
        a = (k + 0.5) * PI / 6
        x, y = math.cos(a), math.sin(a)
        limb("iron", (1.42 * x, 1.42 * y, 1.95), (0.82 * x, 0.82 * y, 3.42), 0.05, n=4)
        if k % 2:
            box("lamp", (1.18 * x, 1.18 * y, 2.35), (0.07, 0.2, 0.5), (0, -0.38, a))
    # A door, a hearth and what comes out of it, on three sides; the fuel goes in behind
    for turn, make in ((-PI / 2, "metal"), (0, "glassware"), (PI / 2, "steel"), (PI, "fuel")):
        with at(0, 0, 0, turn):
            box("stone", (0, -1.55, 0.78), (1.3, 0.6, 1.2))
            box("stonelight", (0, -1.6, 1.42), (1.46, 0.74, 0.12))
            box("iron", (0, -1.86, 0.74), (0.86, 0.06, 0.86))
            box("lamp", (0, -1.9, 0.74), (0.66, 0.05, 0.66))
            for q in (-0.18, 0, 0.18):
                box("iron", (q, -1.93, 0.74), (0.04, 0.03, 0.66))
            if make == "metal":
                for k in range(3):
                    for i in range(3 - k):
                        box("copper", (0.95 + (i + k / 2) * 0.2, -1.65, 0.25 + k * 0.1), (0.18, 0.42, 0.09), top=0.8)
            elif make == "steel":
                for k in range(3):
                    box("steel", (1.12, -1.65, 0.26 + k * 0.11), (0.7, 0.14, 0.05))
                    for s in (-1, 1):
                        box("steel", (1.12, -1.65 + 0.07 * s, 0.26 + k * 0.11), (0.7, 0.03, 0.09))
            elif make == "glassware":
                for i in range(3):
                    box("poollight", (0.95 + 0.14 * i, -1.6, 0.46), (0.03, 0.5, 0.5), (0, 0.12, 0))
                box("timber", (1.08, -1.6, 0.22), (0.5, 0.5, 0.06))
            else:
                for i, q in enumerate((0.24, 0.2, 0.17, 0.22)):
                    ball("coal", (0.9 + 0.17 * i, -1.6 - 0.12 * (i % 2), 0.28), q, (i, i, 0), sub=1)
    limb("copper", (-1.05, 1.05, 0.2), (-1.05, 1.05, 2.4), 0.11, n=8)
    limb("copper", (-1.05, 1.05, 2.4), (-0.6, 0.6, 2.7), 0.11, n=8)


@research
@grounded
def everburning_cracks():
    """The cracks of a furnace that went cold. It must be built again from the ground."""
    for turn in (0.5, 2.6, 4.7):
        with at(0, 0, 0, turn):
            path("black", [(-0.1, -1.68, 0.3), (0.12, -1.62, 0.8), (-0.12, -1.56, 1.3), (0.08, -1.46, 1.75), (-0.1, -1.3, 2.2), (0.06, -1.02, 2.9), (-0.05, -0.86, 3.3)], 0.055, n=4)
            path("black", [(-0.12, -1.56, 1.3), (-0.42, -1.5, 1.6), (-0.4, -1.36, 1.95)], 0.045, n=4)


# --- Lifting, floating and buried -------------------------------------------------------

LEVEL = 2.0  # One Elevation level.


@research
def cliff_hoist():
    """The foot of a crane, for the ground above a Cliff that is before it. 2 by 2; its jib turns on it."""
    box("timberdark", (0, 0, 0.08), (1.9, 1.9, 0.16))
    for i in range(6):
        box("plank", (-0.78 + i * 0.312, 0, 0.18), (0.29, 1.84, 0.05))
    cone("iron", (0, 0.1, 0.28), 0.42, 0.36, 0.18, n=12)
    # A drum with its crank, the weight and a lamp at the edge
    for s in (-1, 1):
        box("timberdark", (-0.62 + 0.26 * s, 0.62, 0.42), (0.06, 0.4, 0.5))
    limb("sack", (-0.86, 0.62, 0.52), (-0.38, 0.62, 0.52), 0.17, n=9)
    box("stone", (0.62, 0.6, 0.42), (0.5, 0.5, 0.42))
    box("side_color", (0.62, 0.6, 0.66), (0.54, 0.54, 0.07))
    for s in (-1, 1):
        limb("timber", (0.86 * s, -0.86, 0.2), (0.86 * s, -0.86, 0.85), 0.04, n=5)
        limb("sack", (0.86 * s, -0.86, 0.75), (0.86 * s, 0.86, 0.75), 0.018, n=4)
        limb("timber", (0.86 * s, 0.86, 0.2), (0.86 * s, 0.86, 0.85), 0.04, n=5)
        ball("lamp", (0.86 * s, -0.86, 0.94), 0.09, sub=1)


@research
@grounded
def hoist_jib():
    """The mast and the jib, whose rope hangs 1.75 before its middle at 2.5. It turns round its mast."""
    limb("timber", (0, 0, 0), (0, 0, 2.3), 0.12, 0.09, n=8)
    limb("timber", (0, 0.55, 2.1), (0, -1.85, 2.62), 0.075, 0.055, n=6)
    limb("timberdark", (0, 0, 1.1), (0, -1.0, 2.42), 0.05, n=5)
    limb("sack", (0, 0.5, 2.12), (0, 0.45, 0.35), 0.018, n=4)
    limb("iron", (0, 0, 2.3), (0, 0, 2.8), 0.05, n=6)
    limb("sack", (0, 0, 2.78), (0, -1.75, 2.62), 0.018, n=4)
    ring("iron", (0, -1.75, 2.52), 0.11, 0.03, (0, PI / 2, 0), 10)
    box("side_color", (0, 0.42, 2.14), (0.24, 0.34, 0.26), (-0.2, 0, 0))
    box("side_color", (0, -0.75, 2.4), (0.2, 0.5, 0.17), (-0.2, 0, 0))


@research
@hung(1.0)
def hoist_rope():
    """One metre of rope below its pin. Stretch it to the platform."""
    limb("sack", (0, 0, 0), (0, 0, -1.0), 0.022, n=4)


@research
@hung(0.6)
def hoist_platform():
    """What goes up and down: a platform on four ropes, whose floor lies 0.6 below its pin."""
    box("plank", (0, 0, -0.56), (0.7, 0.7, 0.07))
    for x in (-0.24, 0.24):
        box("timberdark", (x, 0, -0.6), (0.09, 0.7, 0.05))
    for x in (-0.32, 0.32):
        for y in (-0.32, 0.32):
            limb("sack", (x, y, -0.55), (0, 0, 0), 0.014, n=3)
    ring("iron", (0, 0, 0.0), 0.05, 0.02, (PI / 2, 0, 0), 7)


@research
def hoist_landing():
    """Where it comes down, at the foot of the Cliff. 1 by 1."""
    box("timberdark", (0, 0, 0.04), (0.98, 0.98, 0.08))
    for i in range(4):
        box("plank", (-0.345 + i * 0.23, 0, 0.09), (0.21, 0.94, 0.04))
    for x in (-0.44, 0.44):
        for y in (-0.44, 0.44):
            box("side_color", (x, y, 0.16), (0.1, 0.1, 0.2))


@research
def balloon_mast():
    """A mast with a high platform, where a balloon moors. 2 by 2, 4 high; two of them make a line."""
    for a in range(4):
        q = a * PI / 2 + PI / 4
        x, y = math.cos(q), math.sin(q)
        box("stonedark", (1.12 * x, 1.12 * y, 0.08), (0.26, 0.26, 0.16), (0, 0, q))
        limb("timber", (1.12 * x, 1.12 * y, 0.1), (0.42 * x, 0.42 * y, 2.2), 0.06, n=5)
    for turn in range(4):
        with at(0, 0, 0, turn * PI / 2):
            limb("timberdark", (-0.72, -0.72, 0.4), (0.42, -0.42, 1.7), 0.028, n=4)
            limb("timberdark", (-0.56, -0.56, 1.1), (0.56, -0.56, 1.1), 0.03, n=4)
    box("plank", (0, 0, 2.24), (1.3, 1.3, 0.09))
    for turn in range(3):
        with at(0, 0, 0, (turn + 1) * PI / 2):
            box("side_color", (0, -0.63, 2.5), (1.3, 0.04, 0.2))
    for x in (-0.62, 0.62):
        for y in (-0.62, 0.62):
            limb("timber", (x, y, 2.2), (x, y, 2.66), 0.035, n=4)
    limb("timber", (0.45, 0.45, 2.2), (0.45, 0.45, 4.0), 0.055, 0.04, n=6)
    ring("brass", (0.45, 0.45, 3.75), 0.13, 0.03, n=10)
    ball("lamp", (0.45, 0.45, 4.05), 0.1, sub=1)
    # The windsock, and the lift for the Goods
    cone("red", (0.7, 0.45, 3.45), 0.05, 0.12, 0.4, (0, -PI / 2, 0), n=7)
    for s in (-1, 1):
        limb("timber", (0.13 * s, -0.95, 0), (0.13 * s, -0.66, 2.26), 0.028, n=4)
    for k in range(8):
        limb("timber", (-0.13, -0.92 + k * 0.034, 0.24 + k * 0.27), (0.13, -0.92 + k * 0.034, 0.24 + k * 0.27), 0.018, n=4)


@research
@grounded
def balloon():
    """The balloon, whose basket stands on its origin. It flies along -Y, 2.9 high."""
    n, rows = 12, ((0.16, 0.95), (0.55, 1.25), (0.86, 1.7), (0.92, 2.1), (0.74, 2.5), (0.4, 2.76), (0.0, 2.86))
    for k in range(n):
        m = "side_color" if k % 4 < 2 else "canvas"
        for (r0, z0), (r1, z1) in zip(rows, rows[1:]):
            a, b = 2 * PI * k / n, 2 * PI * (k + 1) / n
            corners = [(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
                       (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)]
            surface(m, corners if r1 else corners[:3], [(0, 1, 2, 3)] if r1 else [(0, 1, 2)])
    ring("timberdark", (0, 0, 2.1), 0.93, 0.03, n=12)
    ring("iron", (0, 0, 0.95), 0.17, 0.025, n=10)
    box("plank", (0, 0, 0.18), (0.5, 0.62, 0.3), top=1.12)
    box("timberdark", (0, 0, 0.35), (0.6, 0.73, 0.05))
    ball("lamp", (0, 0, 0.8), (0.08, 0.08, 0.13), sub=1)
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb("sack", (0.27 * sx, 0.33 * sy, 0.35), (0.45 * sx, 0.45 * sy, 1.38), 0.012, n=3)
        ball("sack", (0.31 * sx, 0, 0.2), (0.07, 0.09, 0.11), sub=1)
    box("timber", (0, 0.42, 0.42), (0.05, 0.3, 0.05))
    box("side_color", (0, 0.6, 0.5), (0.03, 0.26, 0.3))


@research
def balloon_fallen():
    """A balloon that somebody shot down, with its crate beside it."""
    ball("canvas", (0.1, 0.2, 0.06), (0.95, 0.72, 0.24), sub=2)
    for x, y, r in ((-0.35, 0.15, 0.4), (0.45, 0.35, -0.3)):
        ball("side_color", (x, y, 0.13), (0.36, 0.5, 0.22), (0, 0, r), sub=1)
    ring("timberdark", (0.1, 0.2, 0.16), 0.75, 0.03, (0.15, 0.1, 0), 12)
    box("plank", (-0.2, -0.65, 0.2), (0.5, 0.62, 0.3), (0.9, 0.3, 0.4), top=1.12)


def _bank(x0, x1, y0, y1, seed):
    """Dug earth beside a trench."""
    rnd = random.Random(seed)
    steps = max(1, round(max(x1 - x0, y1 - y0) / 0.22))
    for k in range(steps):
        t = (k + 0.5) / steps
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        w = rnd.uniform(0.11, 0.15)
        ball("earth" if k % 3 else "dirt", (x, y, 0.03), (w, w, rnd.uniform(0.09, 0.14)), (0, 0, k), sub=1)


@research
def trench_straight():
    """An open trench with its pipe along y, on one cell. Its ends are flush."""
    box("black", (0, 0, 0.012), (0.42, 1.0, 0.024))
    for s in (-1, 1):
        box("earthdark", (0.24 * s, 0, 0.03), (0.08, 1.0, 0.06))
        _bank(0.36 * s, 0.36 * s, -0.45, 0.45, 3 + s)
    limb("copper", (0, -0.5, 0.075), (0, 0.5, 0.075), 0.075, n=8)
    limb("iron", (0, -0.06, 0.075), (0, 0.06, 0.075), 0.1, n=8)


@research
def trench_turn():
    """A trench that comes in from the front and leaves to the right."""
    box("black", (0, -0.15, 0.012), (0.42, 0.7, 0.024))
    box("black", (0.35, 0, 0.012), (0.3, 0.42, 0.024))
    _bank(-0.36, -0.36, -0.45, 0.36, 5)
    _bank(-0.2, 0.45, 0.36, 0.36, 6)
    _bank(0.4, 0.4, -0.42, -0.36, 7)
    path("copper", [(0, -0.5, 0.075), (0, -0.12, 0.075), (0.12, 0, 0.075), (0.5, 0, 0.075)], 0.075, n=8)
    ball("iron", (0.05, -0.05, 0.075), 0.11, sub=1)


@research
def trench_end():
    """The end where somebody still digs. The trench comes in from the front."""
    box("black", (0, -0.2, 0.012), (0.42, 0.6, 0.024))
    for s in (-1, 1):
        _bank(0.36 * s, 0.36 * s, -0.45, 0.1, 8 + s)
    _bank(-0.25, 0.25, 0.26, 0.26, 11)
    ball("earth", (0.3, 0.34, 0.08), (0.2, 0.16, 0.2), sub=1)
    limb("copper", (0, -0.5, 0.075), (0, -0.1, 0.075), 0.075, n=8)
    limb("iron", (0, -0.12, 0.075), (0, -0.06, 0.075), 0.1, n=8)
    limb("timber", (0.3, 0.34, 0.15), (0.12, 0.3, 0.85), 0.022, n=4)
    box("steel", (0.315, 0.345, 0.14), (0.15, 0.03, 0.2), (0.05, -0.25, 0))


@research
def pipe_end():
    """Where a buried pipe comes up beside a building. "goods" is what flows. 1 by 1."""
    cone("concrete", (0, 0, 0.06), 0.42, 0.38, 0.12, n=10)
    limb("copper", (0, 0, 0.1), (0, 0, 0.75), 0.12, n=9)
    ball("copper", (0, 0, 0.78), 0.14, sub=1)
    limb("copper", (0, 0, 0.78), (0, 0.42, 0.78), 0.11, n=9)
    limb("iron", (0, 0.36, 0.78), (0, 0.46, 0.78), 0.17, n=10)
    for z in (0.18, 0.56):
        limb("iron", (0, 0, z - 0.03), (0, 0, z + 0.03), 0.17, n=10)
    limb("goods", (0, 0, 0.3), (0, 0, 0.46), 0.145, n=9)
    limb("iron", (0, 0, 0.85), (0, 0, 1.02), 0.035, n=6)
    limb("side_color", (0.26, -0.18, 0.1), (0.26, -0.18, 0.5), 0.04, n=5)


@research
@grounded
def pipe_valve():
    """The wheel on the pipe. It turns about its upright."""
    ring("red", (0, 0, 0.03), 0.2, 0.03, n=12)
    for k in range(2):
        a = k * PI / 2
        limb("red", (0.19 * math.cos(a), 0.19 * math.sin(a), 0.03), (-0.19 * math.cos(a), -0.19 * math.sin(a), 0.03), 0.02, n=4)


# --- Wounded, sown and sheltered ----------------------------------------------------------


@research
@pinned
def stretcher():
    """Two poles and a canvas at the height of hands, for one who carries at each end. It lies along y."""
    for s in (-1, 1):
        limb("timber", (0.23 * s, -0.95, 0), (0.23 * s, 0.95, 0), 0.026, n=5)
        limb("timberdark", (0.23 * s, -0.6, -0.12), (0.23 * s, -0.6, 0), 0.02, n=4)
        limb("timberdark", (0.23 * s, 0.6, -0.12), (0.23 * s, 0.6, 0), 0.02, n=4)
    box("canvas", (0, 0, -0.02), (0.44, 1.3, 0.035))
    box("white", (0, 0.52, 0.03), (0.32, 0.2, 0.07))
    box("limewash", (0, -0.5, 0.003), (0.3, 0.26, 0.02))
    box("healgreen", (0, -0.5, 0.017), (0.2, 0.07, 0.02))
    box("healgreen", (0, -0.5, 0.017), (0.07, 0.2, 0.02))


@research
@pinned
def stretcher_blanket():
    """The blanket over whoever lies on it."""
    prism("blanket", (0, -0.16, 0), (0.44, 0.8, 0.2), "y")
    box("blanket", (0, -0.16, 0.03), (0.46, 0.82, 0.06))
    box("limewash", (0, 0.2, 0.07), (0.44, 0.1, 0.1))


COLORS.update({"weed": "4c4a6a", "weedlight": "6f6a96", "weedrot": "4a4132", "weedrotlight": "6a5c40"})
_WEEDS = ((-0.28, -0.26, 0.9), (0.24, -0.3, 1.0), (0.0, 0.02, 1.15), (-0.3, 0.26, 1.0), (0.28, 0.28, 0.85))


def _weed(x, y, h, leaf, light, seed, droop=0.0):
    """A dark plant of blades that stand, or hang, round a stalk."""
    rnd = random.Random(seed)
    for k in range(5):
        a = k * 2 * PI / 5 + rnd.uniform(0, 1)
        out = 0.12 + 0.1 * droop
        tip = (x + out * 1.3 * math.cos(a), y + out * 1.3 * math.sin(a), h * (0.75 - 0.6 * droop) + 0.02)
        mid = (x + out * 0.6 * math.cos(a), y + out * 0.6 * math.sin(a), h * (0.6 - 0.15 * droop))
        limb(leaf if k % 2 else light, (x, y, 0.02), mid, 0.045, 0.05, n=4)
        limb(leaf if k % 2 else light, mid, tip, 0.05, 0.005, n=4)


def _soil():
    for i in range(3):
        box("earthdark", (-0.3 + i * 0.3, 0, 0.015), (0.2, 0.94, 0.03), top=0.8)


@research
def stormweed_field():
    """What stands round a field of stormweed: posts, a low rope and a flag. 3 by 3."""
    e = 1.4
    for x, y in ((-e, -e), (e, -e), (e, e), (-e, e), (-e, 0), (e, 0), (0, e)):
        limb("timberdark", (x, y, 0), (x, y, 0.42), 0.045, 0.035, n=5)
    for a, b in (((-e, -e), (-e, 0)), ((-e, 0), (-e, e)), ((-e, e), (0, e)), ((0, e), (e, e)), ((e, e), (e, 0)), ((e, 0), (e, -e))):
        low = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0.26)
        limb("plank", (*a, 0.36), low, 0.016, n=4)
        limb("plank", low, (*b, 0.36), 0.016, n=4)
    limb("timber", (e, e, 0), (e, e, 1.3), 0.04, n=5)
    box("side_color", (e - 0.27, e, 1.1), (0.48, 0.03, 0.32))
    for x in (-e, e):
        ball("side_color", (x, -e, 0.46), 0.075, sub=1)


@research
def stormweed_sown():
    """Black seeds in three furrows, on any ground at all. One cell."""
    _soil()
    for i in range(3):
        for k in range(5):
            ball("weedlight", (-0.3 + i * 0.3, -0.38 + k * 0.19, 0.045), 0.03, sub=1)


@research
def stormweed_growing():
    _soil()
    for i, (x, y, h) in enumerate(_WEEDS):
        _weed(x, y, h * 0.42, "weed", "weedlight", i)


@research
def stormweed_ripe():
    """Ripe, with pods that glow. There is a minute."""
    _soil()
    for i, (x, y, h) in enumerate(_WEEDS):
        _weed(x, y, h * 0.85, "weed", "weedlight", i)
        ball("lamp_dust", (x, y, h * 0.8), (0.11, 0.11, 0.15), sub=1)
        ball("lamp_dust", (x + 0.12, y - 0.06, h * 0.5), 0.07, sub=1)


@research
def stormweed_rotten():
    _soil()
    for i, (x, y, h) in enumerate(_WEEDS):
        _weed(x, y, h * 0.4, "weedrot", "weedrotlight", i, 1.0)
    for x, y in ((0.1, -0.15), (-0.12, 0.2), (0.3, 0.05)):
        cone("weedrot", (x, y, 0.035), 0.16, 0.12, 0.03, n=7)


COLORS.update({"firebrick": "9c4a38", "firebricklight": "bd7a5e"})
GHOST["glass_dome"] = "bfe6ee"
SPAN = 5.25  # The radius of the Great Dome, whose glass covers a circle ten cells wide.
_ROWS = tuple((SPAN * math.cos(t), 0.55 + 3.9 * math.sin(t)) for t in (0, 0.3, 0.6, 0.9, 1.2, PI / 2))


def _pane(k, j, r=0.0):
    """The corners of a pane between two of sixteen ribs."""
    a, b = (2 * PI * (k + q) / 16 - PI / 2 - PI / 16 for q in (0, 1))
    (r0, z0), (r1, z1) = _ROWS[j], _ROWS[j + 1]
    r0, r1 = r0 + r, max(r1 + r, 0) if j < 4 else 0
    return [(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
            (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)]


def _glass(gone=()):
    m = mat("glass_dome")
    m.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.08
    for k in range(16):
        for j in range(5):
            if (k, j) not in gone and not (k % 4 == 0 and j == 0):
                corners = _pane(k, j, -0.03)
                surface("glass_dome", corners[:3] if j == 4 else corners, [(0, 1, 2)] if j == 4 else [(0, 1, 2, 3)])


@research
def great_dome():
    """The ribs and the wall of the Great Dome, with a gateway to each side. 11 by 11, 4.8 high."""
    for k in range(16):
        if k % 4:
            a = 2 * PI * k / 16 - PI / 2
            w = 2 * SPAN * math.sin(PI / 16)
            with at(0, 0, 0, a + PI / 2):
                y = -SPAN * math.cos(PI / 16)
                box("concrete", (0, y, 0.24), (w, 0.3, 0.48))
                box("side_color", (0, y, 0.52), (w, 0.34, 0.1))
        for j in range(5):
            p = _pane(k, j)
            limb("steel", p[0], p[3], 0.055, n=5)
            if j and j < 5:
                limb("steel", p[0], p[1], 0.035, n=4)
    # The gateways, wide enough for a road
    for turn in range(4):
        with at(0, 0, 0, turn * PI / 2):
            y = -SPAN * math.cos(PI / 16)
            for s in (-1, 1):
                box("concrete", (0.78 * s, y, 0.75), (0.42, 0.5, 1.5))
                ball("lamp", (0.78 * s, y - 0.27, 1.2), 0.09, sub=1)
            box("concrete", (0, y, 1.55), (1.98, 0.5, 0.2))
            box("side_color", (0, y, 1.7), (1.98, 0.54, 0.12))
    # What keeps it up
    cone("steel", (0, 0, 4.47), 0.5, 0.34, 0.16, n=12)
    ring("lamp_blue", (0, 0, 4.57), 0.36, 0.05, n=14)
    ball("lamp_blue", (0, 0, 4.66), 0.15, sub=2)


@research
@grounded
def great_dome_glass():
    _glass()


@research
@grounded
def great_dome_glass_broken():
    """What is left of the glass, with panes missing and splinters below them."""
    gone = {(k, j) for k in range(16) for j in range(5) if (k * 5 + j * 7) % 11 < 4}
    _glass(gone)
    rnd = random.Random(6)
    for k in range(34):
        a, r = rnd.uniform(0, 2 * PI), rnd.uniform(1.0, 4.7)
        with at(r * math.cos(a), r * math.sin(a), 0.03, rnd.uniform(0, 6)):
            q = rnd.uniform(0.1, 0.22)
            surface("poollight", [(-q, 0, 0), (q, -q * 0.5, 0.01), (q * 0.4, q, 0.02)], [(0, 1, 2)])


@research
@pinned
def great_dome_gate():
    """One leaf of a gate, shut, along +x from its hinge."""
    box("steel", (0.285, 0, 0.17), (0.56, 0.1, 1.32))
    box("side_color", (0.285, -0.055, 0.35), (0.42, 0.03, 0.2))
    box("side_color", (0.285, 0.055, 0.35), (0.42, 0.03, 0.2))
    for z in (-0.25, 0.7):
        box("iron", (0.285, 0, z), (0.57, 0.14, 0.08))


# --- The sky and the neighbours --------------------------------------------------------------


@research
def weather_engine():
    """A horn that sends a cloud up, between four coils, with three levers before it. 5 by 5, 4.6 high."""
    cone("stonedark", (0, 0, 0.1), 2.45, 2.36, 0.2, n=12)
    cone("iron", (0, 0.3, 0.5), 1.4, 1.25, 0.7, n=14)
    cone("copper", (0, 0.3, 1.25), 1.15, 0.7, 0.9, n=14)
    ring("brass", (0, 0.3, 1.68), 0.73, 0.08, n=16)
    cone("copper", (0, 0.3, 2.2), 0.6, 0.62, 1.1, n=14)
    ring("side_color", (0, 0.3, 2.25), 0.66, 0.12, n=16)
    cone("copper", (0, 0.3, 3.2), 0.62, 1.32, 0.95, n=16)
    ring("brass", (0, 0.3, 3.68), 1.33, 0.08, n=18)
    cone("dark", (0, 0.3, 3.68), 1.24, 1.24, 0.04, n=16)
    # Four coils at the corners, and the pipes to them
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = 1.6 * sx, 0.25 + 1.3 * sy
            cone("concrete", (x, y, 0.32), 0.42, 0.36, 0.3, n=9)
            limb("dark", (x, y, 0.4), (x, y, 1.95), 0.14, n=8)
            for k in range(5):
                ring("copper", (x, y, 0.7 + k * 0.23), 0.27 - 0.015 * k, 0.055, n=11)
            ball("lamp_blue", (x, y, 2.1), 0.22, sub=2)
            limb("iron", (x, y, 0.45), (0.9 * sx, 0.3 + 0.7 * sy, 0.45), 0.09, n=6)
    # The desk of the levers, whose three lamps are apart
    box("iron", (0, -1.75, 0.5), (2.0, 0.6, 0.62))
    box("side_color", (0, -1.75, 0.83), (2.1, 0.7, 0.08))
    for x in (-0.65, 0, 0.65):
        box("black", (x, -1.8, 0.88), (0.12, 0.5, 0.03))
        box("brass", (x, -2.06, 0.6), (0.4, 0.03, 0.26))
    # What each lever does, cut in brass: now, back, worse
    surface("ink", [(-0.75, -2.08, 0.7), (-0.55, -2.08, 0.7), (-0.65, -2.08, 0.5)], [(0, 1, 2), (2, 1, 0)])
    for q in (-0.05, 0.05):
        box("ink", (q, -2.08, 0.6), (0.045, 0.02, 0.18))
    for q in (-0.08, 0, 0.08):
        box("ink", (0.65 + q, -2.08, 0.6), (0.04, 0.02, 0.18), (0, 0.5, 0))


@research
@grounded
def weather_engine_fan():
    """The fan in the mouth of the horn. It turns about its upright."""
    ball("brass", (0, 0, 0.12), (0.22, 0.22, 0.16), sub=1)
    for k in range(6):
        a = k * PI / 3
        box("steel", (0.62 * math.cos(a), 0.62 * math.sin(a), 0.1), (0.95, 0.34, 0.04), (0.45, 0, a))


@research
@grounded
def weather_engine_cloud():
    """What the horn has blown up into the sky. Its origin is under its middle."""
    for x, y, z, r in ((0, 0, 0.55, 0.62), (-0.7, 0.1, 0.45, 0.45), (0.72, -0.05, 0.42, 0.48), (0.25, 0.45, 0.4, 0.42), (-0.25, -0.42, 0.38, 0.42), (1.15, 0.1, 0.34, 0.28), (-1.12, 0, 0.36, 0.27)):
        ball("stonedark" if z < 0.4 else "concrete", (x, y, z), (r, r, r * 0.72), sub=2)


def _lever(knob):
    limb("steel", (0, 0, 0), (0, 0, 0.62), 0.035, n=6)
    ball(knob, (0, 0, 0.68), 0.11, sub=1)
    limb("iron", (-0.09, 0, 0), (0.09, 0, 0), 0.06, n=7)


@research
@pinned
def lever_now():
    """A lever, upright. It turns about x."""
    _lever("lamp_storm")


@research
@pinned
def lever_back():
    _lever("lamp_calm")


@research
@pinned
def lever_worse():
    _lever("lamp_omen")


@research
def free_port():
    """What makes a Market Post a Free Port: an arch before it, a white flag with an anchor, and lamps. It fits its 4 by 3."""
    for s in (-1, 1):
        box("stonelight", (1.82 * s, -1.42, 0.12), (0.3, 0.3, 0.24))
        limb("timber", (1.82 * s, -1.42, 0.1), (1.82 * s, -1.42, 2.55), 0.075, n=6)
        limb("timber", (1.82 * s, -1.42, 1.9), (1.3 * s, -1.42, 2.4), 0.05, n=5)
    box("timber", (0, -1.42, 2.45), (3.9, 0.14, 0.16))
    points = [(-1.8 + k * 0.45, -1.46, 2.34 - 0.22 * math.sin(k * PI / 8)) for k in range(9)]
    path("coal", points, 0.014, n=3)
    for x, y, z in points[1:-1]:
        ball("lamp", (x, y, z - 0.08), 0.085, sub=1)
    # The board on the arch, tilted to the camera, with the anchor on both sides
    for turn in (0, PI):
        with at(0, -1.42, 2.86, turn), at(0, -0.13, 0, tilt=(-0.4, 0)):
            box("side_color", (0, 0.03, 0), (1.16, 0.05, 0.86))
            box("limewash", (0, 0, 0), (1.0, 0.05, 0.7))
            box("navy", (0, -0.04, -0.02), (0.07, 0.03, 0.42))
            box("navy", (0, -0.04, 0.11), (0.26, 0.03, 0.06))
            ring("navy", (0, -0.04, 0.24), 0.055, 0.022, (PI / 2, 0, 0), 9)
            for s in (-1, 1):
                box("navy", (0.09 * s, -0.04, -0.21), (0.22, 0.03, 0.065), (0, -0.5 * s, 0))


@research
def port_marker():
    """A post on the edge of the circle in which nobody attacks. 1 by 1; put eight of them round it."""
    cone("stonelight", (0, 0, 0.07), 0.24, 0.2, 0.14, n=9)
    for k in range(4):
        cone("navy" if k % 2 else "limewash", (0, 0, 0.27 + k * 0.24), 0.105 - k * 0.008, 0.1 - k * 0.008, 0.24, n=8)
    ball("lamp_calm", (0, 0, 1.2), 0.13, sub=2)
    cone("iron", (0, 0, 1.34), 0.13, 0.03, 0.08, n=8)


@research
def assembly_table():
    """A ring of eight seats round a table, with a place for the law in its middle. 5 by 5."""
    cone("stonedark", (0, 0, 0.05), 2.45, 2.4, 0.1, n=20)
    cone("paving", (0, 0, 0.11), 2.28, 2.28, 0.03, n=20)
    ring("stonelight", (0, 0, 0.12), 2.3, 0.05, n=20)
    cone("side_color", (0, 0, 0.13), 1.5, 1.5, 0.02, n=20)
    cone("timberdark", (0, 0, 0.35), 0.55, 0.4, 0.46, n=10)
    cone("timberdark", (0, 0, 0.6), 1.12, 1.16, 0.06, n=20)
    cone("plank", (0, 0, 0.65), 1.16, 1.16, 0.06, n=20)
    cone("canvas", (0, 0, 0.685), 0.9, 0.9, 0.012, n=20)
    for k in range(8):
        with at(0, 0, 0, k * PI / 4 + PI / 8):
            box("timber", (0, -1.72, 0.35), (0.56, 0.46, 0.08))
            for s in (-1, 1):
                box("timberdark", (0.22 * s, -1.72, 0.22), (0.07, 0.4, 0.22))
                box("timberdark", (0.22 * s, -1.97, 0.66), (0.07, 0.07, 0.6))
            box("timber", (0, -1.97, 0.82), (0.54, 0.06, 0.3))
            box("paper", (0, -0.95, 0.69), (0.24, 0.18, 0.012), (0, 0, 0.2))
            cone("brass", (0.24, -0.86, 0.75), 0.03, 0.045, 0.12, n=7)
    for k in range(4):
        with at(0, 0, 0, k * PI / 2):
            limb("timberdark", (0, -2.2, 0.1), (0, -2.2, 1.5), 0.05, n=5)
            ball("lamp", (0, -2.2, 1.6), 0.12, sub=1)


@research
@grounded
def assembly_law():
    """The law that holds until the next Storm: a scroll that hangs over the table and is read from both sides."""
    limb("timberdark", (0, 0, 0), (0, 0, 1.75), 0.04, n=5)
    for turn in (0, PI):
        with at(0, 0, 1.45, turn), at(0, -0.24, 0, tilt=(-0.5, 0)):
            box("paper", (0, 0, 0), (0.8, 0.03, 0.9))
            for z in (-0.47, 0.47):
                limb("timber", (-0.47, 0, z), (0.47, 0, z), 0.05, n=7)
            for q in range(4):
                box("ink", (0, -0.025, 0.28 - q * 0.14), (0.56 - 0.2 * (q == 3), 0.02, 0.045))
            ball("red", (0.2, -0.03, -0.3), (0.09, 0.03, 0.09), sub=1)


# --- Smaller things of the later technologies --------------------------------------------------


@research
def powder_charge():
    """Blasting Powder: a bundle under a rock, with a fuse whose spark is its lamp. It fits one cell."""
    for x, y, z in ((-0.11, 0, 0.1), (0.11, 0, 0.1), (0, 0, 0.28)):
        limb("red", (x, -0.3, z), (x, 0.3, z), 0.1, n=8)
        limb("sack", (x, -0.31, z), (x, 0.31, z), 0.07, n=8)
    for y in (-0.15, 0.15):
        box("timberdark", (0, y, 0.17), (0.44, 0.05, 0.36), top=0.45)
    path("sack", [(0, -0.31, 0.28), (0.02, -0.45, 0.3), (0.2, -0.55, 0.12), (0.34, -0.42, 0.05)], 0.018, n=4)
    ball("lamp", (0.34, -0.42, 0.08), 0.06, sub=1)


@research
def sign_master():
    """Master Works: a star over a hammer, for the one building where every piece counts as two."""
    with _sign("navy", 0.5, 0.5, 0.95):
        for k in range(5):
            a = k * 2 * PI / 5
            box("gold", (0.09 * math.sin(a), -0.035, 0.06 + 0.09 * math.cos(a)), (0.1, 0.03, 0.2), (0, a, 0), top=0.1)
        box("limewash", (0, -0.035, -0.16), (0.3, 0.03, 0.04))
        box("limewash", (0.13, -0.035, -0.16), (0.07, 0.04, 0.14))


@research
def pattern_kit():
    """Standard Patterns: the parts of a building in one crate, which one Worker puts up. 1 by 1."""
    box("plank", (0, 0, 0.22), (0.78, 0.6, 0.36))
    for x in (-0.37, 0.37):
        box("timberdark", (x, 0, 0.23), (0.07, 0.64, 0.42))
    for k in range(3):
        box("woodlight", (-0.22 + 0.1 * k, 0.02, 0.5), (0.07, 0.5, 0.3), (0, 0.12, 0))
    ring("steel", (0.18, 0, 0.5), 0.14, 0.045, (PI / 2, 0, 0.3), 9)
    box("side_color", (0, -0.31, 0.24), (0.42, 0.03, 0.22))
    for x in (-0.12, 0, 0.12):
        ring("limewash", (x, -0.33, 0.24), 0.045, 0.014, (PI / 2, 0, 0), 8)


@research
def ear_trumpet():
    """Paid Ears: a horn against a wall, which is behind it, with a coin on a string. Only its owner sees it."""
    limb("brass", (0, 0.12, 0.85), (0, -0.05, 0.8), 0.045, n=7)
    cone("brass", (0, -0.17, 0.92), 0.045, 0.17, 0.32, (0.7, 0, 0), n=10)
    limb("black", (0, -0.273, 1.042), (0, -0.276, 1.046), 0.13, n=10)
    limb("brass", (0, -0.05, 0.8), (0, -0.09, 0.82), 0.05, n=7)
    limb("timberdark", (0, 0.12, 0), (0, 0.12, 0.9), 0.03, n=5)
    limb("sack", (0.1, 0.1, 0.8), (0.1, 0.05, 0.5), 0.01, n=3)
    limb("gold", (0.1, 0.06, 0.44), (0.1, 0.03, 0.44), 0.075, n=10)
    limb("timberdark", (0, 0.12, 0.8), (0.1, 0.1, 0.8), 0.015, n=4)


@research
def parcel_gift():
    """Envoys: a gift with a ribbon. "goods" is what is in it."""
    box("goods", (0, 0, 0.12), (0.28, 0.26, 0.24))
    box("limewash", (0, 0, 0.125), (0.07, 0.27, 0.25))
    box("limewash", (0, 0, 0.125), (0.29, 0.07, 0.25))
    for s in (-1, 1):
        ball("limewash", (0.06 * s, 0, 0.28), (0.07, 0.03, 0.045), (0, 0.4 * s, 0), sub=1)


@research
def envoy_flag():
    """Envoys: the flag and the bench of whoever stays at a settlement for you."""
    limb("timberdark", (0, 0, 0), (0, 0, 2.0), 0.04, n=5)
    box("side_color", (0.3, 0, 1.75), (0.56, 0.035, 0.4))
    box("limewash", (0.3, 0, 1.5), (0.56, 0.04, 0.1))
    ball("brass", (0, 0, 2.03), 0.06, sub=1)
    box("plank", (0.35, -0.12, 0.26), (0.6, 0.24, 0.05))
    for x in (0.12, 0.58):
        box("timberdark", (x, -0.12, 0.13), (0.05, 0.2, 0.24))


@research
def marque_hook():
    """Letters of Marque: the captor's cloth and hook over the bed of a Cart that was taken."""
    limb("iron", (0, 0.05, 0), (0, 0.05, 0.6), 0.018, n=5)
    path("iron", [(0, 0.05, 0.6), (0, -0.02, 0.72), (0, -0.14, 0.7), (0, -0.16, 0.6)], 0.018, n=5)
    surface("side_color", [(0, 0.05, 0.56), (0, 0.05, 0.24), (0, 0.42, 0.2), (0, 0.3, 0.38), (0, 0.46, 0.52)], [(0, 1, 2, 3), (3, 2, 1, 0), (0, 3, 4), (4, 3, 0)])
