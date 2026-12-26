"""Map events: their ground, what stands on it, what is carried and led. See rosters.py.

Most are the pictures of docs/ideas/modes/art/map-events, whose parts this reads (pictures.py), at
the size of the game: a person there is 1.9 m high and here about 1.2, so most shrink to K. Nobody
stands in them. A thing that no Side owns has no "side_color"; what a Side brings has.
"""

import math
import random

import build_models
from build_models import COLORS, PI, box, cone, limb, path
from pictures import at, ball, dyed, load, picture, pinned, ring, roster, surface, without

P = load("map-events")
events = roster("events")
K = 0.62
COLORS.update({
    "goods": "c9b48a", "plank": "8f7049", "timberdark": "55402d", "iron": "4a4d52",
    "paving": "8a8780", "pavingmid": "77756f", "pavingdark": "636260", "pavingmoss": "6b7355",
    "basin": "3f6f7c", "basinlight": "5f909b", "kerbstone": "8f8c84", "hull": "7d5a3a", "hulldark": "3d3430",
    "deck": "a5835a", "awning": "7b3b3c", "cream": "cdbf9c",
})


# --- The ground of an event --------------------------------------------------------


def _flags(m, r1, r2, a1, a2, z, gap=0.03):
    """A paving stone between two circles, with its sides sloped to the ground."""
    n = max(1, round((a2 - a1) * r2 / 0.9))
    top, low = [], []
    for r, d in ((r1, gap), (r2, -gap)):
        g = gap / max(r, 0.3)
        for i in range(n + 1):
            a = a1 + g + (a2 - a1 - 2 * g) * i / n
            top.append((math.cos(a) * (r + d), math.sin(a) * (r + d), z))
            low.append((math.cos(a) * (r + d * 0.2), math.sin(a) * (r + d * 0.2), 0))
    k = n + 1
    edge = [*range(k), *range(2 * k - 1, k - 1, -1)]
    faces = [(i, i + 1, k + i + 1, k + i)[::-1] for i in range(n)]
    faces += [(edge[i], edge[(i + 1) % len(edge)], 2 * k + edge[(i + 1) % len(edge)], 2 * k + edge[i])[::-1]
              for i in range(len(edge))]
    surface(m, top + low, faces)


@events
def ground():
    """An old paved circle on 8 by 8 cells, low enough to walk over. Some of its stones are gone."""
    rnd = random.Random(3)
    cone("pavingdark", (0, 0, 0.021), 0.52, 0.5, 0.042, n=10)
    for r1, r2, n in ((0.55, 1.3, 7), (1.3, 2.1, 11), (2.1, 2.95, 15), (2.95, 3.9, 20)):
        turn = rnd.uniform(0, 1)
        for i in range(n):
            if rnd.random() < (0.05 if r1 < 2.5 else 0.16):
                continue
            m = rnd.choice(("paving", "paving", "pavingmid", "pavingmid", "pavingdark", "pavingmoss"))
            _flags(m, r1, r2, turn + i * 2 * PI / n, turn + (i + 1) * 2 * PI / n, rnd.uniform(0.026, 0.038))
    # Four kerbs that say where it begins, from every side.
    for i in range(4):
        with at(r=i * PI / 2 + PI / 4):
            box("kerbstone", (3.62, 0, 0.12), (0.3, 0.62, 0.24), top=0.8)


# --- The Long Barge ----------------------------------------------------------------

HOLDS = (-1.62, -0.24, 1.14)  # The middle of each hold along the barge.


@events
def barge():
    """7 m long, its bow at -X, its holds open and empty. It lies in the basin or on the ground."""
    P["hull"]("hull", 6.7, 2.0, 0.05, 0.7, 0.86, 0.2)
    P["hull"]("hulldark", 6.8, 2.08, 0.58, 0.69, 0.99, 0.2)
    box("deck", (-0.2, 0, 0.73), (4.75, 1.8, 0.14))
    for x in HOLDS:
        for s in (-1, 1):
            box("timberdark", (x, 0.66 * s, 0.86), (1.24, 0.08, 0.2))
            box("timberdark", (x + 0.6 * s, 0, 0.86), (0.08, 1.24, 0.2))
        box("black", (x, 0, 0.8), (1.14, 1.26, 0.02))
    # The cabin at the stern
    box("cream", (2.55, 0, 1.17), (1.0, 1.2, 0.9), top=0.96)
    box("awning", (2.55, 0, 1.67), (1.28, 1.5, 0.12), top=0.88)
    for y in (-0.61, 0.61):
        box("timberdark", (2.55, y, 1.28), (0.5, 0.04, 0.42))
        box("glow_amber", (2.55, y * 1.02, 1.28), (0.4, 0.05, 0.32))
    box("timberdark", (2.03, 0, 1.08), (0.05, 0.46, 0.72))
    limb("iron", (2.8, 0.3, 1.6), (2.8, 0.3, 2.3), 0.1, n=8)
    cone("iron", (2.8, 0.3, 2.33), 0.14, 0.12, 0.1, n=8)
    # Bollards, a lantern at the bow and rope
    for x in (-2.75, 1.9):
        for y in (-0.72, 0.72):
            cone("iron", (x, y, 0.84), 0.07, 0.09, 0.2, n=6)
    limb("iron", (-2.95, 0, 0.8), (-2.95, 0, 1.45), 0.025, n=4)
    ball("glow_amber", (-2.95, 0, 1.52), 0.09)
    ring("cream", (-2.85, 0, 0.79), 0.2, 0.05, n=9)
    # Tyres made of rope, so that the jetty stays whole
    for x in (-2.3, -0.93, 0.45, 1.85):
        for y in (-1.06, 1.06):
            ring("cream", (x, y, 0.42), 0.14, 0.05, rot=(PI / 2, 0, 0), n=8)


