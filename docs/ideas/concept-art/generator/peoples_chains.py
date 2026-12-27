"""The three chains of events: The Egg, The Heir, Probably and The Company from Elsewhere. See
roster_peoples.py."""

import math
import random

from build_models import C, PI, SN, box, cone, human, limb, path, sheet
from peoples_parts import K, P, peoples
from pictures import at, ball, dyed, fattened, picture, pinned, ring, surface, without

# --- The Egg -----------------------------------------------------------------------

EGG = 0.95  # The egg is taller than a house: 2.5 m.


def _egg(keep):
    with at(s=EGG), without(P, "patch", "guy"):
        picture(P["the_egg"], lambda m, middle: (0, -0.2, -0.1) if keep(m, middle) else None)


def _is_rope(m, middle):
    return m == "cloth"


def _is_egg(m, middle):
    return m not in ("cloth", "dirt", "rock", "ash", "grey")


@peoples
def egg():
    """The egg, 2.4 across and 2.7 high. Its Lamp is the crack: brighter as it hatches."""
    _egg(_is_egg)


@peoples
@pinned(0.0)
def egg_ropes():
    """Ropes round it for the 8 who haul it, with ends to -Y."""
    _egg(_is_rope)


@peoples
def egg_crater():
    """The crater on 5 by 5."""
    _egg(lambda m, middle: not _is_rope(m, middle) and not _is_egg(m, middle))


@peoples
def egg_shell():
    """What is left when it hatched."""
    rnd = random.Random(8)
    n = 12
    low = [(1.05 * C(i * 2 * PI / n), 1.05 * SN(i * 2 * PI / n)) for i in range(n)]
    tops = [0.55 + 0.4 * (i % 2) + rnd.uniform(-0.1, 0.1) for i in range(n)]
    base = [(0.45 * x, 0.45 * y, 0.02) for x, y in low]
    rim = [(x * 1.05, y * 1.05, z) for (x, y), z in zip(low, tops)]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    surface("shellgrey", base + rim, faces)
    surface("yolk", [(x * 0.97, y * 0.97, z + 0.01) for x, y, z in base + rim], [face[::-1] for face in faces])
    for x, y, a in ((1.5, -0.8, 0.4), (-1.3, -1.2, 2.0), (0.4, -1.6, 1.0)):
        with at(x, y, 0.05, r=a, tilt=(0.3, 0)):
            surface("shellgrey", [(-0.3, -0.2, 0), (0.25, -0.25, 0.05), (0.3, 0.2, 0), (0, 0.32, 0.06), (0, 0, 0.13)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)])


def _scale(m, x, y, z, w, h, rot=(0, 0, 0)):
    box(m, (x, y, z), (w, 0.35 * w, h), rot=rot, top=0.45)


@peoples
def mother_scale():
    """One of her scales, 0.9 high: a small part of 40 Steel."""
    box("slate", (0, 0, 0.42), (0.6, 0.12, 0.84), rot=(-0.25, 0, 0.3), top=0.5)
    box("steel", (0, -0.05, 0.4), (0.4, 0.1, 0.6), rot=(-0.25, 0, 0.3), top=0.5)
    box("slate", (0.35, 0.2, 0.05), (0.5, 0.75, 0.08), rot=(0.05, 0.1, 0.9), top=0.7)


def _dragon(k, child):
    """A scaled beast that walks to -Y, 1 high at the back for k = 1. Its legs are apart."""
    with at(s=k):
        ball("slate", (0, 0.05, 0.78), (0.42, 0.72, 0.4), sub=2)
        ball("moth", (0, -0.05, 0.62), (0.36, 0.62, 0.3), sub=2)
        big = 1.25 if child else 0.85
        path("slate", [(0, -0.5, 0.85), (0, -0.85, 1.1), (0, -1.1, 1.3)] if not child else [(0, -0.45, 0.85), (0, -0.7, 1.05)], 0.26, 0.19, n=7)
        with at(0, -1.2 if not child else -0.8, 1.35 if not child else 1.18, s=big):
            box("slate", (0, 0, 0), (0.36, 0.42, 0.3), top=0.85)
            box("shellgrey", (0, -0.33, -0.05), (0.28, 0.32, 0.18), top=0.8)
            for s in (-1, 1):
                ball("glow_amber", (0.17 * s, -0.1, 0.06), 0.055 if not child else 0.075)
                limb("bone", (0.12 * s, 0.12, 0.12), (0.2 * s, 0.4, 0.32), 0.05, 0.01, n=5)
        path("slate", [(0, 0.6, 0.75), (0.05, 1.05, 0.55), (0.18, 1.5, 0.3), (0.42, 1.8, 0.15)] if not child else [(0, 0.6, 0.7), (0.05, 0.95, 0.45), (0.15, 1.15, 0.2)], 0.25, 0.05, n=7)
        for i in range(6 if not child else 4):
            t = i / 5
            _scale("mothdark" if i % 2 else "stonedark", 0, -0.45 + 1.1 * t, 1.17 - 0.35 * abs(t - 0.45), 0.3, 0.3, rot=(-0.4, 0, PI / 2))
        if not child:
            for s in (-1, 1):
                for i in range(4):
                    _scale("stonedark" if i % 2 else "mothdark", 0.38 * s, -0.35 + 0.3 * i, 0.9, 0.26, 0.3, rot=(0, -0.5 * s, PI / 2))


