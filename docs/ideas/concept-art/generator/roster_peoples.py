"""The six neutral peoples of Long Combined: their settlements, who lives there and their flags. See
rosters.py. peoples_chains.py holds the three chains of events.

As in roster_events.py, most are parts of the pictures in docs/ideas/modes/art/map-events, at K of their size.
"""

import math

from build_models import PI, box, cone, limb, prism, sheet
from peoples_parts import K, P, peoples
from pictures import at, ball, dyed, picture, pinned, ring, surface, without

# --- Their flags -------------------------------------------------------------------


@peoples
def flag_pole():
    """The flag of a people in the town they like best: 1 by 1 and 3.2 high. The banner has the colour of the Side; the
    emblem of the people hangs before it."""
    cone("stonedark", (0, 0, 0.1), 0.36, 0.3, 0.2, n=8)
    limb("wood", (0, 0, 0.1), (0, 0, 3.1), 0.05, 0.035, n=6)
    ball("brass", (0, 0, 3.15), 0.08)
    limb("wood", (-0.5, -0.07, 2.9), (0.5, -0.07, 2.9), 0.03, n=5)
    sheet("side_color", (-0.45, -0.08, 2.88), (0.45, -0.08, 2.88), (0.45, -0.08, 1.45), (0, -0.08, 1.15), (-0.45, -0.08, 1.45))


def _emblem(make):
    """An emblem hangs at the origin, about its middle, 0.6 across, and faces -Y and +Y."""
    def made():
        with at(0, 0, 0):
            limb("cream", (0, -0.03, 0), (0, 0.03, 0), 0.33, n=12)
            for turn in (0, PI):
                with at(0, 0, 0, r=turn):
                    make()

    made.__name__ = make.__name__
    return peoples(pinned(0.33)(made))


@_emblem
def emblem_long_wicks():
    box("iron", (0, -0.05, -0.02), (0.16, 0.05, 0.22))
    box("ochre", (0, -0.08, -0.02), (0.1, 0.02, 0.16))
    cone("iron", (0, -0.05, 0.14), 0.14, 0.02, 0.1, n=4)


@_emblem
def emblem_moth_abbey():
    for s in (-1, 1):
        sheet("mothdark", (0.02 * s, -0.05, 0.08), (0.26 * s, -0.05, 0.17), (0.2 * s, -0.05, -0.04), (0.03 * s, -0.05, -0.1))
        sheet("moth", (0.02 * s, -0.045, -0.04), (0.17 * s, -0.045, -0.06), (0.12 * s, -0.045, -0.22))
    limb("bark", (0, -0.05, -0.16), (0, -0.05, 0.12), 0.035, n=5)


@_emblem
def emblem_dry_ferry():
    sheet("teal", (-0.24, -0.05, 0.0), (0.24, -0.05, 0.0), (0.15, -0.05, -0.12), (-0.15, -0.05, -0.12))
    sheet("wine", (0.0, -0.05, 0.24), (0.0, -0.05, 0.03), (0.18, -0.05, 0.03))
    for x in (-0.1, 0.1):
        limb("iron", (x, -0.03, -0.16), (x, -0.07, -0.16), 0.06, n=8)


@_emblem
def emblem_slow_court():
    limb("stonedark", (0, -0.05, -0.2), (0, -0.05, 0.12), 0.03, n=5)
    limb("stonedark", (-0.14, -0.05, 0.14), (0.14, -0.05, 0.14), 0.075, n=7)


@_emblem
def emblem_retired_regiment():
    box("steel", (0, -0.05, -0.06), (0.05, 0.02, 0.3))
    box("brass", (0, -0.055, 0.1), (0.18, 0.03, 0.04))
    for i in range(5):
        ball("bean", (0.07 * (-1) ** i, -0.06, -0.2 + 0.09 * i), (0.055, 0.02, 0.04))


@_emblem
def emblem_unpacked_circus():
    points = [((0.27 if i % 2 == 0 else 0.11) * math.sin(i * PI / 5), -0.05, (0.27 if i % 2 == 0 else 0.11) * math.cos(i * PI / 5)) for i in range(10)]
    surface("red", [(0, -0.07, 0), *points], [(0, 1 + (i + 1) % 10, 1 + i) for i in range(10)] + [(0, 1 + i, 1 + (i + 1) % 10) for i in range(10)])


# --- The Long Wicks ----------------------------------------------------------------


