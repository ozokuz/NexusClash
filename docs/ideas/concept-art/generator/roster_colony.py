"""What the people of Long Combined live by: food, shelter, comforts, healing, watch, gates, trade
and air, and a tree as it grows. See rosters.py.

Granary, Shelter, Watchtower, Market Post and Weather Vane follow their pictures in
docs/ideas/modes/art, made again at the size of the game and for its camera. Nobody stands in them.
What moves, or is shown and hidden, is a model of its own; one that turns does so round a point PIN
above its origin, as every model stands on the ground, and its scene lowers it by that. "lamp" and "goods" are as in roster_logistics.py.
"""

import math

import bpy
import build_models
from build_models import COLORS, GLOW, PI

_others = dict(build_models.MODELS)
from roster_logistics import (  # noqa: E402
    P, _barrel, _chimney_top, _crate, _sack, at, ball, box, cone, limb, path, prism, ring, roof, surface,
)

# The parts above came with models of their own, which stay in logistics.blend.
build_models.MODELS.clear()
build_models.MODELS.update(_others)
shard = P["shard"]

GLOW["lamp_calm"] = "6fd6a4"
GLOW["lamp_omen"] = "ffb03a"
GLOW["lamp_storm"] = "ff4a30"
COLORS.update({
    # The House, whose scene is made in Godot: its colours, for what is built onto it.
    "houseplaster": "e0d1b0", "housestone": "948f85", "housewood": "764c2a",
    # The trees of the Forest World, likewise.
    "treetrunk": "764c2a", "treeleaf": "3a7e46", "treeshoot": "5c9450",
    "limewash": "cfcbbe", "limedark": "a9a698", "healgreen": "3f7f5c", "blanket": "7f9298",
    "pavingdark": "5d6066", "sod": "4c5a33", "sodrock": "5b585c", "bell": "9a7040",
})


def colony(make):
    """Registers the decorated function as colony_<its name>."""
    build_models.MODELS[f"colony_{make.__name__}"] = (make, None)
    return make


def band(x, y, z, d, h, over, wide=0.4, t=0.08, along="x"):
    """A strip in the Side's colour over a roof() of the same d, h and over."""
    a = math.atan2(h, d / 2)
    length = math.hypot(h, d / 2) + over + 0.02
    with at(x, y, z, 0 if along == "x" else PI / 2):
        for s in (1, -1):
            box("side_color", (0, -s * (length / 2) * math.cos(a), h - (length / 2) * math.sin(a) + t),
                (wide, length, t), rot=(s * a, 0, 0))


def grounded(make):
    """Keeps a model that hangs above the ground at its height: build() sets the lowest point on the ground."""
    def made():
        before = set(bpy.data.objects)
        make()
        m = next(o for o in bpy.data.objects if o not in before).data.materials[0].name
        surface(m, [(0, 0, 0), (0.002, 0, 0), (0, 0.002, 0)], [(0, 1, 2)])

    made.__name__ = make.__name__
    return made


PIN = 0.5


def pinned(make):
    """Lifts a model that turns or hangs, so that the point it does so on lies PIN above its origin."""
    @grounded
    def made():
        with at(0, 0, PIN):
            make()

    made.__name__ = make.__name__
    return made


def lit(x, y, z, w, h, r=0.0, frame="timberdark"):
    """A lit window whose front is at -Y before the turn r."""
    with at(x, y, z, r):
        box(frame, (0, 0, 0), (w + 0.1, 0.05, h + 0.1))
        box("lamp", (0, -0.03, 0), (w, 0.03, h))
        box(frame, (0, -0.05, 0), (0.035, 0.02, h))


# --- Food and Houses -------------------------------------------------------------


@colony
def granary():
    """A thatched store on stone feet. 4 by 3, its steps at the front."""
    for x in (-1.25, 0, 1.25):
        for y in (-0.5, 0.95):
            cone("stone", (x, y, 0.2), 0.17, 0.12, 0.4, n=7)
            cone("stonelight", (x, y, 0.44), 0.29, 0.22, 0.1, n=9)
    box("timberdark", (0, 0.2, 0.54), (3.1, 2.1, 0.12))
    box("timber", (0, 0.25, 1.15), (2.7, 1.75, 1.1), top=1.05)
    for i in range(9):
        for y in (-0.66, 1.16):
            box("plank" if i % 3 else "timberdark", (-1.2 + i * 0.3, y, 1.15), (0.24, 0.05, 1.08))
    for i in range(6):
        for s in (-1, 1):
            box("plank" if i % 3 else "timberdark", (1.4 * s, -0.5 + i * 0.3, 1.15), (0.05, 0.24, 1.08))
    prism("timberdark", (0, 0.25, 1.68), (2.75, 1.8, 1.05))
    roof("thatch", 0, 0.25, 1.66, 2.75, 1.85, 1.1, 0.18, 0.28, ridge="thatchdark", ribs=3, rib="thatchdark")
    band(-0.85, 0.25, 1.66, 1.85, 1.1, 0.28, 0.42, 0.12)
    # The door, a wheat ear over it, and the steps
    box("timberdark", (0.25, -0.69, 1.02), (0.72, 0.06, 0.94))
    box("black", (0.25, -0.72, 1.0), (0.54, 0.04, 0.8))
    box("hay", (0.25, -0.74, 0.7), (0.5, 0.06, 0.2), top=0.7)
    for k in range(3):
        box("timber", (0.25, -0.98 - k * 0.17, 0.45 - k * 0.15), (0.8, 0.17, 0.06))
    for s in (-1, 1):
        limb("timberdark", (0.25 + 0.36 * s, -0.8, 0.5), (0.25 + 0.36 * s, -1.39, 0.02), 0.035, n=4)
    # The hoist on the end, with what it lifts
    limb("timber", (1.4, 0.25, 2.42), (1.85, 0.25, 2.42), 0.05, n=5)
    limb("sack", (1.78, 0.25, 2.42), (1.78, 0.25, 1.5), 0.02, n=4)
    ball("sack", (1.78, 0.25, 1.32), (0.17, 0.15, 0.2), sub=1)
    # The cat is on the payroll
    ball("dark", (-0.3, -0.98, 0.7), (0.08, 0.13, 0.1), sub=1)
    ball("dark", (-0.3, -1.1, 0.82), 0.075, sub=1)
    for s in (-1, 1):
        cone("dark", (-0.3 + 0.04 * s, -1.1, 0.9), 0.03, 0, 0.07, n=4)
    box("timberdark", (-0.55, -0.98, 0.54), (0.9, 0.34, 0.1))


