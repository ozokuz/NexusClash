"""The Ruins, which stay where they are, and the Relics, which are carried. See roster_glades.py."""

import math
import random

from build_models import COLORS, PI, box, cone, limb, path
from glades_parts import NOBODY, K, P, glades
from pictures import at, ball, dyed, picture, pinned, ring, surface, without

COLORS.update({"coat": "5b5963", "mouldiron": "4f5357", "sand": "cdb37c", "glassdark": "6f8791"})


# --- Ruins -------------------------------------------------------------------------


@glades
def nail():
    """An iron nail as high as a tower: 5 m, on 2 by 2."""
    with at(0, 0, 0, tilt=(-0.03, 0.1)):
        limb("rust", (0, 0, -0.3), (0, 0, 4.6), 0.28, 0.42, n=8)
        cone("dark", (0, 0, 4.7), 0.85, 0.75, 0.28, n=8)
        cone("rust", (0, 0, 4.88), 0.65, 0.48, 0.1, n=8)
        for z in (1.0, 1.9, 2.8, 3.7):
            ring("dark", (0, 0, z), 0.34 + z * 0.026, 0.035, n=8)
    for i in range(8):
        a = i * PI / 4 + 0.2
        box("rockdark" if i % 2 else "rock", (0.62 * math.cos(a), 0.62 * math.sin(a), 0.2), (0.36, 0.5, 0.5), rot=(-0.5 * math.sin(a), 0.5 * math.cos(a), a), top=0.6)


@glades
@pinned(0.5)
def nail_clouds():
    """The weather that goes round it, 3.6 across: turn it about Y."""
    rnd = random.Random(37)
    for i in range(18):
        a, r, k = i * 2 * PI / 18, rnd.uniform(1.25, 1.55), rnd.uniform(0.28, 0.45)
        ball(("cloud", "cloudlight", "clouddark")[i % 3], (r * math.cos(a), r * math.sin(a), rnd.uniform(-0.12, 0.15)), (k * 1.15, k * 0.9, k * 0.6), rot=(0, 0, a), sub=1)


@glades
def deep_cellar():
    """The door in its hill, on 3 by 3. Its Lamp is the light on the steps."""
    with at(0, 0, 0, s=K), without(P, *NOBODY, "crate"):
        picture(P["deep_cellar"], lambda m, middle: None if m in ("char", "canvas") and middle.y < 0.2 or m in ("wood", "dark") and middle.x > 1.6 else (0, 0, 0))


@glades
def mould():
    """The casting mould as big as a House: two iron halves on a bed, on 3 by 3. `Goods` is what it casts: tint it. Its
    Lamp is the metal that runs in."""
    box("stonedark", (0, 0, 0.12), (2.7, 2.3, 0.24), top=0.96)
    for s in (-1, 1):
        box("mouldiron", (0.62 * s, 0.1, 1.05), (0.7, 1.7, 1.6))
        for y in (-0.55, 0.1, 0.75):
            box("rust", (1.02 * s, y, 1.05), (0.14, 0.18, 1.7))
        limb("dark", (1.0 * s, 0.1, 0.65), (1.3 * s, 0.1, 0.65), 0.1, n=7)
        limb("dark", (1.0 * s, 0.1, 1.45), (1.3 * s, 0.1, 1.45), 0.1, n=7)
        box("stonedark", (1.24 * s, 0.1, 0.9), (0.16, 0.5, 1.4), top=0.8)
    box("black", (0, 0.2, 1.0), (0.56, 1.5, 1.5))
    # What it casts, half out of the gap
    box("goods", (0, -0.75, 0.55), (0.4, 0.5, 0.6), top=0.9)
    cone("goods", (0, -0.75, 0.97), 0.18, 0.1, 0.24, n=8)
    box("glow_amber", (0, -0.6, 1.5), (0.16, 0.1, 0.55))
    # The funnel above
    cone("mouldiron", (0, 0.2, 2.1), 0.22, 0.5, 0.5, n=8)
    cone("glow_amber", (0, 0.2, 2.33), 0.4, 0.4, 0.05, n=8)
    for i, x in enumerate((-0.9, 0.9)):
        limb("dark", (x, -1.0, 0.24), (x, -1.0, 0.75), 0.045, n=5)
        ring("brass", (x, -1.0, 0.85), 0.2, 0.035, (PI / 2, 0, i), 8)


