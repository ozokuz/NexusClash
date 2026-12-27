"""The Deposits of the Raw resources that come after Wood, Ore and Crystal, which are in roster_land.py. See rosters.py.

They belong to no Faction. They are on 1.3 m, which is what the Deposit scene scales to its footprint. The game looks down
on them, so each has an outline of its own from above and a colour that no other has. Those of the Forest World are in the
facets of its land (roster_land.py).
"""

import random

from build_models import C, COLORS, MODELS, PI, SN, ball, box, cone, limb, model, shard
from mathutils import Vector
from roster_land import boulder, leaves, shade

MODELS.clear()  # Those of roster_land.py have a file of their own.

COLORS["rock"] = "b9bcc0"
COLORS["rocklight"] = "d6d8da"
COLORS["claywet"] = "9c4a3c"
COLORS["claydry"] = "c9806a"
COLORS["claypale"] = "e2a792"
COLORS["coal"] = "23262f"
COLORS["coallight"] = "464d5e"
COLORS["bush"] = "3f7d3a"
COLORS["bushlight"] = "5a9c48"
COLORS["berry"] = "d42f5c"
COLORS["herb"] = "8fce5a"
COLORS["herbdark"] = "4f9a4c"
COLORS["bloom"] = "f4e9ff"
COLORS["bloomcore"] = "f0b93a"
COLORS["pool"] = "2f9fd0"
COLORS["poollight"] = "8fdcf2"
COLORS["bank"] = "7d7568"
COLORS["ice"] = "a9def2"
COLORS["icelight"] = "e2f6fd"
COLORS["icedark"] = "6db4d8"
COLORS["salt"] = "f6f1ec"
COLORS["saltshade"] = "dccfc9"
COLORS["sulphur"] = "f0d427"
COLORS["sulphurlight"] = "fff07a"
COLORS["scorched"] = "5b5348"
COLORS["vent"] = "4c5560"
COLORS["ventlight"] = "6b7783"
COLORS["gas"] = "7fe0a0"
COLORS["gaslight"] = "c4f5d2"


COLORS.update({
    "rockshade": "8f949c", "claydark": "a86550", "coalshade": "15171d", "bushshade": "2d5e30", "berrylight": "ea5a7c",
    "bankshade": "5f594f", "banklight": "9a9282",
})


def slab(rnd, at, size, lean, names, n=6):
    """A block that split off along flat faces: a prism with an uneven outline, level on top."""
    cone(names[0], (at[0], at[1], at[2] + size[2] / 2), 0.5, 0.42, 1.0, rot=(*lean, rnd.uniform(0, 6)), n=n)
    o = shade(names, rnd)
    o.scale = size
    for v in o.data.vertices:
        k = rnd.uniform(0.86, 1.12)
        v.co = (v.co.x * k, v.co.y * k, v.co.z)
    return o


@model(None)
def deposits_stone():
    """Slabs that split off in steps, paler and flatter than the rock Ore is in."""
    rnd = random.Random(51)
    names = ("rocklight", "rock", "rockshade")
    slab(rnd, (0.1, 0.12, 0), (0.92, 0.8, 0.5), (0.03, -0.05), names, n=7)
    slab(rnd, (0.14, 0.17, 0.46), (0.66, 0.56, 0.26), (0.03, -0.05), names)
    slab(rnd, (-0.36, -0.18, 0), (0.54, 0.56, 0.36), (0.0, 0.07), names)
    slab(rnd, (0.28, -0.4, 0), (0.5, 0.4, 0.24), (0.04, 0.0), names, n=5)


@model(None)
def deposits_clay():
    """A bank cut in terraces, with a wet hollow in the middle."""
    rnd = random.Random(52)
    names = ("claypale", "claydry", "claydark")
    slab(rnd, (0, 0, 0), (1.26, 1.22, 0.24), (0, 0), names, n=10)
    slab(rnd, (0.06, 0.1, 0.22), (0.98, 0.9, 0.17), (0, 0), names, n=9)
    cone("claywet", (0.08, 0.08, 0.4), 0.3, 0.27, 0.03, n=8)
    boulder(rnd, (-0.42, -0.34, 0.2), (0.3, 0.22, 0.18), names)
    boulder(rnd, (0.38, -0.36, 0.2), (0.27, 0.22, 0.16), names)


