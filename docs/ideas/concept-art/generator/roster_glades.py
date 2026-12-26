"""Glades: the Cover round them, the stones at their edge, and what each hides. See rosters.py.

What stands in the middle is a picture of docs/ideas/modes/art/glades, whose parts this reads
(pictures.py), at the size of the game: a person there is 1.9 m high and here about 1.2, so most
shrink to K. Nobody stands in them. A cell of the Cover fills 1 by 1 and there are hundreds of them
in a match, so each is a handful of faces in few materials.
"""

import math
import random

import bpy
import build_models
from build_models import COLORS, PI, box, cone, limb, mat, path
from mathutils import Vector
from pictures import at, ball, dyed, load, picture, pinned, ring, roster, surface, without

P = load("glades")
glades = roster("glades")
K = 0.62
# The pictures are dim: these are their colours by the light of a match.
COLORS.update({
    "thicket": "2f5b3a", "thicketdark": "234a34", "thickettop": "3f6f42", "bramble": "4a3b2e",
    "rubble": "77756f", "rubbledark": "56555a", "rubblelight": "95928a",
    "whitestone": "dcd9cd", "whitestonedark": "b4b1a6", "goods": "c9b48a",
    "soil": "57483a", "mud": "54483b", "grass": "5c6b4a", "canvas": "b5a57d", "bark": "5e4a38", "char": "2c2928",
    "wood": "8a6440", "woodlight": "b48b5c", "stone": "85888a", "stonedark": "5f6367", "stonelight": "a5a8a6",
    "rock": "73767a", "rockdark": "54585e", "leafdark": "41654a", "moss": "6b7b48", "brass": "a08347", "rust": "85593f",
    "dark": "3a3a40", "pale": "aca48f",
})
NOBODY = ("crew", "axeman", "lampman", "slab", "plot", "tufts", "light", "stump", "pine", "dead")


# --- The Cover ---------------------------------------------------------------------


def _bush(m, x, y, z, w, h, turn, top=0.72):
    box(m, (x, y, z + h / 2), (w, w, h), rot=(0, 0, turn), top=top)


def _thicket(seed, high):
    """A cell of trees and thorns that nothing sees through. Its crowns lap over the next cell's."""
    rnd = random.Random(seed)
    for i, (x, y) in enumerate(((-0.24, -0.2), (0.25, 0.05), (-0.1, 0.28))):
        x, y = x + rnd.uniform(-0.05, 0.05), y + rnd.uniform(-0.05, 0.05)
        h = high * (1.0, 0.84, 0.92)[i] * rnd.uniform(0.94, 1.06)
        turn = rnd.uniform(0, PI / 2)
        _bush("thicketdark", x, y, 0.0, rnd.uniform(0.5, 0.58), h * 0.52, turn, 1.15)
        _bush("thicket", x, y, h * 0.48, rnd.uniform(0.66, 0.74), h * 0.32, turn + 0.5)
        _bush("thickettop", x, y, h * 0.78, 0.44, h * 0.22, turn + 1.0, 0.6)
    for _ in range(3):
        a = rnd.uniform(0, 2 * PI)
        limb("bramble", (0.38 * math.cos(a), 0.38 * math.sin(a), 0), (0.5 * math.cos(a + 0.7), 0.5 * math.sin(a + 0.7), rnd.uniform(0.5, 0.8)), 0.03, 0.01, n=3)


@glades
def thicket_a():
    _thicket(1, 2.3)


@glades
def thicket_b():
    _thicket(5, 2.6)


@glades
def thicket_c():
    _thicket(9, 2.1)


def _boulder(rnd, m, x, y, z, w, d, h):
    """A block with dented corners, 12 faces."""
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = build_models._finish(m, (x, y, z), (rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), rnd.uniform(0, PI)))
    for v in o.data.vertices:
        up = v.co.z > 0
        v.co = [v.co[i] * s * rnd.uniform(0.62 if up else 0.85, 0.95 if up else 1.08) for i, s in enumerate((w, d, h))]


