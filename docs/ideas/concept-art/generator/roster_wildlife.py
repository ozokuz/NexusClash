"""Wildlife and the places worth moving for: what lives and stands on the Maps of both worlds and is nobody's. See rosters.py.

The pictures are those of docs/ideas/modes/environments.md. Sizes are those of the game. An animal is in three files, its body and two pairs
of legs, which its scene swings. The wild boar is that of The Boar Year (events_creatures.py). Colours are muted, and the heart of a petrified
trunk glows like the Crystal that is in it: that tells it from a Petrified Wood Deposit.
"""

import math
import random

from build_models import COLORS, GLOW, ball, box, cone, limb, shard
from land_parts import shade
from pictures import pinned, roster
from roster_land import MODELS, ringed, stone_trunk

MODELS.clear()  # Those of roster_land.py have a file of their own.
wildlife = roster("wildlife")
COLORS.update({
    "pelt": "8a6a4c", "peltdark": "62493a", "peltlight": "b59a78", "antler": "cbbd9e", "hoof": "332c2a",
    "shell": "7b7684", "shelllight": "98929e", "shelldark": "555061", "saltcrust": "d4cfc6", "hidegrey": "5e5660", "hidegreydark": "463f49",
})
GLOW.update({"heartcrystal": "a274ff"})


# --- Deer ---------------------------------------------------------------------------


@wildlife
@pinned(0.0)
def deer():
    """1.25 high to its antlers and 1.1 long. Few triangles, for they come as a herd."""
    ball("pelt", (0, 0.1, 0.72), (0.25, 0.4, 0.21), sub=1)
    ball("peltlight", (0, 0.12, 0.62), (0.19, 0.33, 0.14), sub=1)
    limb("pelt", (0, -0.2, 0.76), (0, -0.4, 1.02), 0.11, 0.07, n=6)
    limb("pelt", (0, -0.36, 1.04), (0, -0.62, 0.95), 0.085, 0.045, n=6)
    ball("hoof", (0, -0.62, 0.95), 0.035, sub=1)
    ball("peltlight", (0, 0.43, 0.78), (0.05, 0.05, 0.09), sub=1)
    for s in (-1, 1):
        cone("peltdark", (0.1 * s, -0.36, 1.11), 0.035, 0, 0.13, rot=(0, 1.0 * s, 0), n=4)
        limb("antler", (0.04 * s, -0.37, 1.09), (0.15 * s, -0.3, 1.26), 0.016, 0.012, n=4)
        limb("antler", (0.15 * s, -0.3, 1.26), (0.11 * s, -0.37, 1.4), 0.012, 0.004, n=4)
        limb("antler", (0.11 * s, -0.33, 1.2), (0.16 * s, -0.45, 1.28), 0.01, 0.004, n=4)


def _deer_legs(pair):
    for i, y in enumerate((-0.16, 0.36)):
        s = 1 if (i + pair) % 2 else -1
        limb("pelt", (0.09 * s, y, 0.66), (0.09 * s, y + 0.03, 0.34), 0.055, 0.03, n=5)
        limb("peltdark", (0.09 * s, y + 0.03, 0.34), (0.09 * s, y, 0.05), 0.026, 0.022, n=5)
        cone("hoof", (0.09 * s, y, 0.03), 0.035, 0.028, 0.06, n=5)


@wildlife
@pinned(0.0)
def deer_legs_a():
    _deer_legs(0)


@wildlife
@pinned(0.0)
def deer_legs_b():
    _deer_legs(1)


# --- Stone grazer -------------------------------------------------------------------


@wildlife
@pinned(0.0)
def stone_grazer():
    """A slow thing under a back of slabs, with Salt on its muzzle: 1.0 high and 1.3 long."""
    rnd = random.Random(7)
    ball("hidegrey", (0, 0.08, 0.5), (0.26, 0.5, 0.26), sub=1)
    for y, z, w, h in ((-0.28, 0.66, 0.42, 0.24), (-0.02, 0.76, 0.54, 0.3), (0.26, 0.72, 0.5, 0.28), (0.5, 0.58, 0.36, 0.22)):
        cone("shell", (0, y, z), w * 0.6, w * 0.38, h, rot=(-0.16 + y * 0.5, 0, 0.3), n=6)
        shade(("shelllight", "shell", "shelldark"), rnd)
    for y, h in ((-0.16, 0.16), (0.12, 0.2), (0.38, 0.15)):
        cone("shelllight", (0.02, y, 0.93 - abs(y - 0.1) * 0.4), 0.08, 0.02, h, rot=(0.25, 0, 0), n=4)
    limb("hidegrey", (0, -0.36, 0.5), (0, -0.66, 0.26), 0.17, 0.13, n=7)
    box("shell", (0, -0.58, 0.42), (0.24, 0.26, 0.1), rot=(0.65, 0, 0), top=0.7)
    limb("saltcrust", (0, -0.66, 0.26), (0, -0.72, 0.2), 0.135, 0.1, n=7)
    for s in (-1, 1):
        ball("black", (0.13 * s, -0.55, 0.4), 0.025, sub=1)