@model(None)
def deposits_coal():
    """Black blocks that broke along flat faces, leaning on each other."""
    rnd = random.Random(53)
    names = ("coallight", "coal", "coalshade")
    slab(rnd, (0.06, 0.12, 0), (0.74, 0.66, 0.78), (0.14, -0.1), names)
    slab(rnd, (-0.36, -0.12, 0), (0.5, 0.48, 0.46), (-0.18, 0.2), names, n=5)
    slab(rnd, (0.34, -0.3, 0), (0.5, 0.42, 0.42), (0.2, 0.12), names, n=5)
    slab(rnd, (-0.1, -0.46, 0), (0.28, 0.26, 0.24), (0.1, 0.2), names, n=5)


@model(None)
def deposits_berries():
    """Two bushes with fruit as big as fists: from above it is red dots on green, and nothing else has those."""
    rnd = random.Random(54)
    for x, y, z, r in ((0.14, 0.16, 0.34, 0.4), (0.34, -0.12, 0.24, 0.27), (-0.32, -0.18, 0.26, 0.32), (-0.14, 0.3, 0.24, 0.26)):
        ball("bush", (x, y, z), (r * 1.08, r * 1.02, r * 0.92), rot=(0, 0, rnd.uniform(0, 6)), sub=1)
        shade(("bushlight", "bush", "bushshade"), rnd)
    for x, y, z in (
        (0.02, 0.06, 0.7), (0.32, 0.26, 0.66), (0.1, 0.44, 0.58), (0.44, -0.06, 0.46), (0.2, -0.16, 0.5), (0.42, -0.32, 0.3),
        (-0.36, -0.1, 0.55), (-0.16, -0.32, 0.48), (-0.5, -0.36, 0.36), (-0.24, 0.34, 0.46),
    ):
        ball("berry", (x, y, z), 0.095, sub=1)
        shade(("berrylight", "berry"), rnd)


@model(None)
def deposits_herbs():
    """Tufts of broad leaves with white flowers standing over them, each as big as a plate."""
    rnd = random.Random(55)
    for x, y, k, t in ((0.12, 0.18, 1.0, 0.2), (-0.32, -0.14, 0.8, 0.9), (0.3, -0.3, 0.72, 1.5)):
        foot = Vector((x, y, 0))
        rows = []
        for i in range(8):
            out = Vector((C(t + i * PI / 4), SN(t + i * PI / 4), 0))
            rows.append([(foot + out * (0.36 * k * far) + Vector((0, 0, 0.42 * k * high)), 0.12 * k * wide) for far, high, wide in ((0.05, 0.05, 0.3), (0.45, 0.8, 1.0), (1.0, 0.85, 0.0))])
        leaves(rows, ("herb", "herb", "herbdark"), rnd)
        limb("herbdark", (x, y, 0), (x, y, 0.72 * k), 0.025, n=4)
        cone("bloom", (x, y, 0.74 * k), 0.07, 0.17 * k, 0.09, n=7)
        ball("bloomcore", (x, y, 0.8 * k), 0.065 * k, sub=1)


@model(None)
def deposits_water():
    """A spring in a ring of stones."""
    rnd = random.Random(56)
    names = ("banklight", "bank", "bankshade")
    slab(rnd, (0, 0, 0), (1.24, 1.2, 0.13), (0, 0), names, n=11)
    cone("pool", (0, 0, 0.13), 0.48, 0.48, 0.05, n=11)
    cone("poollight", (0.06, 0.05, 0.16), 0.24, 0.22, 0.03, n=8)
    cone("pool", (0.06, 0.05, 0.175), 0.13, 0.12, 0.03, n=8)
    for i, k in enumerate((1.0, 0.7, 1.15, 0.75, 1.0, 0.65, 0.9)):
        a = i * 2 * PI / 7 + 0.4
        boulder(rnd, (0.5 * C(a), 0.5 * SN(a), 0.02), (0.27 * k, 0.24 * k, 0.3 * k), names)