@colony
def granary_stock():
    """Six sacks in a row, along x. The scene shows one row for each third that is full."""
    for i in range(3):
        _sack(-0.3 + i * 0.3, 0, 0, 0.17)
    for i in range(2):
        _sack(-0.15 + i * 0.3, 0.02, 0.24, 0.16)
    _sack(0, 0, 0.46, 0.15)


@colony
@grounded
def house_upper_floor():
    """A second storey and its roof on the walls of a House, whose own roof and chimney it replaces."""
    box("housewood", (0, 0, 1.29), (2.24, 2.5, 0.12))
    box("houseplaster", (0, 0, 1.8), (2.06, 2.3, 0.95))
    for x in (-1.03, 1.03):
        for y in (-1.15, 0, 1.15):
            box("housewood", (x, y, 1.8), (0.11, 0.11, 0.95))
    for y in (-1.16, 1.16):
        limb("housewood", (-0.95, y, 1.4), (-0.6, y, 2.2), 0.045, n=4)
        limb("housewood", (0.95, y, 1.4), (0.6, y, 2.2), 0.045, n=4)
    for x in (-0.3, 0.3):
        lit(x, -1.17, 1.85, 0.3, 0.38, frame="housewood")
        lit(x, 1.17, 1.85, 0.3, 0.38, PI, frame="housewood")
    for y in (-0.55, 0.55):
        lit(1.05, y, 1.85, 0.34, 0.36, PI / 2, frame="housewood")
        lit(-1.05, y, 1.85, 0.34, 0.36, -PI / 2, frame="housewood")
    prism("houseplaster", (0, 0, 2.26), (2.1, 2.3, 0.95), "y")
    roof("side_color", 0, 0, 2.24, 2.3, 2.1, 0.98, 0.1, 0.18, along="y", ridge="housewood")
    # The balcony over the door
    box("housewood", (0, -1.33, 1.33), (1.5, 0.3, 0.07))
    box("housewood", (0, -1.46, 1.68), (1.5, 0.05, 0.06))
    for i in range(6):
        box("housewood", (-0.72 + i * 0.288, -1.46, 1.5), (0.05, 0.05, 0.34))
    box("housestone", (0.55, 0.65, 2.95), (0.34, 0.34, 1.0))
    box("stonedark", (0.55, 0.65, 3.46), (0.44, 0.44, 0.1))


@colony
def house_stove():
    """A hearth against the right wall of a House, with a stack twice as thick as its own chimney, which it replaces."""
    box("brick", (1.2, 0.35, 0.55), (0.56, 1.1, 1.1))
    box("stonedark", (1.2, 0.35, 1.13), (0.62, 1.18, 0.1))
    box("brick", (1.2, 0.35, 2.1), (0.5, 0.56, 2.0), top=0.9)
    box("copper", (1.2, 0.35, 2.75), (0.52, 0.58, 0.14))
    box("stonedark", (1.2, 0.35, 3.13), (0.62, 0.68, 0.14))
    box("black", (1.2, 0.35, 3.21), (0.36, 0.42, 0.04))
    box("lamp", (1.2, 0.35, 3.235), (0.2, 0.26, 0.03))
    # Its fire, through the grate outside
    box("iron", (1.455, 0.35, 0.55), (0.04, 0.62, 0.6))
    box("lamp", (1.47, 0.35, 0.55), (0.03, 0.46, 0.42))
    for y in (0.24, 0.46):
        box("iron", (1.485, y, 0.55), (0.02, 0.04, 0.44))
    # The warm windows
    lit(0.45, -1.19, 0.8, 0.4, 0.36, frame="housewood")
    lit(-0.45, 1.12, 0.8, 0.5, 0.36, PI, frame="housewood")
    lit(-0.97, 0.2, 0.8, 0.5, 0.36, -PI / 2, frame="housewood")
    # Firewood under the eaves
    for k in range(3):
        for i in range(3 - k):
            x, z = 1.08 + (i + k / 2) * 0.17, 0.28 + k * 0.145
            limb("bark", (x, -0.95, z), (x, -0.3, z), 0.085, n=6)
            limb("woodlight", (x, -0.96, z), (x, -0.95, z), 0.065, n=6)


# --- Storms ----------------------------------------------------------------------


def _vault(base, walls, cover="sod"):
    """The vault under grass, its front wall and what stands before it. `base` is where the arch starts."""
    if base:
        box(walls, (0, 0.55, base / 2), (3.3, 2.5, base))
        box("stonelight", (0, 0.55, base), (3.42, 2.6, 0.1))
        for s in (-1, 1):
            for y in (-0.3, 0.55, 1.4):
                box("stonedark", (1.7 * s, y, base / 2), (0.2, 0.26, base), top=0.8)
                box("lamp", (1.66 * s, y + 0.42, base * 0.62), (0.05, 0.36, 0.22))
    limb(cover, (0, -0.7, base), (0, 1.75, base), 1.55, n=16)
    for y in (-0.45, 1.45):
        limb("stone", (0, y - 0.07, base), (0, y + 0.07, base), 1.6, n=16)
    limb("side_color", (0, 0.38, base), (0, 0.62, base), 1.6, n=16)
    # The front, and the way in: light behind a door that stands open or shut.
    high = base + 1.45
    box(walls, (0, -0.82, high / 2), (2.5, 0.36, high), top=0.92)
    box("stonelight", (0, -0.82, high + 0.05), (2.5, 0.46, 0.12))
    for s in (-1, 1):
        box("stonedark", (0.62 * s, -1.0, 0.62), (0.2, 0.12, 1.24))
    box("stonedark", (0, -1.0, 1.3), (1.44, 0.14, 0.2))
    box("side_color", (0, -1.06, 1.3), (0.7, 0.06, 0.13))
    box("lamp", (0, -0.99, 0.6), (1.04, 0.03, 1.2))
    for s in (-1, 1):
        for k in range(2):
            for i in range(3 - k):
                ball("sack", ((0.98 + i * 0.27 + k * 0.13) * s, -1.38, 0.1 + k * 0.15), (0.17, 0.12, 0.09), sub=1)
    # Vents, and tufts that nobody mows
    top = base + 1.5
    limb("iron", (0.55, 1.05, top - 0.3), (0.55, 1.05, top + 0.55), 0.09, n=8)
    cone("iron", (0.55, 1.05, top + 0.62), 0.19, 0.04, 0.12, n=8)
    limb("iron", (-0.5, 0.95, top - 0.3), (-0.5, 0.95, top + 0.25), 0.075, n=8)
    ball("lamp", (0, -0.82, high + 0.24), 0.12, sub=1)
    cone("iron", (0, -0.82, high + 0.13), 0.1, 0.08, 0.06, n=8)
    for x, y in ((-0.95, 0.1), (0.95, 0.0), (0.2, 1.1), (-0.8, 1.2)):
        if cover != "sod":
            break  # Nothing grows there.
        z = base + math.sqrt(1.55 ** 2 - x * x)
        for a in (-1, 0, 1):
            cone("moss", (x + 0.06 * a, y + 0.03 * a, z + 0.06), 0.04, 0, 0.2, (0, 0.3 * a, 0), n=4)
    # The post of the bell
    limb("timber", (1.6, -1.72, 0), (1.6, -1.72, 1.5), 0.05, n=5)
    limb("timber", (1.6, -1.72, 1.44), (1.25, -1.72, 1.44), 0.04, n=5)