def _dragon_legs(k, pair):
    with at(s=k):
        for i, y in enumerate((-0.38, 0.45)):
            s = 1 if (i + pair) % 2 else -1
            path("slate", [(0.3 * s, y, 0.7), (0.45 * s, y + 0.05, 0.38), (0.42 * s, y - 0.05, 0.06)], 0.15, 0.1, n=6)
            box("stonedark", (0.42 * s, y - 0.12, 0.05), (0.22, 0.3, 0.1), top=0.8)


@peoples
@pinned(0.0)
def egg_child():
    """What hatched: 1.7 high, clumsy and always hungry. Its legs are apart."""
    _dragon(1.15, True)


@peoples
@pinned(0.0)
def egg_child_legs_a():
    _dragon_legs(1.15, 0)


@peoples
@pinned(0.0)
def egg_child_legs_b():
    _dragon_legs(1.15, 1)


@peoples
@pinned(0.0)
def egg_mother():
    """How big the mother is: very. 5.4 high and 11 long."""
    _dragon(3.5, False)


@peoples
@pinned(0.0)
def egg_mother_legs_a():
    _dragon_legs(3.5, 0)


@peoples
@pinned(0.0)
def egg_mother_legs_b():
    _dragon_legs(3.5, 1)


# --- The Heir, Probably ------------------------------------------------------------


def _heir(m, middle):
    if math.hypot(middle.x + 0.62, middle.y + 0.12) < 0.5 and middle.z < 0.8 and middle.x < -0.45:
        return 1
    return 2 if math.hypot(middle.x - 0.72, middle.y + 0.72) < 0.42 and middle.z < 0.75 else 0


@peoples
def heir():
    """With a paper crown and a coat that is too big. A Unit's size."""
    with at(s=K), dyed(side_color="wine"):
        picture(P["the_heir_probably"], lambda m, middle: (0, 0, 0) if _heir(m, middle) == 0 else None)


@peoples
def heir_suitcase():
    """The first clue: 0.6 long."""
    with at(s=K), dyed(side_color="teal"):
        picture(P["the_heir_probably"], lambda m, middle: (0.6, 0.12, 0) if _heir(m, middle) == 1 and m != "skin" else None)


@peoples
def heir_hen():
    """The second clue, and what they leave behind. A Unit, but a small and round one: 0.5 high."""
    with fattened(1.2), at(r=-0.5, s=0.75):
        picture(P["the_heir_probably"], lambda m, middle: (-0.72, 0.72, 0) if _heir(m, middle) == 2 else None)


@peoples
def old_nurse():
    """The third clue. A Unit's size, with an apron and knitting."""
    with at(s=K):
        human("skin", "slate", "slate", (0.2, -0.45, 1.05), (-0.2, -0.45, 1.05), w=0.92, head=0.17, hz=1.6, robe=True)
        box("white", (0, -0.24, 0.75), (0.45, 0.06, 1.1), rot=(-0.13, 0, 0), top=0.7)
        ball("white", (0, 0.04, 1.7), (0.19, 0.18, 0.13))
        ball("stonelight", (0, 0.2, 1.75), 0.1)
        for s in (-1, 1):
            limb("steel", (0.2 * s, -0.47, 1.02), (-0.08 * s, -0.55, 1.3), 0.012, n=4)
        sheet("red", (-0.12, -0.52, 1.1), (0.12, -0.52, 1.1), (0.14, -0.5, 0.65), (-0.1, -0.5, 0.7))