def _rockfall(seed, high):
    """A cell of what came down the slope, too high to look over."""
    rnd = random.Random(seed)
    _boulder(rnd, "rubbledark", -0.05, 0.05, high * 0.24, 1.0, 0.95, high * 0.56)
    _boulder(rnd, "rubble", 0.1, -0.05, high * 0.6, 0.8, 0.8, high * 0.5)
    _boulder(rnd, "rubblelight", -0.05, 0.08, high * 0.88, 0.52, 0.5, high * 0.3)
    for i in range(4):
        a = i * PI / 2 + rnd.uniform(0.2, 1.2)
        s = rnd.uniform(0.3, 0.42)
        _boulder(rnd, ("rubble", "rubblelight", "rubbledark")[i % 3], 0.4 * math.cos(a), 0.4 * math.sin(a), s * 0.35 + (i % 2) * 0.35, s, s, s * 0.9)


@glades
def rockfall_a():
    _rockfall(2, 1.9)


@glades
def rockfall_b():
    _rockfall(7, 2.3)


@glades
def rockfall_c():
    _rockfall(12, 1.7)


@glades
def rockfall_rest():
    """What stays on a cell of either Cover that was cut: flat, so that anyone walks over it."""
    rnd = random.Random(4)
    for _ in range(7):
        s = rnd.uniform(0.08, 0.16)
        _boulder(rnd, rnd.choice(("rubble", "rubbledark")), rnd.uniform(-0.42, 0.42), rnd.uniform(-0.42, 0.42), 0.015, s, s, 0.06)


# --- Signs -------------------------------------------------------------------------


def _standing(h, lean, mark):
    """A white stone 0.44 wide. Its mark glows on both sides until it is darkened."""
    box("whitestonedark", (0, 0, 0.05), (0.62, 0.48, 0.1), top=0.85)
    with at(tilt=lean):
        box("whitestone", (0, 0, h / 2), (0.46, 0.3, h), top=0.72)
        box("whitestonedark", (0, 0, h * 0.16), (0.49, 0.33, 0.07))
        for s in (-1, 1):
            for z in mark:
                box("glow_green", (0, s * (0.15 - 0.042 * z / h + 0.002), z), (0.15, 0.02, 0.07))


@glades
def standing_stone_a():
    _standing(1.65, (0.03, 0.04), (1.0, 1.15))


@glades
def standing_stone_b():
    _standing(1.35, (-0.04, -0.06), (0.75, 0.9))


@glades
def standing_stone_fallen():
    """The stone of the Twist that counts wrongly: it lies on 1 by 2 cells, broken."""
    box("whitestonedark", (0, 0.72, 0.05), (0.62, 0.48, 0.1), top=0.85)
    box("whitestone", (0.0, 0.66, 0.16), (0.44, 0.3, 0.26), rot=(0.25, 0, 0), top=0.8)
    with at(0.05, 0.36, 0.15, 0.12, tilt=(PI / 2 + 0.03, 0)):
        box("whitestone", (0, 0, 0.6), (0.44, 0.28, 1.15), top=0.74)
        for z in (0.55, 0.7):
            box("glow_green", (0, 0.115, z), (0.15, 0.03, 0.07))


# --- The Camp ----------------------------------------------------------------------


@glades
def camp():
    """A tent and what a crew brings, on 2 by 2 cells. The fire is apart."""
    with at(-0.12, 0.42, 0):
        for s in (-1, 1):
            surface("canvas", [(-0.72, 0.5 * s, 0.02), (0.72, 0.5 * s, 0.02), (0.72, 0, 0.98), (-0.72, 0, 0.98)],
                    [(0, 1, 2, 3)] if s < 0 else [(3, 2, 1, 0)])
            surface("side_color", [(-0.2, 0.505 * s, 0.03), (0.2, 0.505 * s, 0.03), (0.2, 0.005 * s, 1.0), (-0.2, 0.005 * s, 1.0)],
                    [(0, 1, 2, 3)] if s < 0 else [(3, 2, 1, 0)])
            surface("char", [(0.7 * s, -0.42, 0.02), (0.7 * s, 0.42, 0.02), (0.7 * s, 0, 0.9)], [(0, 1, 2)] if s > 0 else [(2, 1, 0)])
            limb("wood", (0.74 * s, 0, 0), (0.74 * s, 0, 1.12), 0.025, n=4)
        limb("wood", (-0.8, 0, 1.0), (0.8, 0, 1.0), 0.022, n=4)
    # Bedrolls, a chest, and a flag on the pole
    for i in range(2):
        limb("wine" if i else "moss", (0.74, 0.1 + 0.24 * i, 0.1), (0.92, 0.1 + 0.24 * i, 0.1), 0.1, n=7)
    box("wood", (-0.7, -0.35, 0.14), (0.36, 0.26, 0.28))
    box("dark", (-0.7, -0.35, 0.29), (0.38, 0.28, 0.05))
    limb("woodlight", (-0.86, 0.42, 0), (-0.86, 0.42, 1.75), 0.022, n=4)
    surface("side_color", [(-0.86, 0.42, 1.72), (-0.86, 0.42, 1.38), (-0.42, 0.36, 1.48), (-0.45, 0.36, 1.66)], [(0, 1, 2, 3), (3, 2, 1, 0)])