def _grazer_legs(pair):
    for i, y in enumerate((-0.2, 0.36)):
        s = 1 if (i + pair) % 2 else -1
        limb("hidegreydark", (0.18 * s, y, 0.42), (0.2 * s, y, 0.0), 0.12, 0.1, n=6)
        cone("shelldark", (0.2 * s, y, 0.05), 0.13, 0.11, 0.1, n=6)


@wildlife
@pinned(0.0)
def stone_grazer_legs_a():
    _grazer_legs(0)


@wildlife
@pinned(0.0)
def stone_grazer_legs_b():
    _grazer_legs(1)


# --- Petrified Grove ----------------------------------------------------------------


def _heart(at, along, r):
    """The cut end of a trunk, with Crystal where its heart was."""
    ringed(at, along, r)
    length = math.sqrt(sum(v * v for v in along))
    a = tuple(p + d / length * 0.03 for p, d in zip(at, along, strict=True))
    b = tuple(p + d / length * 0.05 for p, d in zip(at, along, strict=True))
    limb("heartcrystal", a, b, r * 0.5, r * 0.36, n=6)


def _split(at, r, turn):
    """A crack in the bark that the Crystal shows through."""
    x, y, z = at
    out = (math.cos(turn), math.sin(turn))
    for dz, k in ((-0.16, 0.8), (0.02, 1.0), (0.19, 0.7)):
        shard("heartcrystal", (x + out[0] * r * 0.92, y + out[1] * r * 0.92, z + dz), 0.06 * k, 0.24 * k, rot=(-out[1] * 0.7, out[0] * 0.7, turn), n=5)


def _stones(rnd, spots):
    for x, y in spots:
        ball("petrified", (x, y, 0.06), (0.12, 0.1, 0.08), rot=(x, y, 0), sub=1)
        shade(("petrifiedlight", "petrified", "petrifieddark"), rnd)


@wildlife
def grove_standing():
    """The tallest: what is left of a tree of stone, twice as high as a Worker."""
    rnd = random.Random(3)
    stone_trunk(rnd, (0, 0, 0), (0.05, 0.02, 1.35), 0.52, 0.4, cut=False)
    stone_trunk(rnd, (0.05, 0.02, 1.37), (0.02, 0.06, 2.6), 0.4, 0.31, cut=False)
    _heart((0.02, 0.06, 2.6), (-0.03, 0.04, 1.2), 0.31)
    stone_trunk(rnd, (0.15, 0, 1.5), (0.78, -0.12, 2.15), 0.14, 0.09)
    _split((0.02, 0, 0.8), 0.46, -1.9)
    _stones(rnd, ((-0.72, -0.5), (0.68, 0.6)))


@wildlife
def grove_broken():
    """Two that broke off at the height of a Worker."""
    rnd = random.Random(5)
    stone_trunk(rnd, (-0.3, 0.2, 0), (-0.34, 0.24, 1.5), 0.45, 0.35, cut=False)
    _heart((-0.34, 0.24, 1.5), (-0.04, 0.04, 1.5), 0.35)
    stone_trunk(rnd, (-0.4, 0.1, 0.8), (-0.85, -0.25, 1.2), 0.12, 0.08)
    stone_trunk(rnd, (0.5, -0.35, 0), (0.56, -0.38, 0.75), 0.34, 0.28, cut=False)
    _heart((0.56, -0.38, 0.75), (0.06, -0.03, 0.75), 0.28)
    _split((-0.3, 0.2, 0.7), 0.4, -1.3)
    _stones(rnd, ((-0.5, -0.7), (0.4, 0.66)))


@wildlife
def grove_fallen():
    """One that fell and broke in two."""
    rnd = random.Random(9)
    stone_trunk(rnd, (-0.85, -0.29, 0.38), (-0.02, 0.0, 0.4), 0.4, 0.39, cut=False)
    _heart((-0.85, -0.29, 0.38), (-0.83, -0.29, 0), 0.4)
    stone_trunk(rnd, (0.06, 0.04, 0.38), (0.8, 0.34, 0.36), 0.38, 0.34, cut=False)
    _heart((0.8, 0.34, 0.36), (0.74, 0.3, 0), 0.34)
    stone_trunk(rnd, (-0.3, -0.1, 0.6), (-0.1, -0.35, 1.15), 0.13, 0.08)
    _split((0.0, 0.0, 0.42), 0.1, -1.2)
    _stones(rnd, ((0.45, -0.55), (-0.5, 0.6)))