@peoples
def long_wick():
    """One of them, hooded and on stilts, with a lamp: 2.5 high."""
    with at(s=K), without(P, "guy"):
        picture(P["lamplighter"], lambda m, middle: None if middle.x > 1.05 else (0, 0, 0))


@peoples
def wick_lamp():
    """The lamp post they want at every crossing: 1 by 1, 2 high. Its Lamp is dark without Coal."""
    with at(s=K), without(P, "guy"):
        picture(P["lamplighter"], lambda m, middle: (-1.45, -0.25, 0) if middle.x > 1.05 else None)


@peoples
def wick_hut():
    """Their hut on long legs, on 3 by 3 and 4.2 high, a coal bin below it. Its Lamps hang from the eaves."""
    for x in (-0.75, 0.75):
        for y in (-0.7, 0.7):
            limb("bark", (x * 1.25, y * 1.25, 0), (x, y, 1.7), 0.08, 0.07, n=6)
        limb("wood", (x * 1.15, -0.8, 0.5), (x * 1.05, 0.75, 1.3), 0.035, n=4)
    box("wood", (0, 0, 1.75), (1.9, 1.8, 0.12))
    box("bark", (0, 0.1, 2.45), (1.4, 1.3, 1.3), top=0.92)
    cone("slate", (0, 0.1, 3.55), 1.25, 0.12, 1.1, rot=(0, 0, PI / 4), n=4)
    limb("iron", (0.35, 0.4, 3.3), (0.35, 0.4, 4.1), 0.08, n=6)
    box("black", (0, -0.58, 2.35), (0.42, 0.06, 1.0))
    for x in (-0.45, 0.45):
        box("ochre", (x, -0.57, 2.5), (0.22, 0.05, 0.3))
    for x, y in ((-0.95, -0.85), (0.95, -0.85), (-0.95, 0.95), (0.95, 0.95)):
        limb("dark", (x * 0.85, y * 0.85, 3.1), (x, y, 2.9), 0.015, n=4)
        box("glow_amber", (x, y, 2.72), (0.15, 0.15, 0.2))
        cone("iron", (x, y, 2.87), 0.14, 0.03, 0.1, n=4)
    for s in (-0.17, 0.17):
        limb("woodlight", (s, -1.6, 0), (s, -0.9, 1.75), 0.03, n=4)
    for i in range(6):
        t = 0.1 + i * 0.15
        limb("woodlight", (-0.18, -1.6 + 0.7 * t, 1.75 * t), (0.18, -1.6 + 0.7 * t, 1.75 * t), 0.022, n=4)
    box("wood", (0.1, 0.35, 0.25), (1.0, 0.7, 0.5))
    for i in range(5):
        ball("char", (-0.2 + 0.15 * i, 0.35 + 0.1 * (-1) ** i, 0.52), (0.17, 0.16, 0.13), sub=1)


# --- The Moth Abbey ----------------------------------------------------------------


@peoples
def moth_monk():
    """One of the Abbey, with a snuffed candle and a cloth with holes. A Unit's size."""
    with at(s=K), without(P, "guy"), dyed(side_color="wine"):
        picture(P["moth_monk"])