@model(None)
def deposits_ice():
    """Slabs of ice pushed up on end. Blunt, where Crystal comes to a point."""
    box("ice", (0.1, 0.14, 0.48), (0.5, 0.3, 0.98), rot=(0.12, 0.16, 0.35), top=0.86)
    box("icelight", (-0.26, 0.04, 0.34), (0.36, 0.26, 0.7), rot=(0.06, -0.28, -0.2), top=0.84)
    box("icedark", (0.38, -0.12, 0.24), (0.3, 0.3, 0.5), rot=(-0.12, 0.3, 0.1), top=0.84)
    box("icelight", (0.06, -0.36, 0.13), (0.5, 0.32, 0.26), rot=(0, 0, 0.2), top=0.88)
    cone("icelight", (0, 0, 0.03), 0.62, 0.56, 0.06, n=8)


@model(None)
def deposits_salt():
    """A dried-out crust in white plates, with cubes grown on it."""
    cone("saltshade", (0, 0, 0.05), 0.64, 0.6, 0.1, n=7)
    cone("salt", (-0.04, 0.04, 0.12), 0.5, 0.46, 0.06, rot=(0, 0, 0.4), n=7)
    box("salt", (0.08, 0.14, 0.34), (0.42, 0.42, 0.42), rot=(0, 0, 0.35))
    box("saltshade", (-0.26, 0.02, 0.26), (0.28, 0.28, 0.28), rot=(0, 0, 0.1))
    box("salt", (0.2, -0.24, 0.23), (0.24, 0.24, 0.24), rot=(0, 0, 0.7))
    box("salt", (0.02, 0.1, 0.62), (0.2, 0.2, 0.2), rot=(0, 0, 0.9))
    box("salt", (-0.16, -0.34, 0.19), (0.16, 0.16, 0.16), rot=(0, 0, 0.4))


@model(None)
def deposits_sulphur():
    """A scorched mound that yellow crystals grow out of."""
    cone("scorched", (0, 0, 0.12), 0.63, 0.44, 0.24, n=8)
    cone("sulphur", (0, 0.02, 0.27), 0.42, 0.3, 0.1, n=8)
    for x, y, r, h, rot in (
        (0.03, 0.06, 0.17, 0.86, (0.05, 0.08, 0)), (-0.22, -0.04, 0.13, 0.6, (0.15, -0.45, 0)),
        (0.27, 0.0, 0.12, 0.56, (0.1, 0.5, 0.4)), (0.04, -0.24, 0.12, 0.46, (0.55, 0.05, 0.2)),
    ):
        shard("sulphurlight" if h < 0.6 else "sulphur", (x, y, 0.3), r, h, rot=rot, n=6)


@model(None)
def deposits_gas():
    """A vent, with green gas standing over it."""
    cone("vent", (0, 0, 0.17), 0.62, 0.32, 0.34, n=8)
    cone("ventlight", (0, 0, 0.36), 0.33, 0.28, 0.07, n=8)
    cone("black", (0, 0, 0.395), 0.21, 0.21, 0.02, n=8)
    box("ventlight", (-0.42, -0.24, 0.1), (0.26, 0.22, 0.2), rot=(0, 0, 0.4), top=0.8)
    ball("gas", (0.02, 0.0, 0.52), (0.17, 0.17, 0.15), sub=1)
    ball("gaslight", (0.12, 0.08, 0.78), (0.23, 0.22, 0.18), sub=1)
    ball("gas", (-0.1, 0.02, 1.02), (0.17, 0.16, 0.14), sub=1)
    ball("gaslight", (0.08, 0.06, 1.24), (0.11, 0.11, 0.1), sub=1)