@colony
def shelter():
    """A half-buried vault for twelve. 4 by 4."""
    _vault(0.0, "stone")


@colony
def shelter_bigger():
    """The same vault on walls of brick, for twenty."""
    _vault(0.85, "brick")


@colony
def shelter_rock():
    """The Shelter of a world without soil, under rubble in place of grass."""
    _vault(0.0, "stone", "sodrock")


@colony
def shelter_rock_bigger():
    _vault(0.85, "brick", "sodrock")


@colony
def shelter_door():
    """The heavy leaf, shut, on its left hinge."""
    box("timber", (0.53, -0.05, 0.6), (1.04, 0.09, 1.18))
    for z in (0.28, 0.92):
        box("iron", (0.53, -0.1, z), (1.0, 0.04, 0.1))
    ring("iron", (0.86, -0.13, 0.6), 0.08, 0.022, (PI / 2, 0, 0), 9)


@colony
@pinned
def bell():
    """A bell that hangs from its origin, so that it can swing."""
    limb("iron", (0, 0, 0.02), (0, 0, -0.08), 0.025, n=5)
    ball("bell", (0, 0, -0.13), (0.1, 0.1, 0.07), sub=1)
    cone("bell", (0, 0, -0.23), 0.17, 0.1, 0.2, n=10)
    cone("copper", (0, 0, -0.335), 0.2, 0.17, 0.05, n=10)
    ball("iron", (0, 0, -0.38), 0.045, sub=1)


@colony
def storm_bell():
    """A frame for the bell, on one cell, for an HQ without one."""
    box("stonedark", (0, 0, 0.07), (0.8, 0.6, 0.14))
    for s in (-1, 1):
        limb("timber", (0.34 * s, 0, 0.1), (0.3 * s, 0, 1.55), 0.05, n=5)
        limb("timberdark", (0.33 * s, 0.24, 0.12), (0.31 * s, 0, 0.75), 0.03, n=4)
        limb("timberdark", (0.33 * s, -0.24, 0.12), (0.31 * s, 0, 0.75), 0.03, n=4)
    box("timber", (0, 0, 1.52), (0.8, 0.1, 0.09))
    roof("side_color", 0, 0, 1.6, 0.8, 0.46, 0.24, 0.05, 0.06, ridge="timberdark")


@colony
def weather_vane():
    """A stone hut under a mast. Its three lamps, its arrow and its cups are apart. 2 by 2."""
    cone("stonedark", (0, 0, 0.09), 0.92, 0.84, 0.18, n=8)
    box("stone", (0, 0, 0.62), (1.1, 1.1, 0.95), top=0.88)
    box("side_color", (0, 0, 1.14), (1.14, 1.14, 0.11))
    box("stonedark", (0, 0, 1.23), (0.7, 0.7, 0.1))
    box("timberdark", (0, -0.55, 0.5), (0.5, 0.06, 0.74))
    box("black", (0, -0.58, 0.48), (0.36, 0.04, 0.64))
    lit(0.53, 0, 0.72, 0.28, 0.24, PI / 2)
    lit(-0.53, 0, 0.72, 0.28, 0.24, -PI / 2)
    for k in range(3):
        a = k * PI * 2 / 3 + PI / 2
        limb("timber", (0.44 * math.cos(a), 0.44 * math.sin(a), 1.15), (0.05 * math.cos(a), 0.05 * math.sin(a), 3.35), 0.045, 0.035, n=5)
    limb("iron", (0, 0, 1.2), (0, 0, 3.95), 0.04, n=6)
    for z in (1.62, 2.14, 2.66, 3.18):
        cone("dark", (0, 0, z), 0.15, 0.15, 0.06, n=8)
    # The rain gauge
    cone("timber", (0.66, -0.62, 0.32), 0.12, 0.13, 0.3, n=8)
    limb("glass", (0.66, -0.62, 0.45), (0.66, -0.62, 0.78), 0.07, n=8)


def _signal(m):
    ball(m, (0, 0, 0), (0.25, 0.25, 0.22), sub=2)


@colony
@pinned
def signal_calm():
    _signal("lamp_calm")


@colony
@pinned
def signal_omen():
    _signal("lamp_omen")


@colony
@pinned
def signal_storm():
    _signal("lamp_storm")


@colony
@pinned
def weather_arrow():
    """An arrow that points to -Y, on its pole."""
    limb("dark", (0, 0.55, 0), (0, -0.55, 0), 0.035, n=5)
    cone("dark", (0, -0.68, 0), 0.15, 0, 0.32, rot=(PI / 2, 0, 0), n=4)
    cone("dark", (0, 0, 0), 0.07, 0.07, 0.14, n=7)
    # The fin stands and lies, so that it shows from above as well.
    box("side_color", (0, 0.52, 0.12), (0.04, 0.42, 0.4))
    box("side_color", (0, 0.52, 0.0), (0.36, 0.42, 0.04))


