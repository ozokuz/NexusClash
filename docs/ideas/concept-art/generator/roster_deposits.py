"""The Deposits of the Raw resources that come after Wood, Ore and Crystal. See rosters.py.

They belong to no Faction. Like the three shipped Deposits they are a few big blocks in plain
colours, on 1.3 m, which is what the Deposit scene scales to its footprint. The game looks down
on them, so each has an outline of its own from above and a colour that no other has.
"""

from build_models import C, COLORS, PI, SN, ball, box, cone, limb, model, shard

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
COLORS["petrified"] = "8f8894"
COLORS["petrifieddark"] = "6b6472"
COLORS["agate"] = "c9553d"
COLORS["agatelight"] = "f3b98f"


@model(None)
def deposits_stone():
    """Slabs that split off in steps, paler and flatter than the rock Ore is in."""
    box("rock", (0.08, 0.12, 0.31), (0.8, 0.66, 0.62), rot=(0.03, -0.05, 0.3), top=0.9)
    box("rocklight", (0.12, 0.14, 0.7), (0.58, 0.48, 0.2), rot=(0.03, -0.05, 0.42), top=0.92)
    box("rock", (-0.34, -0.16, 0.2), (0.46, 0.5, 0.4), rot=(0, 0.06, -0.2), top=0.88)
    box("rocklight", (0.26, -0.4, 0.13), (0.46, 0.34, 0.26), rot=(0, 0, 0.12), top=0.9)


@model(None)
def deposits_clay():
    """A bank cut in terraces, with a wet hollow in the middle."""
    cone("claydry", (0, 0, 0.13), 0.64, 0.58, 0.26, n=9)
    cone("claypale", (0.06, 0.1, 0.33), 0.5, 0.42, 0.16, rot=(0, 0, 0.3), n=8)
    cone("claywet", (0.08, 0.06, 0.405), 0.3, 0.3, 0.03, n=8)
    box("claypale", (-0.4, -0.34, 0.31), (0.3, 0.2, 0.14), rot=(0, 0, 0.7), top=0.9)
    box("claydry", (0.36, -0.36, 0.32), (0.26, 0.2, 0.14), rot=(0, 0, -0.5), top=0.9)


@model(None)
def deposits_coal():
    """Black blocks that broke along flat faces, leaning on each other."""
    box("coal", (0.05, 0.12, 0.36), (0.62, 0.56, 0.72), rot=(0.14, -0.1, 0.5), top=0.72)
    box("coallight", (0.07, 0.1, 0.72), (0.34, 0.3, 0.12), rot=(0.14, -0.1, 0.5), top=0.8)
    box("coallight", (-0.36, -0.12, 0.21), (0.42, 0.42, 0.42), rot=(-0.2, 0.2, 0.2), top=0.75)
    box("coal", (0.34, -0.3, 0.19), (0.44, 0.38, 0.38), rot=(0.2, 0.12, -0.35), top=0.75)
    box("coallight", (-0.1, -0.46, 0.1), (0.24, 0.22, 0.2), rot=(0.1, 0.2, 0.7), top=0.8)


@model(None)
def deposits_berries():
    """Low bushes with fruit as big as fists: from above it is red dots on green."""
    box("bush", (0.12, 0.14, 0.4), (0.78, 0.72, 0.62), rot=(0, 0, 0.35), top=0.8)
    box("bushlight", (-0.32, -0.2, 0.28), (0.52, 0.5, 0.48), rot=(0, 0, -0.25), top=0.78)
    for x, y, z in (
        (0.02, 0.02, 0.73), (0.34, 0.2, 0.71), (0.06, 0.38, 0.7), (0.4, -0.16, 0.5), (0.1, -0.24, 0.54),
        (-0.36, -0.12, 0.53), (-0.16, -0.38, 0.46), (-0.5, -0.36, 0.38), (0.5, 0.1, 0.36), (-0.24, 0.2, 0.5),
    ):
        ball("berry", (x, y, z), 0.095, sub=1)


@model(None)
def deposits_herbs():
    """Tufts of broad leaves with white flowers standing over them."""
    for x, y, k, t in ((0.12, 0.18, 1.0, 0.2), (-0.32, -0.14, 0.8, 0.9), (0.3, -0.3, 0.72, 1.5)):
        for i in range(6):
            a = t + i * PI / 3
            reach = 0.3 * k
            limb("herb" if i % 2 else "herbdark", (x + 0.04 * C(a), y + 0.04 * SN(a), 0),
                 (x + reach * C(a), y + reach * SN(a), 0.44 * k), 0.11 * k, 0.02, n=4)
        limb("herbdark", (x, y, 0), (x, y, 0.72 * k), 0.025, n=4)
        cone("bloom", (x, y, 0.74 * k), 0.06, 0.15 * k, 0.09, n=6)
        ball("bloomcore", (x, y, 0.8 * k), 0.06 * k, sub=1)


@model(None)
def deposits_water():
    """A spring in a ring of flat stones."""
    cone("bank", (0, 0, 0.07), 0.63, 0.58, 0.14, n=10)
    cone("pool", (0, 0, 0.15), 0.5, 0.5, 0.05, n=10)
    cone("poollight", (0.06, 0.05, 0.185), 0.24, 0.22, 0.03, n=8)
    cone("pool", (0.06, 0.05, 0.2), 0.13, 0.12, 0.03, n=8)
    for i, (k, h) in enumerate(((1.0, 0.2), (0.8, 0.13), (1.1, 0.28), (0.8, 0.15), (1.0, 0.22), (0.7, 0.12))):
        a = i * PI / 3 + 0.4
        box("bank" if i % 2 else "stonelight", (0.51 * C(a), 0.51 * SN(a), 0.08 + h / 2), (0.24 * k, 0.2, h),
            rot=(0, 0, a + PI / 2), top=0.8)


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


@model(None)
def deposits_petrified_wood():
    """A tree that turned to stone and then fell over: the breaks are red."""
    def cut(at, along, r):
        """The rings on the broken end of a trunk."""
        tip = [at[i] + along[i] * 0.012 for i in range(3)]
        end = [at[i] + along[i] * 0.024 for i in range(3)]
        limb("agate", at, tip, r * 0.8, n=7)
        limb("agatelight", tip, end, r * 0.42, n=7)

    limb("petrified", (0.18, 0.26, 0), (0.2, 0.27, 0.86), 0.27, 0.22, n=7)
    cut((0.2, 0.27, 0.86), (0, 0, 1), 0.22)
    limb("petrifieddark", (0.24, 0.2, 0.5), (0.5, 0.08, 0.78), 0.09, 0.05, n=5)
    limb("petrifieddark", (-0.42, 0.1, 0.19), (0.3, -0.36, 0.19), 0.19, 0.17, n=7)
    cut((-0.42, 0.1, 0.19), (-0.84, 0.54, 0), 0.19)
    cut((0.3, -0.36, 0.19), (0.84, -0.54, 0), 0.17)
    box("petrified", (-0.34, -0.36, 0.09), (0.26, 0.18, 0.18), rot=(0, 0, 0.5), top=0.8)