@peoples
def envoy():
    """Of the old empire, with a scroll and a feather on the helmet. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="wine", legs="cloth", left=(0.35, -0.42, 1.25), right=(-0.45, -0.2, 0.9))
        cone("brass", (0, 0, 1.72), 0.21, 0.13, 0.2, n=8)
        path("white", [(0, 0.02, 1.8), (0, 0.1, 2.1), (0, 0.32, 2.15)], 0.06, 0.02, n=5)
        sheet("ochre", (-0.27, 0.17, 1.35), (0.27, 0.17, 1.35), (0.38, 0.42, 0.2), (-0.38, 0.42, 0.2))
        limb("paper", (0.2, -0.45, 1.28), (0.55, -0.45, 1.28), 0.06, n=7)
        box("ochre", (0, -0.17, 1.2), (0.1, 0.03, 0.4), rot=(-0.06, 0, 0))


@peoples
def title_shop():
    """The shop that sells titles for 20 Credits: 2 by 2, 1.9 high, with a crown over it."""
    box("plank", (0, 0.1, 0.05), (1.8, 1.5, 0.1))
    box("plum", (0, 0.35, 0.9), (1.6, 0.9, 1.6))
    box("black", (0, -0.11, 1.0), (1.2, 0.04, 0.8))
    box("wood", (0, -0.25, 0.55), (1.5, 0.35, 0.1))
    for i in range(6):
        x = -0.9 + i * 0.3
        sheet("ochre" if i % 2 else "wine", (x, 0.0, 1.75), (x + 0.3, 0.0, 1.75), (x + 0.3, -0.65, 1.45), (x, -0.65, 1.45))
    for x in (-0.45, 0, 0.45):
        cone("paper", (x, -0.25, 0.66), 0.1, 0.12, 0.1, n=7)
        limb("paper", (x - 0.1, -0.35, 0.63), (x + 0.1, -0.38, 0.63), 0.03, n=5)
    cone("paper", (0, 0.3, 1.82), 0.3, 0.34, 0.2, n=9)
    for i in range(7):
        a = i * 2 * PI / 7
        cone("paper", (0.3 * C(a), 0.3 + 0.3 * SN(a), 2.0), 0.09, 0, 0.22, n=4)


@peoples
def paper_crown():
    """What the Heir leaves to each Side: 0.4 across."""
    cone("paper", (0, 0, 0.08), 0.17, 0.19, 0.16, n=9)
    for i in range(7):
        a = i * 2 * PI / 7
        cone("paper", (0.17 * C(a), 0.17 * SN(a), 0.22), 0.055, 0, 0.14, n=4)
    ball("red", (0, -0.19, 0.1), 0.035)


# --- The Company from Elsewhere ----------------------------------------------------


@peoples
def company_table():
    """The table, the pen and a photograph of a happy town: 2 by 1. The Company stands behind it, at +Y."""
    box("suit", (0, 0, 0.55), (1.5, 0.7, 0.07))
    for x in (-0.65, 0.65):
        for y in (-0.27, 0.27):
            limb("dark", (x, y, 0), (x, y, 0.52), 0.03, n=4)
    box("firm", (0, 0, 0.595), (1.3, 0.55, 0.02))
    box("paper", (-0.15, -0.05, 0.615), (0.3, 0.4, 0.02), rot=(0, 0, 0.1))
    limb("dark", (0.12, -0.1, 0.63), (0.26, 0.08, 0.65), 0.018, 0.008, n=4)
    with at(0.48, 0.1, 0.61, r=0.25, tilt=(-0.2, 0)):
        box("brass", (0, 0, 0.17), (0.42, 0.04, 0.34))
        box("water", (0, -0.025, 0.22), (0.34, 0.02, 0.17))
        box("bean", (0, -0.027, 0.1), (0.34, 0.02, 0.09))
        for x in (-0.09, 0.05):
            box("red", (x, -0.035, 0.16), (0.08, 0.02, 0.09))


@peoples
def company_agent():
    """Polite, in a suit, with a letter for you. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="suit", legs="suit", left=(0.3, -0.48, 1.2), right=(-0.38, -0.15, 0.75))
        cone("suit", (0, 0, 1.72), 0.27, 0.26, 0.03, n=9)
        cone("suit", (0, 0, 1.82), 0.17, 0.16, 0.18, n=9)
        box("white", (0, -0.165, 1.25), (0.14, 0.03, 0.3), top=1.3)
        box("firm", (0, -0.185, 1.22), (0.05, 0.02, 0.27))
        box("paper", (0.3, -0.53, 1.25), (0.26, 0.03, 0.18), rot=(-0.3, 0, 0))
        box("brown", (-0.38, -0.15, 0.55), (0.12, 0.42, 0.3))