@colony
@pinned
def weather_cups():
    """Three cups that the wind turns."""
    for k in range(3):
        a = k * PI * 2 / 3
        x, y = 0.42 * math.cos(a), 0.42 * math.sin(a)
        limb("steel", (0, 0, 0), (x, y, 0), 0.02, n=4)
        ball("gold", (x, y, 0), (0.11, 0.11, 0.09), sub=1)


@colony
def lightning_rod():
    """A bare pole, taller than a high Pylon, whose tip is at 6.6. 1 by 1."""
    box("concrete", (0, 0, 0.1), (0.6, 0.6, 0.2))
    limb("timber", (0, 0, 0.15), (0, 0, 4.6), 0.095, 0.06, n=6)
    for k in range(4):
        a = k * PI / 2 + PI / 4
        limb("timberdark", (0.42 * math.cos(a), 0.42 * math.sin(a), 0), (0.05 * math.cos(a), 0.05 * math.sin(a), 1.3), 0.035, n=4)
    box("side_color", (0, 0, 1.75), (0.26, 0.26, 0.5), top=0.85)
    limb("copper", (0, 0, 4.5), (0, 0, 6.5), 0.045, 0.02, n=6)
    for z, r in ((4.65, 0.17), (4.85, 0.14), (5.05, 0.11)):
        ring("copper", (0, 0, z), r, 0.035, n=10)
    for k in range(3):
        a = k * PI * 2 / 3
        limb("copper", (0, 0, 6.1), (0.17 * math.cos(a), 0.17 * math.sin(a), 6.4), 0.018, n=4)
    ball("lamp_blue", (0, 0, 5.7), 0.13, sub=1)
    # The wire down to a plate in the ground
    path("copper", [(0.1, 0, 4.6), (0.13, 0, 2.2), (0.14, 0, 0.25), (0.4, 0, 0.05)], 0.022, n=4)
    cone("copper", (0.38, 0, 0.03), 0.1, 0.1, 0.05, n=8)


# --- A tree as it grows -------------------------------------------------------------

# Each stands where a tree of the Forest World will stand and has its colours and square crown.


@colony
def tree_stump():
    cone("treetrunk", (0, 0, 0.1), 0.2, 0.15, 0.2, n=9)
    cone("woodlight", (0, 0, 0.205), 0.13, 0.13, 0.02, n=9)


def _shoot():
    limb("treetrunk", (0, 0, 0.05), (0.01, 0, 0.42), 0.028, 0.018, n=5)
    for k in range(4):
        a, z = k * 2.2, 0.24 + k * 0.07
        box("treeshoot", (0.1 * math.cos(a), 0.1 * math.sin(a), z), (0.19, 0.11, 0.05), (0, -0.4, a))
    box("treeshoot", (0.01, 0, 0.5), (0.13, 0.13, 0.13), (0, 0, 0.6))


@colony
def tree_sapling():
    """One that came up by itself."""
    _shoot()


@colony
def tree_sapling_planted():
    """One that somebody planted: dug earth, two stakes and a band of cloth."""
    cone("earth", (0, 0, 0.035), 0.42, 0.26, 0.07, n=9)
    _shoot()
    for s in (-1, 1):
        limb("timber", (0.2 * s, 0, 0), (0.2 * s, 0, 0.62), 0.028, n=4)
    box("canvas", (0, 0, 0.4), (0.42, 0.05, 0.06))
    for s in (-1, 1):
        box("limewash", (0.2 * s, 0, 0.6), (0.07, 0.07, 0.07))


@colony
def tree_young():
    limb("treetrunk", (0, 0, 0), (0, 0, 0.5), 0.05, 0.04, n=7)
    box("treeshoot", (0, 0, 0.62), (0.46, 0.46, 0.36), (0, 0, 0.44))
    box("treeshoot", (0, 0, 0.86), (0.28, 0.28, 0.24), (0, 0, 1.05))


@colony
def tree_half_grown():
    limb("treetrunk", (0, 0, 0), (0, 0, 0.75), 0.09, 0.08, n=8)
    box("treeleaf", (0, 0, 0.86), (0.72, 0.72, 0.54), (0, 0, 0.44))
    box("treeleaf", (0, 0, 1.22), (0.45, 0.45, 0.38), (0, 0, 1.05))


# --- The Commons ---------------------------------------------------------------------

BAY = 0.7  # One kind of comfort is this wide on the shelf.
TIERS = ((0.4, 0.28), (0.18, 0.62))  # The two boards of each side: how far out, and how high.


@colony
def commons():
    """A brick hall behind a yard with tables, and a shelf that is seen from both sides. 5 by 5."""
    box("pavingdark", (0, 0, 0.04), (4.8, 4.8, 0.08))
    for i in range(7):
        for j in range(5):
            if (i * 3 + j * 5) % 4:
                box("paving", (-2.04 + i * 0.68, -2.1 + j * 0.62, 0.09), (0.62, 0.56, 0.04))
    # The hall
    box("brick", (0, 1.55, 0.5), (4.4, 1.4, 0.95))
    box("stonedark", (0, 1.55, 0.16), (4.5, 1.5, 0.2))
    for x in (-2.2, -0.75, 0.75, 2.2):
        for y in (0.84, 2.26):
            box("timber", (x, y, 0.52), (0.12, 0.08, 0.9))
    prism("brick", (0, 1.55, 0.97), (4.35, 1.35, 0.55))
    roof("slate", 0, 1.55, 0.96, 4.35, 1.4, 0.6, 0.1, 0.18, ribs=2)
    band(0, 1.55, 0.96, 1.4, 0.6, 0.18, 0.9)
    for x in (-1.45, 1.45):
        lit(x, 0.83, 0.6, 0.8, 0.4)
        lit(x, 2.27, 0.6, 0.8, 0.4, PI)
    box("timberdark", (0, 0.82, 0.52), (0.9, 0.08, 0.92))
    box("lamp", (0, 0.77, 0.48), (0.7, 0.03, 0.8))
    box("brick", (1.55, 1.85, 1.6), (0.42, 0.42, 1.3))
    box("stonedark", (1.55, 1.85, 2.26), (0.54, 0.54, 0.12))
    box("black", (1.55, 1.85, 2.33), (0.28, 0.28, 0.03))
    # The shelf: five bays, each with two boards to the front and two to the back
    with at(0, -0.43):
        _rack()
    # Tables and benches
    for x in (-1.15, 1.15):
        box("plank", (x, -1.65, 0.42), (1.8, 0.46, 0.07))
        for e in (-0.7, 0.7):
            box("timber", (x + e, -1.65, 0.24), (0.08, 0.36, 0.34))
        for y in (-2.03, -1.27):
            box("plank", (x, y, 0.25), (1.7, 0.18, 0.05))
            for e in (-0.65, 0.65):
                box("timber", (x + e, y, 0.16), (0.07, 0.14, 0.15))
        for e, y in ((-0.6, -1.75), (-0.15, -1.53), (0.3, -1.75), (0.65, -1.57)):
            cone("bone", (x + e, y, 0.5), 0.05, 0.055, 0.1, n=6)
    # Strings of lamps over them
    for x in (-2.25, 2.25):
        for y in (-2.3, -1.12):
            limb("timber", (x, y, 0.05), (x, y, 1.55), 0.04, n=5)
    for y in (-2.3, -1.12):
        points = [(-2.25 + i * 0.75, y, 1.5 - 0.3 * math.sin(i * PI / 6)) for i in range(7)]
        path("coal", points, 0.014, n=3)
        for x, yy, z in points[1:-1]:
            ball("lamp", (x, yy, z - 0.07), 0.075, sub=1)