@peoples
def moth_abbey():
    """The abbey on 5 by 4 and 4.2 high: every window is shut, for there is no light in it."""
    box("rockdark", (0, 0, 0.08), (4.8, 3.6, 0.16), top=0.97)
    box("mothdark", (0.45, 0.2, 1.05), (3.2, 2.1, 1.9), top=0.96)
    prism("slate", (0.45, 0.2, 1.98), 2.5, 3.5, 1.25, PI / 2)
    box("mothdark", (-1.7, 0.2, 1.65), (1.2, 1.2, 3.1), top=0.9)
    cone("slate", (-1.7, 0.2, 3.65), 0.95, 0.05, 1.0, rot=(0, 0, PI / 4), n=4)
    box("black", (-1.7, -0.38, 2.7), (0.45, 0.06, 0.55))
    limb("grey", (-1.7, -0.42, 2.95), (-1.7, -0.42, 2.72), 0.02, n=4)
    ball("grey", (-1.7, -0.42, 2.66), (0.08, 0.05, 0.1))
    # The door, round as a moth hole, and shutters
    limb("bark", (0.45, -0.86, 0.7), (0.45, -0.95, 0.7), 0.5, n=10)
    limb("black", (0.45, -0.95, 0.68), (0.45, -0.97, 0.68), 0.38, n=10)
    for x in (-0.55, 1.5):
        box("bark", (x, -0.87, 1.2), (0.55, 0.08, 0.75))
        limb("wood", (x - 0.26, -0.93, 0.95), (x + 0.26, -0.93, 1.45), 0.025, n=4)
        limb("wood", (x + 0.26, -0.93, 0.95), (x - 0.26, -0.93, 1.45), 0.025, n=4)
    # A round window that was a rose once
    limb("cloth", (2.0, 0.2, 2.35), (2.12, 0.2, 2.35), 0.4, n=10)
    limb("mothdark", (2.12, 0.2, 2.35), (2.15, 0.2, 2.35), 0.2, n=8)
    # Curtains on a line, much eaten, and books
    for x in (0.9, 2.2):
        limb("wood", (x, -1.45, 0.1), (x, -1.45, 1.3), 0.035, n=5)
    limb("dark", (0.9, -1.45, 1.25), (2.2, -1.45, 1.25), 0.012, n=4)
    for x, m in ((1.2, "cloth"), (1.6, "moth"), (1.98, "cream")):
        sheet(m, (x - 0.16, -1.45, 1.25), (x + 0.16, -1.45, 1.25), (x + 0.16, -1.45, 0.62), (x + 0.04, -1.45, 0.75), (x - 0.05, -1.45, 0.5), (x - 0.16, -1.45, 0.66))
        limb("black", (x, -1.455, 0.95), (x, -1.465, 0.95), 0.05, n=6)
    for i, m in enumerate(("wine", "olive", "ochre", "plum")):
        box(m, (-0.7, -1.3, 0.2 + 0.09 * i), (0.42, 0.32, 0.08), rot=(0, 0, 0.25 * i))


# --- The Dry Ferry -----------------------------------------------------------------


def _ferry(m, middle):
    ladder = middle.x < -2.6 and middle.z < 1.6 and m in ("dark", "iron") and middle.y < 0
    boards = m == "woodlight" and middle.z < 0.4
    sign = m == "woodlight" and middle.x > 2.2
    return None if ladder or boards or sign or m == "stonelight" else (0, -0.3, 0)


@peoples
def ferry_boat():
    """One of their house-boats on wheels, 4.2 by 1.5 and 2.8 high. Its bow is to -X."""
    with at(s=K), without(P, "patch", "guy", "stones", "barrel"):
        picture(P["dry_ferry"], _ferry)


@peoples
def ferry_lighter():
    """The flat boat that hauls Goods over the bed for whoever they like, 2.6 by 1.1. It rolls to -Y."""
    with at(r=PI / 2, s=0.62):
        P["hull"]("wood", 4.0, 1.7, 0.6, 1.2, 0.74, 0.35)
        P["hull"]("teal", 4.1, 1.76, 1.05, 1.18, 0.985, 0.35)
        P["hull"]("bark", 3.8, 1.5, 1.12, 1.2, 0.99, 0.35)
        for x in (-1.0, 1.0):
            limb("iron", (x, -0.95, 0.46), (x, 0.95, 0.46), 0.06, n=5)
            for y in (-0.92, 0.92):
                P["wheel"](x, y, 0.46, 0.44, turn=PI / 2)
        limb("wood", (-1.2, 0, 1.2), (-1.2, 0, 3.0), 0.06, n=5)
        sheet("cloth", (-1.2, -0.7, 2.8), (-1.2, 0.7, 2.8), (-0.95, 0.6, 1.7), (-0.95, -0.6, 1.7))
    limb("wood", (-0.42, -0.8, 1.75), (0.42, -0.8, 1.75), 0.025, n=4)


@peoples
def ferry_goods():
    """What it carries."""
    for x, y, z, s in ((-0.18, 0.1, 0, 0.32), (0.18, 0.15, 0, 0.3), (0, 0.5, 0, 0.32), (0.0, 0.12, 0.31, 0.28)):
        box("wood", (x, y, z + s / 2), (s, s, s))
        box("goods", (x, y, z + s - 0.01), (s * 0.7, s * 0.7, 0.05))


