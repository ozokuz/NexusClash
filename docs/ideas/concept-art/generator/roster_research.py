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