@glades
def road_lamp():
    """A stone lamp of the Lamp Road, on 1 by 1 and 2 high. Its Lamp is dark when nobody feeds it."""
    box("stonedark", (0, 0, 0.1), (0.7, 0.7, 0.2), top=0.85)
    box("stone", (0, 0, 0.75), (0.3, 0.3, 1.15), top=0.75)
    box("stonelight", (0, 0, 1.36), (0.5, 0.5, 0.1))
    box("glow_amber", (0, 0, 1.55), (0.26, 0.26, 0.3), top=1.1)
    for x in (-0.18, 0.18):
        for y in (-0.18, 0.18):
            box("stonedark", (x, y, 1.55), (0.07, 0.07, 0.32))
    cone("stonedark", (0, 0, 1.83), 0.44, 0.06, 0.28, rot=(0, 0, PI / 4), n=4)
    ball("moss", (0.12, -0.17, 0.24), (0.2, 0.15, 0.08))


# --- Relics ------------------------------------------------------------------------


@glades
def relic_stand():
    """What a Relic rests on in a building or on the ground: 0.6 wide, its top at 0.35."""
    cone("stonedark", (0, 0, 0.05), 0.32, 0.29, 0.1, n=8)
    cone("stone", (0, 0, 0.2), 0.2, 0.17, 0.22, n=8)
    cone("brass", (0, 0, 0.33), 0.25, 0.26, 0.04, n=8)


@glades
def honest_bell():
    """The cracked bell in its frame, 0.95 high. Its Lamp is the crack."""
    with at(s=0.32), without(P, *NOBODY, "place"):
        picture(P["honest_bell"], lambda m, middle: None if m == "side_color" else (0, 0, 0))


@glades
def honest_bell_cloth():
    """What a rival wraps it in."""
    cone("canvas", (0, 0, 0.5), 0.26, 0.13, 0.42, n=8)
    ring("wine", (0, 0, 0.62), 0.17, 0.025, n=8)
    for a in (0.3, 2.2, 4.1):
        cone("canvas", (0.2 * math.cos(a), 0.2 * math.sin(a), 0.27), 0.1, 0.03, 0.18, rot=(0.3, 0, a), n=5)


@glades
def empty_coat():
    """The coat that goes to work, with nobody in it. A Unit's size; its scarf has the colour of who employs it."""
    with at(s=0.6), without(P, "light"):
        picture(P["empty_coat"], lambda m, middle: None if m == "wood" else (0, 0, 0))


@glades
def slow_hour():
    """An hourglass, 0.6 high. Its Lamp is the sand: dark until it may be used again."""
    for z in (0.03, 0.57):
        cone("brass", (0, 0, z), 0.2, 0.2, 0.06, n=8)
    for i in range(3):
        a = i * 2 * PI / 3
        limb("brass", (0.16 * math.cos(a), 0.16 * math.sin(a), 0.05), (0.16 * math.cos(a), 0.16 * math.sin(a), 0.55), 0.018, n=4)
    cone("glassdark", (0, 0, 0.44), 0.02, 0.13, 0.2, n=8)
    cone("glassdark", (0, 0, 0.16), 0.13, 0.02, 0.2, n=8)
    with dyed(glow_amber="lamp"):
        cone("glow_amber", (0, 0, 0.45), 0.03, 0.142, 0.13, n=8)
        cone("glow_amber", (0, 0, 0.1), 0.142, 0.05, 0.09, n=8)


@glades
def pocket_star():
    """A spark of the Chained Star in a lantern, 0.55 high."""
    for z in (0.03, 0.4):
        cone("dark", (0, 0, z), 0.17, 0.15, 0.06, n=6)
    for i in range(6):
        a = i * PI / 3
        limb("dark", (0.15 * math.cos(a), 0.15 * math.sin(a), 0.05), (0.15 * math.cos(a), 0.15 * math.sin(a), 0.4), 0.014, n=4)
    ball("star", (0, 0, 0.21), 0.1)
    for i in range(6):
        a, b = i * PI / 3 + 0.5, 0.5 * (-1) ** i
        limb("star", (0, 0, 0.21), (0.17 * math.cos(a), 0.17 * math.sin(a), 0.21 + 0.17 * b), 0.035, 0, n=4)
    ring("dark", (0, 0, 0.49), 0.07, 0.015, (PI / 2, 0, 0), 8)


@glades
def relic_scorch():
    """Where the lantern broke: a burnt round of 2 by 2."""
    n = 11
    surface("char", [(0, 0, 0.02)] + [(math.cos(i * 2 * PI / n) * (0.85 + 0.12 * (i % 3)), math.sin(i * 2 * PI / n) * (0.85 + 0.12 * (i % 2)), 0.01) for i in range(n)],
            [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
    for i in range(4):
        ball("ash", (0.5 * math.cos(i * 1.7), 0.5 * math.sin(i * 1.7), 0.03), (0.13, 0.1, 0.05))