@peoples
def ferryman():
    """With a pole, for the depth. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="teal", hat="wheat", left=(0.4, -0.35, 1.25), right=(-0.1, -0.4, 1.45), legs="dark")
        limb("woodlight", (0.55, -0.35, 0.0), (0.1, -0.5, 2.5), 0.03, n=5)


@peoples
def ferry_landing():
    """Their landing stage beside the bed, 3 by 2, with the timetable and a bell. The river side is -Y."""
    for x in (-1.3, 0, 1.3):
        for y in (-0.8, 0.6):
            limb("bark", (x, y, 0), (x, y, 0.5 if y > 0 else 0.85), 0.08, n=6)
    for i in range(8):
        box("plank" if i % 2 else "woodlight", (-1.3 + i * 0.37, -0.1, 0.45), (0.34, 1.7, 0.07), rot=(0, 0, 0.02 * (-1) ** i))
    for i in range(3):
        box("wood", (0, 0.85 + 0.2 * i, 0.32 - 0.13 * i), (0.9, 0.22, 0.06))
    for x in (0.65, 1.25):
        limb("wood", (x, 0.55, 0.45), (x, 0.55, 1.75), 0.04, n=5)
    box("tealdark", (0.95, 0.55, 1.45), (0.85, 0.07, 0.7))
    for sign in (-1, 1):
        for i in range(4):
            box("paper", (0.95, 0.55 + 0.045 * sign, 1.68 - 0.14 * i), (0.65 - 0.12 * (i % 2), 0.01, 0.06))
    limb("wood", (-1.2, 0.5, 0.45), (-1.2, 0.5, 1.5), 0.04, n=5)
    limb("wood", (-1.2, 0.5, 1.45), (-0.85, 0.5, 1.45), 0.03, n=4)
    cone("brass", (-0.88, 0.5, 1.28), 0.12, 0.06, 0.2, n=8)
    ring("wine", (0.1, -0.86, 0.68), 0.16, 0.045, (PI / 2, 0, 0), 9)
    limb("bark", (0.1, -0.8, 0), (0.1, -0.8, 0.85), 0.05, n=5)


@peoples
def river_bed_a():
    """One cell of the old river bed: flat, cracked and dry. Turn it by quarters."""
    surface("bed", [(-0.5, -0.5, 0.012), (0.5, -0.5, 0.012), (0.5, 0.5, 0.012), (-0.5, 0.5, 0.012)], [(0, 1, 2, 3)])
    _cracks([(-0.5, -0.1), (-0.15, 0.05), (0.1, -0.2), (0.5, -0.1)], [(0.1, -0.2), (0.02, -0.5)], [(-0.15, 0.05), (-0.05, 0.5)])


@peoples
def river_bed_b():
    surface("bed", [(-0.5, -0.5, 0.012), (0.5, -0.5, 0.012), (0.5, 0.5, 0.012), (-0.5, 0.5, 0.012)], [(0, 1, 2, 3)])
    _cracks([(-0.5, -0.1), (-0.2, -0.25), (0.02, -0.5)], [(-0.05, 0.5), (0.2, 0.15), (0.5, -0.1)])
    for x, y, r in ((-0.25, 0.2, 0.07), (0.25, -0.2, 0.05), (0.3, -0.28, 0.035)):
        ball("stonelight", (x, y, 0.02), (r, r * 0.8, r * 0.6))


def _cracks(*lines):
    for line in lines:
        for (x, y), (u, v) in zip(line, line[1:]):
            n = math.hypot(u - x, v - y)
            a, b = (v - y) / n * 0.012, -(u - x) / n * 0.012
            surface("beddark", [(x - a, y - b, 0.018), (x + a, y + b, 0.018), (u + a, v + b, 0.018), (u - a, v - b, 0.018)], [(0, 1, 2, 3), (3, 2, 1, 0)])


@peoples
@pinned(0.0)
def river_water():
    """One cell of the river that came back, 0.35 deep over the bed."""
    surface("water", [(-0.5, -0.5, 0.35), (0.5, -0.5, 0.35), (0.5, 0.5, 0.35), (-0.5, 0.5, 0.35)], [(0, 1, 2, 3)])
    for x, y in ((-0.2, 0.15), (0.2, -0.25)):
        surface("basinlight", [(x - 0.14, y, 0.356), (x, y - 0.03, 0.356), (x + 0.14, y, 0.356), (x, y + 0.03, 0.356)], [(0, 1, 2, 3)])


# --- The Slow Court ----------------------------------------------------------------


def _judge(wig, head):
    """A judge of the picture's middle, 0 at its seat: 4 m high there with its wig."""
    def by(m, middle):
        near = abs(middle.x - 0.1) < 1.3 and middle.z < 5
        if not near or m == "paper" or m == "stonedark" and middle.x > 0.6 and middle.y < -0.4:
            return None
        top = middle.z > 3.42 and middle.y < 1.45 and m != "moss" and not (m == "stonedark" and middle.y > 1.5)
        if m == "stonelight" and not wig:
            return None
        return ((-0.1, -1.05, -3.42) if head else (-0.1, -0.85, 0)) if top == head else None

    with at(s=K), without(P, "patch", "guy", "tuft"):
        picture(P["slow_court"], by)