@events
@pinned(0.5)
def barge_crane():
    """The derrick by the mast: it turns about its foot, its hook over the holds when unturned."""
    limb("timberdark", (0, 0, 0), (0, 0, 2.2), 0.065, n=6)
    limb("plank", (0, 0, 0.7), (1.35, 0, 2.05), 0.045, n=5)
    limb("dark", (0, 0, 2.15), (1.35, 0, 2.05), 0.012, n=3)
    limb("dark", (1.35, 0, 2.05), (1.35, 0, 1.2), 0.012, n=3)
    ball("iron", (1.35, 0, 1.15), 0.06)
    surface("awning", [(0, 0, 2.2), (0, 0, 1.85), (-0.55, 0.04, 1.95), (-0.5, 0.04, 2.12)], [(0, 1, 2, 3), (3, 2, 1, 0)])


@events
def barge_sign():
    """The board of a hold: what it wants, in the colour of the Good. It hangs with its back at y = 0."""
    box("timberdark", (0, -0.03, 0.17), (0.86, 0.05, 0.34))
    box("goods", (0, -0.065, 0.17), (0.74, 0.03, 0.24))


@events
def barge_crate():
    """One trip of a Worker in a hold, 0.36 wide: the Good's colour on its lid, in a band of the Side's."""
    box("plank", (0, 0, 0.15), (0.33, 0.33, 0.3))
    for s in (-1, 1):
        box("side_color", (0.165 * s, 0, 0.17), (0.03, 0.36, 0.34))
        box("side_color", (0, 0.165 * s, 0.17), (0.36, 0.03, 0.34))
    box("goods", (0, 0, 0.32), (0.3, 0.3, 0.04))


@events
def barge_basin():
    """The water it lies in, 7.7 by 2.6, with a kerb. It stands on the paved circle."""
    n = 28
    def oval(rx, ry, z):
        points = []
        for i in range(n):
            a = 2 * PI * i / n
            c, s = math.cos(a), math.sin(a)
            r = (abs(c) ** 5 + abs(s) ** 5) ** (-1 / 5)
            points.append((rx * r * c, ry * r * s, z))
        return points
    rings = [oval(3.84, 1.32, 0), oval(3.8, 1.28, 0.13), oval(3.6, 1.08, 0.13), oval(3.58, 1.06, 0.06)]
    verts = [p for r in rings for p in r]
    surface("kerbstone", verts, [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i)
                                 for k in range(3) for i in range(n)])
    surface("basin", rings[3], [tuple(range(n))])
    rnd = random.Random(4)
    for _ in range(9):
        x, y, w = rnd.uniform(-3.2, 3.2), rnd.choice((-1, 1)) * rnd.uniform(0.8, 0.98), rnd.uniform(0.2, 0.5)
        surface("basinlight", [(x - w, y, 0.064), (x, y - 0.025, 0.064), (x + w, y, 0.064), (x, y + 0.025, 0.064)], [(0, 1, 2, 3)])


@events
def jetty():
    """Boards low enough to walk on, 6.6 by 1.1, along the front of the barge."""
    rnd = random.Random(6)
    for i in range(22):
        x = -3.15 + i * 0.3
        box("plank" if i % 3 else "deck", (x, rnd.uniform(-0.03, 0.03), 0.035), (0.27, 1.06, 0.07), rot=(0, 0, rnd.uniform(-0.025, 0.025)))
    for x in (-3.2, -1.05, 1.05, 3.2):
        limb("timberdark", (x, 0.5, 0), (x, 0.5, 0.62), 0.075, 0.065, n=6)
        ring("cream", (x, 0.5, 0.4), 0.09, 0.03, n=7)
    for x in (-3.2, 3.2):
        limb("timberdark", (x, -0.46, 0), (x, -0.46, 1.5), 0.05, n=5)
        limb("timberdark", (x, -0.46, 1.45), (x * 0.92, -0.46, 1.45), 0.03, n=4)
        cone("iron", (x * 0.92, -0.46, 1.4), 0.1, 0.03, 0.07, n=6)
        box("glow_amber", (x * 0.92, -0.46, 1.27), (0.12, 0.12, 0.18))