def _company_sign(x, y, z, w):
    box("firm", (x, y, z), (w, 0.06, w * 0.28))
    limb("white", (x - w * 0.3, y - 0.03, z), (x - w * 0.3, y - 0.05, z), w * 0.1, n=8)
    box("white", (x + w * 0.1, y - 0.035, z), (w * 0.5, 0.02, w * 0.08))


@peoples
def company_shop():
    """A small shop on a sold plot, on 2 by 2 and 2.1 high. Its window, the Lamp, looks onto your Stockpile."""
    box("stonedark", (0, 0, 0.05), (1.9, 1.8, 0.1))
    box("plaster", (0, 0.1, 0.85), (1.7, 1.45, 1.5))
    box("suit", (0, 0.1, 1.65), (1.85, 1.6, 0.14))
    box("dark", (0.3, -0.63, 0.8), (0.95, 0.05, 0.85))
    box("glow_amber", (0.3, -0.655, 0.8), (0.85, 0.03, 0.75))
    box("dark", (0.3, -0.67, 0.8), (0.04, 0.03, 0.75))
    box("suit", (-0.5, -0.63, 0.6), (0.45, 0.05, 1.0))
    ball("brass", (-0.35, -0.67, 0.6), 0.03)
    _company_sign(0, -0.7, 1.75, 1.3)
    for x in (0.0, 0.3, 0.6):
        box("wood", (x, -0.72, 0.38), (0.2, 0.12, 0.14))


@peoples
def company_workshop():
    """Its workshop, on 4 by 3 and 3 high. Its Lamps are dark when the Company is bankrupt."""
    box("stonedark", (0, 0, 0.06), (3.9, 2.8, 0.12))
    box("plaster", (0, 0.15, 0.95), (3.5, 2.2, 1.7))
    for i in range(3):
        x = -1.17 + i * 1.17
        surface("suit", [(x - 0.58, -1.0, 1.8), (x + 0.58, -1.0, 1.8), (x + 0.58, 1.3, 1.8), (x - 0.58, 1.3, 1.8), (x - 0.58, -1.0, 2.35), (x - 0.58, 1.3, 2.35)],
                [(0, 1, 4), (2, 3, 5), (1, 2, 5, 4), (3, 0, 4, 5)])
        box("glow_amber", (x - 0.59, 0.15, 2.05), (0.03, 1.9, 0.32))
        box("dark", (x, -0.97, 1.15), (0.75, 0.05, 0.6))
        box("glow_amber", (x, -0.99, 1.15), (0.65, 0.03, 0.5))
        box("dark", (x, -1.0, 1.15), (0.04, 0.03, 0.5))
    box("suit", (0, -0.98, 0.4), (0.9, 0.06, 0.6))
    limb("red", (1.4, 0.9, 1.6), (1.4, 0.9, 3.0), 0.2, 0.15, n=8)
    ring("stonedark", (1.4, 0.9, 2.95), 0.17, 0.04, n=8)
    _company_sign(-0.3, -1.05, 1.68, 1.9)
    for x, y, s in ((-1.5, -1.2, 0.36), (-1.15, -1.25, 0.3), (1.5, -1.2, 0.34)):
        box("wood", (x, y, 0.12 + s / 2), (s, s, s), rot=(0, 0, x))


@peoples
def plot_corner():
    """A corner of a sold plot of 6 by 6: a post with a low rail to +X and to -Y."""
    box("white", (0, 0, 0.3), (0.12, 0.12, 0.6))
    box("firm", (0, 0, 0.63), (0.16, 0.16, 0.08))
    box("white", (0.38, 0, 0.4), (0.7, 0.05, 0.08))
    box("white", (0, -0.38, 0.4), (0.05, 0.7, 0.08))
    box("white", (0.72, 0, 0.2), (0.08, 0.08, 0.4))
    box("white", (0, -0.72, 0.2), (0.08, 0.08, 0.4))


@peoples
def plot_sign():
    """SOLD: the Company's board on a plot, 1 by 1 and 1.3 high."""
    for x in (-0.35, 0.35):
        limb("dark", (x, 0, 0), (x, 0, 0.9), 0.03, n=4)
    _company_sign(0, 0, 1.0, 1.0)