def _rack():
    for i in range(6):
        x = (i - 2.5) * BAY
        for s in (-1, 1):
            limb("timber", (x, -0.02 + 0.56 * s, 0.08), (x, -0.02, 1.06), 0.035, n=4)
    for out, z in TIERS:
        for s in (-1, 1):
            y = -0.02 + out * s
            box("plank", (0, y, z), (5 * BAY, 0.24, 0.04))
            box("timberdark", (0, y + 0.12 * s, z + 0.03), (5 * BAY, 0.03, 0.07))
    box("timber", (0, -0.02, 1.05), (5 * BAY + 0.1, 0.1, 0.08))
    box("side_color", (0, -0.02, 1.11), (5 * BAY + 0.16, 0.16, 0.05))


def _spots(across):
    """Where the things of one kind stand in a bay: (x, y, z, which side) on every board."""
    for out, z in TIERS:
        for s in (-1, 1):
            for i in range(across):
                yield ((i - (across - 1) / 2) * 0.6 / across, -0.02 + out * s, z + 0.02, s)


@colony
@grounded
def comfort_loaves():
    for x, y, z, _ in _spots(3):
        ball("goods", (x, y, z + 0.06), (0.095, 0.1, 0.075), sub=1)


@colony
@grounded
def comfort_cloth():
    for x, y, z, _ in _spots(2):
        box("goods", (x, y, z + 0.05), (0.26, 0.2, 0.09))
        box("limewash", (x, y, z + 0.105), (0.24, 0.18, 0.03))
        box("goods", (x, y, z + 0.15), (0.24, 0.18, 0.06))


@colony
@grounded
def comfort_bottles():
    for x, y, z, _ in _spots(4):
        cone("goods", (x, y, z + 0.09), 0.06, 0.058, 0.18, n=7)
        cone("goods", (x, y, z + 0.22), 0.05, 0.022, 0.08, n=7)
        cone("bone", (x, y, z + 0.27), 0.026, 0.026, 0.04, n=5)


@colony
@grounded
def comfort_jars():
    for x, y, z, _ in _spots(3):
        cone("goods", (x, y, z + 0.08), 0.085, 0.09, 0.16, n=8)
        cone("timber", (x, y, z + 0.18), 0.08, 0.075, 0.05, n=8)


@colony
@grounded
def comfort_jewels():
    for x, y, z, s in _spots(2):
        box("dark", (x, y, z + 0.03), (0.26, 0.2, 0.05))
        for dx in (-0.07, 0.07):
            shard("goods", (x + dx, y, z + 0.05), 0.055, 0.17, (0.25 * -s, 0, dx))


@colony
@grounded
def comfort_crates():
    """For every other Good that somebody finds a comfort."""
    for x, y, z, _ in _spots(2):
        box("plank", (x, y, z + 0.07), (0.24, 0.18, 0.13))
        box("goods", (x, y, z + 0.15), (0.21, 0.15, 0.05))


@colony
@grounded
def comfort_blank():
    """Boards over a bay that holds no kind at all, which is not the same as an empty one."""
    for s in (-1, 1):
        for k in range(3):
            y, z = 0.55 - k * 0.17, 0.3 + k * 0.28
            box("timberdark", (0, -0.02 + y * s, z), (BAY - 0.09, 0.05, 0.25), (0.52 * s, 0, 0))


@colony
@grounded
def commons_cover():
    """The cloth over the whole shelf when the door is locked."""
    prism("canvasdark", (0, -0.02, 0.1), (5 * BAY + 0.2, 1.4, 1.14))
    for x in (-1.2, 0, 1.2):
        a = math.atan2(1.14, 0.7)
        for s in (-1, 1):
            box("sack", (x, -0.02 + 0.36 * s, 0.68), (0.05, 1.3, 0.03), (-s * a, 0, 0))


# --- Healing -----------------------------------------------------------------------


def _cross(x, y, z, size, tilt=0.0):
    """A green cross on a white board. It lies flat, or on a slope."""
    with at(x, y, z, tilt=(tilt, 0)):
        box("limewash", (0, 0, 0), (size * 1.3, size * 1.3, 0.05))
        box("healgreen", (0, 0, 0.035), (size, size * 0.34, 0.04))
        box("healgreen", (0, 0, 0.035), (size * 0.34, size, 0.04))