@glades
def camp_fire():
    """Its fire, 0.6 across."""
    for i in range(7):
        a = i * 2 * PI / 7
        ball("stone", (0.25 * math.cos(a), 0.25 * math.sin(a), 0.05), (0.08, 0.08, 0.07))
    for a in (0.3, 1.4, 2.5):
        limb("bark", (0.2 * math.cos(a), 0.2 * math.sin(a), 0.04), (-0.12 * math.cos(a), -0.12 * math.sin(a), 0.16), 0.035, n=4)
    cone("glow_amber", (0, 0, 0.2), 0.11, 0, 0.3, n=5)
    cone("glow_amber", (0.07, 0.04, 0.15), 0.07, 0, 0.2, n=4)


# --- The Warm Stove ----------------------------------------------------------------


def _cottage(m, middle):
    """Which parts of the cottage make its roof: all above the walls but the chimney."""
    return middle.z > 2.2 and not (m.startswith("stone") and middle.x > 0.6)


def _stove(roof):
    with at(0.1, 0.35, 0, 0, 0.74), without(P, *NOBODY), dyed(leafdark="roofturf"):
        P["R"].seed("warm_stove")
        picture(P["cottage"], lambda m, middle: (0, 0, 0) if _cottage(m, middle) == roof and m != "moss" else None)


@glades
def warm_stove():
    """The cottage without its roof, on 4 by 3 with its yard in front. Its lamps are the stove."""
    _stove(False)
    # What the roof hides
    for x in (-1.1, -0.35, 0.4):
        limb("bark", (x, -0.65, 1.62), (x, 1.35, 1.62), 0.05, n=4)
    box("char", (0.1, 0.35, 1.6), (2.5, 1.85, 0.04))
    # Breakfast for one, and a stool
    cone("bark", (1.35, -1.15, 0.2), 0.24, 0.22, 0.4, n=8)
    cone("woodlight", (1.35, -1.15, 0.41), 0.21, 0.21, 0.02, n=8)
    cone("steel", (1.3, -1.18, 0.48), 0.09, 0.06, 0.12, n=7)
    cone("woodlight", (1.72, -1.05, 0.26), 0.15, 0.15, 0.05, n=7)
    limb("wood", (1.72, -1.05, 0), (1.72, -1.05, 0.25), 0.05, n=5)
    # Firewood
    for i in range(7):
        x, z = 1.62 + (i % 4) * 0.13 + (i // 4) * 0.065 - 0.12, 0.08 + (i // 4) * 0.14
        limb("bark", (x, 0.1, z), (x, 0.75, z), 0.075, n=6)


@glades
@pinned(0.0)
def warm_stove_roof():
    _stove(True)


@glades
def warm_stove_washing():
    """Washing that is still wet, 1.7 long."""
    for x in (-0.8, 0.8):
        limb("bark", (x, 0, 0), (x, 0, 1.15), 0.035, n=5)
    path("canvas", [(-0.8, 0, 1.1), (0, 0, 1.03), (0.8, 0, 1.1)], 0.01, n=3)
    for x, m, w, h in ((-0.5, "canvas", 0.3, 0.45), (-0.05, "wine", 0.32, 0.38), (0.4, "pale", 0.2, 0.5)):
        box(m, (x, 0, 1.04 - h / 2), (w, 0.03, h), rot=(0.1, 0, 0), top=0.95)


COLORS["roofturf"] = "56683f"