@peoples
def judge():
    """A judge of stone on its seat, 1.5 by 2 and 2.4 high to the neck. Three of them make the court: scale two to 0.8."""
    _judge(True, False)


@peoples
@pinned(0.0)
def judge_head_wig():
    """The head of the first judge, about its neck: it turns about Y, one word per minute."""
    _judge(True, True)


@peoples
@pinned(0.0)
def judge_head():
    _judge(False, True)


@peoples
@pinned(0.0)
def judge_hammer():
    """The hammer of the third, held at the origin: it falls about X."""
    limb("stonedark", (0, 0, 0), (0, 0, 0.6), 0.055, n=6)
    limb("stonedark", (-0.22, 0, 0.62), (0.22, 0, 0.62), 0.14, n=8)


@peoples
def court_bird():
    """Who sits on the second judge."""
    ball("feather", (0, 0, 0.1), (0.07, 0.13, 0.08))
    ball("feather", (0, -0.11, 0.19), 0.055)
    limb("ochre", (0, -0.14, 0.19), (0, -0.22, 0.18), 0.02, 0, n=4)


# --- The Retired Regiment ----------------------------------------------------------


def _regiment(part):
    """0 is the old soldier in the armchair, 1 the swords with beans, 2 the rest."""
    def by(m, middle):
        of = 1 if middle.x > 0.95 else 0 if math.hypot(middle.x - 0.1, middle.y - 0.1) < 1.0 and middle.y < 1.25 and m != "wood" else 2
        if of != part or part == 2 and middle.z > 3.5:
            return None
        return ((-0.1, -0.25, -0.08), (-1.8, -0.25, -0.08), (0.9, -0.3, 0))[part]

    with at(s=K), without(P, "patch"), dyed(side_color="rival"):
        picture(P["retired_regiment"], by)


@peoples
def old_colonel():
    """In the armchair with a cup of tea: 1 by 1. Not a Unit: this one stays."""
    _regiment(0)


@peoples
def bean_swords():
    """Beans that grow up three swords: 1 by 1."""
    _regiment(1)


@peoples
def regiment_yard():
    """Their flag, a shield and a helmet with flowers: 2 by 2."""
    _regiment(2)