@colony
def infirmary():
    """A limewashed ward with four of its beds under glass. 4 by 4."""
    box("concrete", (0, 0, 0.06), (3.8, 3.8, 0.12))
    box("limewash", (0, 1.0, 0.75), (3.6, 1.5, 1.3))
    box("stonedark", (0, 1.0, 0.2), (3.68, 1.58, 0.2))
    prism("limewash", (0, 1.0, 1.4), (3.55, 1.45, 0.8))
    roof("slate", 0, 1.0, 1.38, 3.55, 1.5, 0.85, 0.1, 0.16, ribs=2)
    for x in (-1.35, 1.35):
        band(x, 1.0, 1.38, 1.5, 0.85, 0.16, 0.34)
    a = math.atan2(0.85, 0.75)
    for s in (-1, 1):
        _cross(0, 1.0 + 0.42 * s, 1.38 + 0.85 - 0.42 * 0.85 / 0.75 + 0.1, 0.62, -a * s)
    for x in (-1.2, 0, 1.2):
        lit(x, 1.76, 0.85, 0.5, 0.5, PI, "limedark")
    for s in (-1, 1):
        lit(1.81 * s, 1.0, 0.85, 0.5, 0.5, s * PI / 2, "limedark")
    # The beds in the sun room
    box("plank", (-0.45, -0.55, 0.14), (2.7, 1.5, 0.06))
    for i in range(4):
        x = -1.5 + i * 0.7
        box("iron", (x, -0.45, 0.28), (0.46, 1.06, 0.07))
        box("limewash", (x, -0.45, 0.36), (0.44, 1.02, 0.11))
        box("blanket", (x, -0.62, 0.42), (0.47, 0.64, 0.06))
        box("white", (x, -0.05, 0.45), (0.34, 0.2, 0.08))
        box("iron", (x, 0.09, 0.46), (0.46, 0.04, 0.42))
    for x in (-1.85, -0.45, 0.95):
        limb("iron", (x, -1.25, 0.1), (x, -1.25, 0.95), 0.03, n=4)
        limb("iron", (x, -1.25, 0.95), (x, 0.25, 1.36), 0.03, n=4)
    for y, z in ((-1.25, 0.95), (0.22, 1.35)):
        limb("iron", (-1.85, y, z), (0.95, y, z), 0.03, n=4)
    surface("glass", [(-1.85, -1.25, 0.96), (0.95, -1.25, 0.96), (0.95, 0.25, 1.37), (-1.85, 0.25, 1.37)], [(0, 1, 2, 3)])
    # The door, its lamp, a bench for those who wait, and the box of Medicine
    box("timberdark", (1.4, 0.23, 0.62), (0.72, 0.07, 1.02))
    box("healgreen", (1.4, 0.19, 0.6), (0.56, 0.05, 0.9))
    limb("iron", (1.4, 0.2, 1.24), (1.4, -0.02, 1.3), 0.025, n=4)
    ball("lamp", (1.4, -0.06, 1.24), 0.1, sub=1)
    box("plank", (1.5, -1.35, 0.32), (0.6, 0.22, 0.05))
    for x in (1.28, 1.72):
        box("timber", (x, -1.35, 0.2), (0.06, 0.18, 0.2))
    box("limewash", (1.68, -0.6, 0.27), (0.36, 0.36, 0.3))
    _cross(1.68, -0.6, 0.43, 0.22)
    limb("brick", (-1.4, 1.35, 1.6), (-1.4, 1.35, 2.75), 0.16, n=8)
    ring("stonedark", (-1.4, 1.35, 2.75), 0.17, 0.045, n=8)


@colony
def service_bay():
    """Where Robots are mended: four pads under four arms, before a workshop. 4 by 4."""
    box("concrete", (0, 0, 0.06), (3.8, 3.8, 0.12))
    for k in range(9):
        box("gold" if k % 2 else "coal", (-1.68 + k * 0.42, -1.82, 0.1), (0.42, 0.12, 0.06))
    box("grey", (0, 1.15, 0.8), (3.6, 1.2, 1.4))
    box("slate", (0, 1.15, 1.54), (3.75, 1.35, 0.12))
    box("side_color", (0, 1.15, 1.62), (1.0, 1.35, 0.08))
    _cross(-1.2, 1.15, 1.64, 0.62)
    for x in (0.95, 1.45):
        box("iron", (x, 1.3, 1.72), (0.34, 0.5, 0.24))
        cone("dark", (x, 1.3, 1.86), 0.13, 0.13, 0.05, n=8)
    lit(0, 1.76, 0.85, 1.6, 0.4, PI, "iron")
    # The board of tools, and the rail the arms hang from
    box("dark", (0, 0.53, 0.95), (3.4, 0.05, 0.8))
    for i in range(8):
        x = -1.5 + i * 0.43
        limb("steel", (x, 0.49, 0.78), (x, 0.49, 1.12), 0.03, n=4)
        ball("steel", (x, 0.49, 1.15), 0.055, sub=1)
    box("iron", (0, 0.45, 1.46), (3.6, 0.14, 0.12))
    for i in range(4):
        x = -1.35 + i * 0.9
        cone("iron", (x, -0.7, 0.16), 0.4, 0.37, 0.1, n=12)
        ring("lamp", (x, -0.7, 0.22), 0.3, 0.035, n=12)
        path("gold" if i % 2 else "grey", [(x + 0.3, 0.45, 1.42), (x + 0.36, -0.1, 1.5), (x + 0.28, -0.42, 1.12)], 0.05, n=5)
        ball("dark", (x + 0.36, -0.1, 1.5), 0.075, sub=1)
        cone("steel", (x + 0.26, -0.45, 1.05), 0.0, 0.05, 0.16, n=5)
    # Spare parts and oil
    for y in (-1.45, -1.3):
        limb("iron", (1.55, y, 0.34), (1.55, y + 0.1, 0.34), 0.22, n=10)
    for x in (-1.6, -1.3):
        cone("dark", (x, -1.45, 0.3), 0.12, 0.12, 0.36, n=8)
        cone("copper", (x, -1.45, 0.49), 0.09, 0.09, 0.03, n=8)


# --- Watch and gate -----------------------------------------------------------------


@colony
def watchtower():
    """A timber tower with a lamp above its roof, where every side can see it. 2 by 2, 5.6 high."""
    low, high, top = 0.8, 0.52, 3.3
    for sx in (-1, 1):
        for sy in (-1, 1):
            box("stonedark", (low * sx, low * sy, 0.1), (0.3, 0.3, 0.2))
            limb("timber", (low * sx, low * sy, 0.1), (high * sx, high * sy, top), 0.075, 0.06, n=5)
    for k in range(3):
        z0, z1 = 0.25 + k, 1.25 + k
        a, b = (low - (low - high) * z / top for z in (z0, z1))
        for turn in range(4):
            c, s = round(math.cos(turn * PI / 2)), round(math.sin(turn * PI / 2))

            def spot(x, y, z, c=c, s=s):
                return c * x - s * y, s * x + c * y, z

            limb("timberdark", spot(-a, -a, z0), spot(b, -b, z1), 0.032, n=4)
            limb("timber", spot(-b, -b, z1), spot(b, -b, z1), 0.035, n=4)
    box("plank", (0, 0, top), (1.75, 1.75, 0.12))
    for turn in range(4):
        with at(0, 0, 0, turn * PI / 2):
            for q in (0.18, 0.38):
                box("plank", (0, -0.84, top + q), (1.7, 0.05, 0.12))
            limb("timber", (0.8, -0.8, top), (0.5, -0.5, top + 1.3), 0.045, n=5)
            box("side_color", (0, -0.88, top + 0.28), (0.5, 0.04, 0.38))
    box("side_color", (0, 0, top + 1.42), (1.35, 1.35, 0.34), top=0.3)
    box("timberdark", (0, 0, top + 1.24), (1.38, 1.38, 0.06))
    # The lamp in its cage
    cone("iron", (0, 0, top + 1.66), 0.24, 0.24, 0.08, n=8)
    ball("lamp", (0, 0, top + 1.88), 0.2, sub=2)
    for k in range(4):
        a = k * PI / 2 + PI / 4
        limb("iron", (0.21 * math.cos(a), 0.21 * math.sin(a), top + 1.66), (0.21 * math.cos(a), 0.21 * math.sin(a), top + 2.1), 0.02, n=4)
    cone("iron", (0, 0, top + 2.17), 0.28, 0.04, 0.16, n=8)
    # The ladder
    for s in (-1, 1):
        limb("timber", (0.17 * s, -0.95, 0), (0.17 * s, -0.86, top), 0.03, n=4)
    for k in range(11):
        limb("timber", (-0.17, -0.94 + k * 0.007, 0.25 + k * 0.28), (0.17, -0.94 + k * 0.007, 0.25 + k * 0.28), 0.02, n=4)


@colony
def road_gate():
    """A hut and a post on either side of the cell in which the road runs along y. 3 by 1."""
    box("stonedark", (-1.02, 0, 0.06), (0.92, 0.94, 0.12))
    box("plank", (-1.02, 0.05, 0.58), (0.76, 0.76, 0.94))
    for s in (-1, 1):
        for y in (-0.33, 0.43):
            box("timber", (-1.02 + 0.38 * s, y, 0.58), (0.09, 0.09, 0.98))
    lit(-1.0, -0.34, 0.72, 0.36, 0.34)
    lit(-0.64, 0.1, 0.72, 0.36, 0.34, PI / 2)
    lit(-1.0, 0.44, 0.72, 0.36, 0.34, PI)
    box("side_color", (-1.0, 0.05, 1.22), (0.96, 0.94, 0.34), top=0.16)
    # The post the beam turns on, whose lamp says whether it is shut
    box("stonedark", (-0.58, -0.3, 0.32), (0.13, 0.2, 0.64))
    limb("iron", (-0.58, -0.3, 0.6), (-0.58, -0.3, 1.3), 0.03, n=5)
    # The post it rests on, and a wall, so that nobody walks round it
    box("stonedark", (0.64, -0.3, 0.27), (0.18, 0.24, 0.54))
    box("iron", (0.64, -0.36, 0.56), (0.2, 0.04, 0.16))
    box("iron", (0.64, -0.22, 0.56), (0.2, 0.04, 0.16))
    box("stone", (1.04, -0.1, 0.24), (0.7, 0.36, 0.48), top=0.92)
    box("stonelight", (1.04, -0.1, 0.5), (0.74, 0.4, 0.08))
    box("stonedark", (1.36, -0.1, 0.36), (0.2, 0.42, 0.72))
    box("side_color", (1.36, -0.1, 0.75), (0.22, 0.44, 0.08))


def _stripes(x0, n, w=0.17):
    for i in range(n):
        box("red" if i % 2 else "limewash", (x0 + (i + 0.5) * w, 0, 0), (w, 0.13, 0.13))


@colony
@pinned
def gate_beam():
    """The beam, shut, along x from the pin it turns on. Its short end is weighted."""
    box("iron", (0, 0, 0), (0.16, 0.14, 0.14))
    box("iron", (-0.16, 0, 0), (0.2, 0.07, 0.07))
    box("stonedark", (-0.26, 0, -0.03), (0.14, 0.18, 0.22))
    _stripes(0.06, 7, 0.175)


@colony
def gate_beam_broken():
    """The beam on the road after a raid, in the middle of its cell."""
    with at(-0.2, -0.1, 0.09, 0.45, tilt=(0, 0.06)):
        _stripes(-0.35, 4)
    with at(0.22, 0.2, 0.08, -0.7, tilt=(0, -0.05)):
        _stripes(-0.26, 3)
    for x, y, r in ((0.05, 0.02, 0.3), (0.18, -0.2, 1.4), (-0.15, 0.22, 2.2), (-0.32, 0.3, 0.7)):
        box("woodlight", (x, y, 0.06), (0.2, 0.05, 0.04), (0.2, 0.1, r))


# --- Trade -------------------------------------------------------------------------