@peoples
def veteran():
    """One of the two hundred who stand up once more: with a helmet and a rake. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="olive", legs="olive", left=(0.4, -0.35, 1.2), right=(-0.4, -0.2, 0.85))
        for s in (-1, 1):
            limb("white", (0, -0.17, 1.45), (0.14 * s, -0.19, 1.43), 0.04, 0.02, n=5)
        cone("iron", (0, 0, 1.68), 0.27, 0.25, 0.04, n=9)
        ball("iron", (0, 0, 1.68), (0.19, 0.19, 0.16))
        limb("woodlight", (0.4, -0.35, 0), (0.4, -0.35, 2.1), 0.03, n=5)
        box("wood", (0.4, -0.35, 2.1), (0.5, 0.05, 0.06))
        for i in range(4):
            limb("iron", (0.2 + 0.13 * i, -0.35, 2.1), (0.2 + 0.13 * i, -0.42, 2.25), 0.015, n=4)
        for i in range(3):
            box("ochre" if i % 2 else "rival", (0.08 + 0.08 * i, -0.17, 1.22), (0.06, 0.03, 0.1))


@peoples
def regiment_house():
    """One of their houses, 3 by 2 and 2.1 high: turf, planks and old shields."""
    box("cloth", (0, 0, 0.6), (2.4, 1.5, 1.2))
    prism("strawdark", (0, 0, 1.15), 2.0, 2.8, 1.0, PI / 2)
    prism("straw", (0, 0, 1.22), 1.9, 2.55, 0.97, PI / 2)
    box("bark", (0.3, -0.77, 0.5), (0.5, 0.06, 0.95))
    for x in (-0.65, 0.9):
        box("bark", (x, -0.77, 0.75), (0.42, 0.05, 0.42))
        box("ochre", (x, -0.8, 0.75), (0.32, 0.02, 0.32))
        box("wood", (x, -0.85, 0.48), (0.5, 0.18, 0.12))
        for i in range(3):
            ball("rival" if i % 2 else "ochre", (x - 0.14 + 0.14 * i, -0.87, 0.6), 0.06)
    limb("stonedark", (-0.8, 0.3, 1.5), (-0.8, 0.3, 2.3), 0.14, n=6)
    for x, m in ((-1.24, "rival"), (1.24, "olive")):
        limb(m, (x * 0.97, 0, 0.75), (x * 1.02, 0, 0.75), 0.32, n=8)
        limb("brass", (x * 1.02, 0, 0.75), (x * 1.05, 0, 0.75), 0.1, n=6)


# --- The Unpacked Circus -----------------------------------------------------------


def _circus(m, middle):
    ball_or_child = math.hypot(middle.x - 0.15, middle.y + 0.6) < 0.5 and 1.0 < middle.z < 3 and m in ("ochre", "rival")
    return None if ball_or_child else (0, -0.3, 0)


@peoples
def circus_stage():
    """The wagon folded out to a stage: on 4 by 3 of its free spot of 4 by 4, 2.3 high. Its Lamps burn during the show."""
    with at(s=0.8), without(P, "patch", "guy"):
        picture(P["unpacked_circus"], _circus)


@peoples
def circus_ball():
    """The ball that somebody stands on: it rolls."""
    ball("ochre", (0, 0, 0.32), 0.32)
    ring("rival", (0, 0, 0.32), 0.32, 0.03, (0.4, 0.3, 0), 12)


@peoples
def circus_wagon():
    """The same wagon packed, 1.4 by 3: they leave with it in the night. It rolls to -Y."""
    box("wood", (0, 0, 0.62), (1.3, 2.8, 0.14))
    box("wine", (0, 0, 1.35), (1.25, 2.7, 1.35))
    for i in range(6):
        y = -1.125 + i * 0.45
        for s in (-1, 1):
            sheet("cloth" if i % 2 else "rival", (0, y - 0.225, 2.4), (0, y + 0.225, 2.4), (0.75 * s, y + 0.225, 2.0), (0.75 * s, y - 0.225, 2.0))
    for s in (-1, 1):
        prism("wine", (0, 1.33 * s, 1.98), 1.3, 0.06, 0.4)
        for y in (-0.95, 0.95):
            P["wheel"](0.7 * s, y, 0.42, 0.42)
        for y in (-0.7, 0, 0.7):
            box("ochre", (0.64 * s, y, 1.4), (0.04, 0.4, 0.55))
            box("plum", (0.655 * s, y, 1.4), (0.03, 0.3, 0.44))
    limb("wood", (0, -1.4, 0.55), (0, -2.3, 0.65), 0.05, n=5)
    for s in (-1, 1):
        limb("dark", (0.45 * s, -1.4, 1.7), (0.45 * s, -1.6, 1.75), 0.015, n=4)
        ball("glow_amber", (0.45 * s, -1.62, 1.66), 0.08)


@peoples
def ringmaster():
    """With a high hat and a brass horn. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="wine", legs="dark", left=(0.6, -0.2, 1.75), right=(-0.3, -0.4, 1.35))
        cone("dark", (0, 0, 1.7), 0.24, 0.24, 0.03, n=9)
        cone("dark", (0, 0, 1.87), 0.14, 0.16, 0.32, n=9)
        cone("rival", (0, 0, 1.75), 0.15, 0.15, 0.07, n=9)
        cone("brass", (-0.15, -0.6, 1.45), 0.18, 0.04, 0.32, rot=(PI / 2 + 0.3, 0, 0), n=8)


@peoples
def acrobat():
    """Who stands on the ball. A Unit's size, but small."""
    with at(s=0.52):
        P["guy"](0, 0, body="plum", left=(0.62, -0.1, 1.6), right=(-0.62, -0.1, 1.5), legs="cloth")
        for s, m in ((-1, "ochre"), (1, "rival"), (0, "teal")):
            ball(m, (0.35 * s, -0.15, 2.0 + 0.25 * (s == 0)), 0.09)


@peoples
def circus_star():
    """The star on a Cart that is theirs now, about its middle, facing -Y."""
    points = [((0.2 if i % 2 == 0 else 0.085) * math.sin(i * PI / 5), 0, 0.2 + (0.2 if i % 2 == 0 else 0.085) * math.cos(i * PI / 5)) for i in range(10)]
    surface("yolk", [(0, -0.03, 0.2), *points], [(0, 1 + (i + 1) % 10, 1 + i) for i in range(10)] + [(0, 1 + i, 1 + (i + 1) % 10) for i in range(10)])


import peoples_chains  # noqa: E402, F401