@colony
def market_post():
    """A counter with scales under a striped roof, an office and a price board. 4 by 3."""
    box("pavingdark", (0, 0, 0.04), (3.8, 2.8, 0.08))
    for i in range(6):
        box("paving", (-1.56 + i * 0.625, -1.1, 0.09), (0.57, 0.44, 0.04))
    # The office
    box("stonedark", (0.95, 0.68, 0.16), (1.72, 1.32, 0.2))
    box("plaster", (0.95, 0.68, 0.72), (1.6, 1.2, 1.05))
    for x in (0.16, 0.95, 1.74):
        for y in (0.08, 1.28):
            box("timber", (x, y, 0.72), (0.1, 0.07, 1.05))
    prism("plaster", (0.95, 0.68, 1.24), (1.56, 1.16, 0.62))
    roof("slate", 0.95, 0.68, 1.23, 1.6, 1.2, 0.66, 0.09, 0.16, ribs=1)
    box("timberdark", (0.55, 0.06, 0.56), (0.5, 0.06, 0.84))
    box("black", (0.55, 0.03, 0.54), (0.38, 0.04, 0.74))
    lit(1.34, 0.07, 0.8, 0.4, 0.36)
    lit(0.95, 1.29, 0.8, 0.5, 0.36, PI)
    lit(1.76, 0.68, 0.8, 0.44, 0.36, PI / 2)
    # The stall: canvas over the counter and the store behind it
    for x in (-1.72, -0.12):
        limb("timber", (x, -0.62, 0.08), (x, -0.62, 1.28), 0.04, n=5)
        limb("timber", (x, 1.1, 0.08), (x, 1.1, 1.72), 0.045, n=5)
    tilt = math.atan2(0.44, 1.72)
    for i in range(6):
        box("side_color" if i % 2 else "canvas", (-1.67 + i * 0.3, 0.42, 1.53), (0.3, 1.46, 0.05), (tilt, 0, 0))
    box("plank", (-0.92, -0.66, 0.62), (1.9, 0.52, 0.07))
    box("timber", (-0.92, -0.62, 0.35), (1.76, 0.36, 0.52))
    _crate(-1.4, 0.7, 0.08, 0.42)
    _crate(-0.92, 0.75, 0.08, 0.4)
    _barrel(-0.45, 0.7, 0.08, 0.17, 0.44)
    # The scales, with room for the Goods of both on either side
    limb("copper", (-0.92, -0.66, 0.65), (-0.92, -0.66, 1.12), 0.028, n=5)
    limb("copper", (-1.2, -0.66, 1.12), (-0.64, -0.66, 1.06), 0.022, n=5)
    for x, z in ((-1.2, 0.86), (-0.64, 0.8)):
        cone("copper", (x, -0.66, z), 0.06, 0.13, 0.05, n=9)
        for q in (-0.1, 0.1):
            limb("copper", (x + q, -0.66, z), (x, -0.66, z + 0.27), 0.01, n=3)
    # The board of prices, tilted so that the camera reads it
    with at(0.95, -0.72, 0.62, tilt=(-0.45, 0)):
        box("timber", (0, 0, 0), (0.86, 0.07, 0.78))
        box("coal", (0, -0.04, 0.02), (0.74, 0.03, 0.62))
        for k in range(4):
            box("bone", (-0.12, -0.06, 0.24 - k * 0.15), (0.36 - 0.08 * (k % 2), 0.02, 0.05))
            box("lamp", (0.25, -0.06, 0.24 - k * 0.15), (0.09, 0.02, 0.07))
    for x in (0.62, 1.28):
        limb("timber", (x, -0.62, 0.05), (x, -0.68, 0.62), 0.035, n=4)
    # The poles of the flags: ours at the front, the guests' behind
    limb("timberdark", (1.74, -1.22, 0), (1.74, -1.22, 2.7), 0.035, n=5)
    box("side_color", (1.44, -1.22, 2.48), (0.56, 0.035, 0.38))
    limb("timberdark", (-1.76, -1.22, 0), (-1.76, -1.22, 2.7), 0.035, n=5)


@colony
@pinned
def guest_flag():
    """The flag of a guest, from its pole along +x. Its mesh SideColor takes the guest's colour."""
    box("side_color", (0.3, 0, -0.19), (0.56, 0.035, 0.38))
    box("limewash", (0.3, 0, -0.395), (0.56, 0.04, 0.04))


# --- Air ---------------------------------------------------------------------------


@colony
def air_post():
    """A tank of air on a slab, with a mask on each side and a tray of Ice behind. 2 by 2."""
    box("concrete", (0, 0, 0.06), (1.84, 1.84, 0.12))
    cone("iron", (0, 0.1, 0.2), 0.5, 0.46, 0.18, n=12)
    cone("filter", (0, 0.1, 0.8), 0.42, 0.42, 1.1, n=14)
    ball("filter", (0, 0.1, 1.35), (0.42, 0.42, 0.26), sub=2)
    cone("side_color", (0, 0.1, 0.62), 0.45, 0.45, 0.2, n=14)
    cone("side_color", (0, 0.1, 1.57), 0.24, 0.17, 0.12, n=10)
    # The lamp on its mast: air within reach
    limb("iron", (0, 0.1, 1.55), (0, 0.1, 2.3), 0.035, n=6)
    ring("lamp_blue", (0, 0.1, 2.05), 0.23, 0.045, n=14)
    ball("lamp_blue", (0, 0.1, 2.38), 0.14, sub=2)
    # The gauge, and a mask on a hose to the left and right
    limb("dark", (0, -0.28, 1.02), (0, -0.36, 1.02), 0.13, n=10)
    limb("lamp_blue", (0, -0.36, 1.02), (0, -0.375, 1.02), 0.09, n=10)
    for s in (-1, 1):
        path("coal", [(0.38 * s, 0, 1.0), (0.64 * s, -0.12, 0.95), (0.68 * s, -0.4, 0.62), (0.6 * s, -0.62, 0.72)], 0.04, n=5)
        limb("iron", (0.6 * s, -0.7, 0.1), (0.6 * s, -0.7, 0.72), 0.03, n=4)
        ball("gold", (0.6 * s, -0.72, 0.78), (0.12, 0.09, 0.1), sub=1)
    # The tray that the Ice lies in, and the pipe from it
    box("iron", (0, 0.72, 0.22), (1.3, 0.36, 0.1))
    for y in (0.55, 0.89):
        box("iron", (0, y, 0.32), (1.3, 0.04, 0.2))
    for x in (-0.65, 0.65):
        box("iron", (x, 0.72, 0.32), (0.04, 0.38, 0.2))


@colony
def air_post_ice():
    """What is left of the Ice, as blocks along the tray."""
    for i, (h, r) in enumerate(((0.3, 0.2), (0.36, -0.3), (0.28, 0.4), (0.34, -0.15))):
        box("ice", (-0.45 + i * 0.3, 0, h / 2), (0.25, 0.25, h), (0, 0, r))
