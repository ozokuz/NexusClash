"""The Long Combined objectives. See roster_events.py; The Stalled Colossus and what else walks is in
events_creatures.py."""

import math
import random

from build_models import COLORS, PI, box, cone, limb, path, prism, sheet
from events_parts import K, P, events
from pictures import at, ball, dyed, picture, pinned, ring, surface, without

COLORS.update({"keep": "7d7a72", "keepdark": "5c5a56", "keeplight": "98948a", "slate": "4c545c", "white": "dcd9cd", "red": "8d4644"})


# --- The Keep in the Weather -------------------------------------------------------


@events
def keep():
    """A ruined keep on 5 by 5 with a good roof in one half. Its gate, 1.4 wide, is to -Y. 3.6 high."""
    rnd = random.Random(12)
    box("keepdark", (0, 0, 0.05), (5, 5, 0.1), top=0.98)
    walls = (
        ((-2.2, 0.0), (0.5, 4.4), 2.0), ((2.2, 0.9), (0.5, 2.6), 2.0), ((0, 2.2), (4.4, 0.5), 2.0),
        ((-1.55, -2.2), (1.7, 0.5), 1.7), ((1.35, -2.2), (1.3, 0.5), 1.3), ((2.2, -1.3), (0.5, 1.8), 0.7),
    )
    for (x, y), (w, d), h in walls:
        box("keep", (x, y, h / 2), (w, d, h), top=0.97)
    for i in range(9):  # What is left of the battlements
        box("keeplight", (-2.2, -2.0 + i * 0.5, 2.1), (0.5, 0.28, 0.25))
    for i in range(3):
        box("keeplight", (-2.0 + i * 0.5, -2.2, 1.8), (0.28, 0.5, 0.25))
    cone("keep", (-2.0, 2.0, 1.55), 0.85, 0.75, 3.1, n=8)
    cone("keeplight", (-2.0, 2.0, 3.12), 0.88, 0.88, 0.18, n=8)
    for i in range(8):
        a = i * PI / 4
        if i != 6:
            box("keeplight", (-2.0 + 0.72 * math.cos(a), 2.0 + 0.72 * math.sin(a), 3.33), (0.25, 0.25, 0.26), rot=(0, 0, a))
    # The roof over the back half, on four posts
    prism("slate", (0.3, 0.95, 2.05), 3.0, 4.2, 1.05, PI / 2)
    for x in (-1.2, 1.7):
        limb("wood", (x, -0.4, 0.1), (x, -0.4, 2.1), 0.09, n=6)
        limb("woodlight", (x, -0.4, 1.5), (x - 0.35 * (1 if x > 0 else -1), -0.4, 2.05), 0.05, n=5)
    # The gate's arch and stones that fell
    box("keeplight", (0, -2.2, 1.62), (1.5, 0.55, 0.24))
    for x in (-0.72, 0.72):
        box("keepdark", (x, -2.25, 0.75), (0.2, 0.6, 1.5))
    for _ in range(9):
        x, y, r = rnd.uniform(0.9, 2.3), rnd.uniform(-1.9, -0.7), rnd.uniform(0.1, 0.24)
        box("keep", (x, y, 0.1 + r / 2), (r * 1.4, r, r), rot=(rnd.random() * 0.4, 0.2, rnd.random() * 3))
    ball("moss", (-2.2, -0.8, 2.0), (0.28, 0.6, 0.1))
    ball("moss", (2.2, 1.4, 2.0), (0.28, 0.5, 0.1))
    ball("moss", (1.7, -1.6, 0.1), (0.6, 0.5, 0.08))


@events
def keep_flag():
    """The colours of who holds it, 1.3 high, for the tower."""
    limb("dark", (0, 0, 0), (0, 0, 1.3), 0.035, 0.025, n=5)
    sheet("side_color", (0.02, 0, 1.25), (0.75, 0.08, 1.05), (0.02, 0, 0.8))


@events
def bandit():
    """Who moves in when nobody comes, with a club. A Unit's size."""
    with at(s=K), without(P, "patch"):
        P["guy"](0, 0, body="olive", legs="dark", hat="wine", left=(0.45, -0.35, 1.3), right=(-0.4, -0.2, 0.85))
        box("red", (0, -0.16, 1.56), (0.27, 0.12, 0.12))
        limb("wood", (0.45, -0.35, 1.25), (0.55, -0.55, 1.95), 0.03, 0.08, n=6)


# --- The Paymaster's Wagon ---------------------------------------------------------


@events
def pay_wagon():
    """An iron wagon, 1.2 by 2.2 and 2.6 high with its flag. Two pack beasts pull it to -Y; Lamps on its box."""
    def by(m, middle):
        front = middle.y < -0.2 and m not in ("wood",) or middle.x < -1.1 or middle.x > 1.6
        driver = -0.6 < middle.y < 0.7 and m in ("wine", "skin", "dark") and abs(middle.x - 0.35) < 0.6 and middle.z > 1.0 and middle.z < 2.9
        return None if front or driver else (-0.35, -1.75, 0)

    with at(s=K), without(P, "patch", "beast"):
        picture(P["paymasters_wagon"], by)


@events
def pay_chest():
    """One of its chests: two hands to carry. 0.45 wide."""
    box("iron", (0, 0, 0.13), (0.44, 0.3, 0.26))
    cone("iron", (0, 0, 0.27), 0.17, 0.17, 0.44, rot=(0, PI / 2, 0), n=8)
    for x in (-0.15, 0.15):
        box("brass", (x, 0, 0.15), (0.05, 0.32, 0.3))
    box("brass", (0, -0.17, 0.24), (0.1, 0.04, 0.12))


@events
def paymaster():
    """The driver and paymaster, in wine red with a high hat. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="wine", hat="dark", left=(0.3, -0.5, 1.0), right=(-0.3, -0.5, 1.0), legs="dark")


@events
def pay_guard():
    """A hired guard with spear and shield. A Unit's size."""
    with at(s=K), dyed(side_color="wine"):
        P["guy"](0, 0, body="coat", hat="iron", legs="dark", right=(-0.5, -0.3, 1.1))
        limb("woodlight", (-0.5, -0.3, 0), (-0.5, -0.3, 2.5), 0.03, n=5)
        cone("steel", (-0.5, -0.3, 2.65), 0.08, 0, 0.36, n=4)
        box("wine", (0.42, -0.25, 0.95), (0.55, 0.09, 0.75), top=0.85)


# --- The Champions' Ring -----------------------------------------------------------


@events
def ring_rope():
    """Twelve posts and a rope round a ground 7 across, open to -Y. Sand inside."""
    n = 24
    surface("wheat", [(0, 0, 0.02)] + [(3.3 * math.cos(i * 2 * PI / n), 3.3 * math.sin(i * 2 * PI / n), 0.01) for i in range(n)], [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
    surface("cloth", [(r * math.cos(i * 2 * PI / 16), r * math.sin(i * 2 * PI / 16), 0.03) for r in (0.8, 0.92) for i in range(16)], [(i, 16 + i, 16 + (i + 1) % 16, (i + 1) % 16) for i in range(16)])
    posts = [(3.5 * math.cos(-PI / 2 + (i + 0.5) * PI / 6), 3.5 * math.sin(-PI / 2 + (i + 0.5) * PI / 6)) for i in range(12)]
    for i, (x, y) in enumerate(posts):
        limb("wood", (x, y, 0), (x, y, 0.75), 0.06, n=6)
        ball("brass", (x, y, 0.78), 0.07)
        if i < 11:
            u, v = posts[i + 1]
            path("red", [(x, y, 0.62), ((x + u) / 2, (y + v) / 2, 0.48), (u, v, 0.62)], 0.03, n=4)


# --- The Refugee Column ------------------------------------------------------------


@events
def refugee_a():
    """With a bundle on the back. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="cloth", legs="brown", hat="wheat", left=(0.25, -0.35, 1.2), right=(-0.35, -0.3, 1.0))
        ball("olive", (0, 0.35, 1.25), (0.3, 0.24, 0.34))
        limb("wood", (-0.35, -0.3, 0), (-0.35, -0.32, 1.5), 0.03, n=4)


@events
def refugee_b():
    """In a long coat, with a child on the arm. A Unit's size."""
    with at(s=K):
        P["guy"](0, 0, body="wine", robe=True, left=(0.28, -0.4, 1.15), right=(-0.2, -0.42, 1.0))
        cone("ochre", (0, 0.03, 1.72), 0.23, 0.1, 0.22, n=7)
        ball("cloth", (0.12, -0.42, 1.2), (0.17, 0.14, 0.22))
        ball("skin", (0.15, -0.42, 1.47), 0.12)


@events
def handcart():
    """All that they have, on two wheels: 0.8 by 1.5. Its shafts are to -Y."""
    with at(s=K):
        box("wood", (0, 0.2, 0.55), (0.95, 1.3, 0.1))
        for s in (-1, 1):
            box("woodlight", (0.48 * s, 0.2, 0.7), (0.06, 1.3, 0.25))
            P["wheel"](0.58 * s, 0.3, 0.42, 0.42)
            limb("wood", (0.4 * s, -0.4, 0.55), (0.35 * s, -1.4, 0.8), 0.035, n=5)
        limb("wood", (0.35, -1.38, 0.8), (-0.35, -1.38, 0.8), 0.035, n=5)
        box("cloth", (-0.1, 0.4, 0.85), (0.7, 0.8, 0.45), top=0.85)
        ball("red", (0.18, -0.1, 0.8), (0.24, 0.22, 0.26))
        limb("olive", (-0.45, 0.35, 1.15), (0.35, 0.45, 1.15), 0.14, n=7)
        limb("wood", (0.3, 0.6, 1.0), (0.35, 0.75, 1.5), 0.03, n=4)
        box("woodlight", (0.36, 0.7, 1.55), (0.35, 0.06, 0.3))


@events
def refugee_tent():
    """A sheet over a pole, on 2 by 2, open to -Y."""
    for y in (-0.8, 0.8):
        limb("wood", (0, y, 0), (0, y, 1.15), 0.035, n=5)
    limb("wood", (0, -0.9, 1.12), (0, 0.9, 1.12), 0.03, n=5)
    for s in (-1, 1):
        sheet("cloth" if s > 0 else "ochre", (0, -0.85, 1.14), (0, 0.85, 1.14), (0.8 * s, 0.9, 0.03), (0.8 * s, -0.9, 0.03))
    sheet("olive", (0, 0.8, 1.1), (0.76, 0.85, 0.03), (-0.76, 0.85, 0.03))
    box("wine", (-0.25, 0, 0.05), (0.45, 1.2, 0.1))
    box("olive", (0.3, 0.1, 0.05), (0.4, 1.1, 0.1))


# --- The Question Machine ----------------------------------------------------------


def _machine(m, middle):
    return None if middle.x < -1.95 and middle.y < -0.9 and m != "stonedark" or m == "glass" else (0, -0.35, 0)


@events
def question_machine():
    """The engine on 4 by 2 and 2.9 high, its slot and dials to -Y, its funnel at +X. Its Lamp: the two dials."""
    with at(s=K), without(P, "patch", "guy", "crate"):
        picture(P["question_machine"], _machine)


@events
def machine_jam():
    """Stone in its funnel, when the leader jams it."""
    for i, (x, y, z) in enumerate(((0, 0, 0.1), (0.2, 0.05, 0.12), (-0.15, 0.12, 0.13), (0.03, -0.17, 0.14), (0.05, 0.05, 0.28))):
        box("stone" if i % 2 else "stonelight", (x, y, z), (0.24, 0.2, 0.2), rot=(0.3 * i, 0.2, i))


# --- The Truce Fair and white stones -----------------------------------------------


@events
def white_stone_a():
    """Stones that mark where nobody fights: a ring of them, one or two in each cell."""
    ball("white", (0, 0, 0.13), (0.24, 0.2, 0.17), rot=(0, 0, 0.4), sub=1)


@events
def white_stone_b():
    ball("white", (0.1, 0.05, 0.11), (0.19, 0.17, 0.14), rot=(0.2, 0, 1.4), sub=1)
    ball("white", (-0.2, -0.05, 0.07), (0.12, 0.13, 0.09), sub=1)


@events
def white_stone_c():
    ball("white", (0, 0, 0.22), (0.17, 0.15, 0.27), rot=(0.1, 0.1, 0.9), sub=1)


def _stall(cloth):
    for x in (-0.85, 0.85):
        for y, h in ((-0.4, 1.45), (0.4, 1.75)):
            limb("wood", (x, y, 0), (x, y, h), 0.045, n=5)
    for i in range(6):
        x = -0.99 + i * 0.33
        sheet(cloth if i % 2 else "cream", (x, -0.75, 1.36), (x + 0.33, -0.75, 1.36), (x + 0.33, 0.45, 1.8), (x, 0.45, 1.8))
        sheet(cloth if i % 2 else "cream", (x, -0.75, 1.36), (x + 0.33, -0.75, 1.36), (x + 0.165, -0.76, 1.18))
    box("plank", (0, -0.25, 0.62), (1.8, 0.7, 0.08))
    box("wood", (0, -0.5, 0.32), (1.7, 0.06, 0.55))
    for i, x in enumerate((-0.6, 0, 0.6)):
        box("wood", (x, -0.25, 0.72), (0.46, 0.5, 0.13))
        for j in range(3):
            ball("goods", (x - 0.13 + 0.13 * j, -0.25 + 0.08 * (-1) ** (i + j), 0.81), 0.09)


@events
def fair_stall():
    """A Side's stall, 2 by 1, 1.8 high. `Goods` is what it sells."""
    _stall("side_color")


@events
def trader_stall():
    """The same for the Traders."""
    _stall("awning")


# --- The Cracked Dam ---------------------------------------------------------------

DAM = 7.4  # Its length, along X.


def _dam_stones(x0, x1, top=7):
    for i in range(16):
        x = -DAM / 2 + (i + 0.5) * DAM / 16
        if not x0 <= x <= x1:
            continue
        for j in range(5):
            if j * 7 < top * 5:
                box(("stone", "stonedark", "stonelight", "stone")[(i * 3 + j * 5) % 4], (x + (j % 2) * 0.12 - 0.06, 0.018 * x * x - 0.12 + 0.05 * j, 0.24 + 0.47 * j), (0.45, 0.7 - 0.05 * j, 0.46), rot=(0, 0, 0.04 * x), top=0.97)


@events
def dam():
    """The dam on 8 by 3, 2.6 high: a wall that bows to -Y, where the valley is. The lake behind it is apart."""
    _dam_stones(-9, 9)
    for i in range(12):
        x = -DAM / 2 + (i + 0.5) * DAM / 12
        box("stonelight", (x, 0.018 * x * x + 0.1, 2.45), (0.62, 0.95, 0.12), rot=(0, 0, 0.04 * x))
    for s in (-1, 1):
        box("rock", (3.75 * s, 0.55, 1.2), (0.7, 1.7, 2.4), top=0.8)
        ball("rockdark", (3.7 * s, -0.55, 0.3), (0.45, 0.5, 0.5), sub=1)


@events
@pinned(0.0)
def dam_lake():
    """The lake behind it: 7 by 1.6, 2.1 above the valley. It is gone after the flood."""
    surface("water", [(-3.4, 0.45, 2.1), (3.4, 0.45, 2.1), (3.4, 2.0, 2.1), (-3.4, 2.0, 2.1)], [(0, 1, 2, 3)])


@events
@pinned(0.0)
def dam_crack():
    """One of two cracks in its face with the water that comes through: hidden when it is mended. It lies on the face at the origin."""
    for points in ([(0, -0.36, 2.35), (0.16, -0.4, 1.95), (-0.06, -0.46, 1.5), (0.13, -0.52, 1.1), (0.03, -0.54, 0.75)], [(-0.06, -0.46, 1.5), (-0.35, -0.47, 1.25)], [(0.16, -0.4, 1.95), (0.42, -0.42, 1.8)]):
        path("black", points, 0.05, 0.03, n=4)
    path("water", [(0.02, -0.45, 1.15), (0.02, -0.85, 0.95), (0.02, -1.1, 0.5), (0.02, -1.15, 0.03)], 0.07, 0.12, n=6)
    cone("water", (0.02, -1.2, 0.03), 0.42, 0.36, 0.05, n=9)


@events
def dam_scaffold():
    """What a Side mends a crack from: 1.3 by 0.8 and 2.2 high, in its colour."""
    for x in (-0.55, 0.55):
        for y in (-0.3, 0.3):
            limb("woodlight", (x, y, 0), (x, y, 2.1), 0.04, n=5)
        limb("wood", (x, -0.3, 0.2), (-x, -0.3, 1.1), 0.028, n=4)
    for z in (1.05, 1.95):
        box("plank", (0, 0, z), (1.3, 0.75, 0.06))
    limb("woodlight", (0.35, -0.6, 0), (0.35, -0.3, 1.1), 0.03, n=4)
    limb("woodlight", (0.6, -0.6, 0), (0.6, -0.3, 1.1), 0.03, n=4)
    for i in range(4):
        limb("wood", (0.35, -0.54 + 0.06 * i, 0.22 + 0.22 * i), (0.6, -0.54 + 0.06 * i, 0.22 + 0.22 * i), 0.02, n=4)
    for x in (-0.3, 0.0):
        box("stonelight", (x, 0.05, 1.15), (0.26, 0.3, 0.18))
    sheet("side_color", (-0.5, -0.36, 1.9), (0.1, -0.36, 1.9), (0.1, -0.38, 1.35), (-0.2, -0.38, 1.5), (-0.5, -0.38, 1.35))


@events
def dam_broken():
    """What the flood leaves of it, instead of the dam."""
    _dam_stones(-9, -1.6)
    _dam_stones(1.8, 9)
    _dam_stones(-1.6, 1.8, 2)
    rnd = random.Random(3)
    for s in (-1, 1):
        box("rock", (3.75 * s, 0.55, 1.2), (0.7, 1.7, 2.4), top=0.8)
    for _ in range(9):
        box("stone", (rnd.uniform(-1.6, 1.6), rnd.uniform(-1.4, -0.5), 0.14), (0.42, 0.4, 0.32), rot=(rnd.random(), rnd.random(), rnd.random()))


@events
def flood_mud():
    """What it leaves on the ground: one cell, flat. Turn it by quarters."""
    surface("mud", [(-0.5, -0.5, 0.012), (0.5, -0.5, 0.012), (0.5, 0.5, 0.012), (-0.5, 0.5, 0.012)], [(0, 1, 2, 3)])
    ball("dirt", (0.2, 0.15, 0.01), (0.25, 0.14, 0.035), rot=(0, 0, 0.5))
    limb("wood", (-0.35, -0.2, 0.03), (0.0, -0.32, 0.03), 0.025, n=4)


# --- Two Keys ----------------------------------------------------------------------


def _is_door(m, middle):
    return math.hypot(middle.x, middle.z - 1.6) < 1.3 and middle.y < 0.32 and m in ("steel", "brass")


@events
def vault():
    """The rock with the frame of the vault, on 5 by 3. Its door is apart, and turns about its left edge."""
    with at(s=K), without(P, "patch", "guy"):
        picture(P["two_keys"], lambda m, middle: None if _is_door(m, middle) or m == "white" or abs(middle.x) > 2.1 and middle.y < 0.2 else (0, -1.1, 0))
        limb("black", (0, -0.79, 1.6), (0, -0.82, 1.6), 1.15, n=14)


@events
@pinned(0.8)
def vault_door():
    """The door with its wheel, about its middle: 1.5 across."""
    with at(s=K), without(P, "patch", "guy"):
        picture(P["two_keys"], lambda m, middle: (0, -0.15, -1.6) if _is_door(m, middle) else None)


@events
def key_post():
    """One of two posts, on 1 by 1. Its key is apart; the two levers beside it are Share and Grab."""
    box("stonedark", (0, 0, 0.36), (0.46, 0.46, 0.72), top=0.8)
    cone("brass", (0, 0, 0.75), 0.17, 0.17, 0.08, n=8)
    box("stonedark", (0.36, 0, 0.2), (0.24, 0.42, 0.4))
    for y, m in ((-0.1, "leafdark"), (0.1, "red")):
        limb("iron", (0.36, y, 0.4), (0.36, y, 0.65), 0.025, n=5)
        ball(m, (0.36, y, 0.68), 0.06)


@events
@pinned(0.0)
def vault_key():
    """Its key: it turns about the origin. In the colour of the Side that stands there."""
    limb("steel", (0, 0, 0), (0, 0, 0.32), 0.032, n=6)
    ring("side_color", (0, 0, 0.44), 0.12, 0.035, (PI / 2, 0, 0), 9)


# --- The Road Eater: what is not the worm ------------------------------------------


@events
def war_drum():
    """One of three, on 2 by 2 and 1.6 high: four Units beat it for a minute. Its cloth shows who holds it."""
    for i in range(4):
        a = PI / 4 + i * PI / 2
        limb("wood", (0.85 * math.cos(a), 0.85 * math.sin(a), 0), (0.45 * math.cos(a), 0.45 * math.sin(a), 0.75), 0.07, n=5)
    cone("red", (0, 0, 0.98), 0.55, 0.72, 0.85, n=12)
    cone("hidelight", (0, 0, 1.43), 0.75, 0.72, 0.08, n=12)
    for z, r in ((0.62, 0.6), (1.32, 0.74)):
        ring("brass", (0, 0, z), r, 0.035, n=12)
    for i in range(6):
        a = i * PI / 3
        limb("cloth", (0.6 * math.cos(a), 0.6 * math.sin(a), 0.65), (0.75 * math.cos(a + 0.3), 0.75 * math.sin(a + 0.3), 1.3), 0.018, n=4)
    for s in (-1, 1):
        limb("woodlight", (0.1 * s, 0.35 * s, 1.5), (0.35 * s, -0.25 * s, 1.52), 0.03, n=5)
        ball("cloth", (0.35 * s, -0.25 * s, 1.53), 0.07)
    sheet("side_color", (-0.25, -0.74, 1.3), (0.25, -0.74, 1.3), (0.22, -0.72, 0.75), (0, -0.7, 0.62), (-0.22, -0.72, 0.75))


@events
def eater_hole():
    """Where it came up, on 4 by 4. Full of Ore when it left for good."""
    rnd = random.Random(5)
    cone("black", (0, 0, 0.02), 1.15, 1.05, 0.04, n=12)
    for i in range(12):
        a = i * PI / 6
        ball("dirt", (1.35 * math.cos(a), 1.3 * math.sin(a), 0.08), (0.42, 0.36, rnd.uniform(0.2, 0.38)), rot=(0, 0, a), sub=1)
    for i in range(5):
        a = i * 1.3
        box("paving", (1.75 * math.cos(a), 1.7 * math.sin(a), 0.07), (0.42, 0.36, 0.1), rot=(0.2, 0.25, a))


@events
def eater_ore():
    """The Ore in the last hole."""
    for i in range(9):
        a, r = i * 2.4, 0.28 * math.sqrt(i)
        ball("rust" if i % 3 else "stonedark", (r * math.cos(a), r * math.sin(a), 0.12 + 0.2 * (i < 4)), (0.3, 0.26, 0.25), rot=(i, 0, a), sub=1)


@events
def road_crack():
    """The line of cracks that is its Rumour: one cell, along Y."""
    path("black", [(0.05, -0.5, 0.0), (-0.12, -0.25, 0.0), (0.1, 0.02, 0.0), (-0.08, 0.25, 0.0), (0.05, 0.5, 0.0)], 0.045, n=4)
    path("black", [(0.1, 0.02, 0.0), (0.33, 0.12, 0.0)], 0.035, 0.01, n=4)
    path("black", [(-0.12, -0.25, 0.0), (-0.34, -0.32, 0.0)], 0.03, 0.01, n=4)
    for x, y in ((0.2, -0.3), (-0.25, 0.1), (0.22, 0.35)):
        box("dirt", (x, y, 0.03), (0.16, 0.12, 0.06), rot=(0.1, 0.2, x * 9))


# --- The Singing Seam --------------------------------------------------------------


@events
def seam_base():
    """The rock that came up, on 4 by 3. The Crystal stands on it."""
    rnd = random.Random(14)
    for i in range(9):
        t = i / 8
        ball("rockdark" if i % 2 else "rock", (-1.6 + 3.2 * t, 0.5 * math.sin(t * 5) - 0.1, 0.12), (0.55, rnd.uniform(0.5, 0.75), rnd.uniform(0.22, 0.4)), rot=(0, 0.1, rnd.random()), sub=1)
    for i in range(7):
        a = i * 0.9
        ball("rock", (1.8 * math.cos(a), 1.2 * math.sin(a), 0.05), rnd.uniform(0.1, 0.2), sub=1)


@events
def seam_crystal():
    """One of eight clusters, five pieces each: hide them as they are taken. Its Lamp is its hum, brighter with each blow."""
    for x, y, r, h, a, b in ((0, 0, 0.13, 0.85, 0, 0.05), (0.17, 0.05, 0.1, 0.6, 0.1, 0.35), (-0.16, 0.04, 0.1, 0.65, 0.1, -0.3), (0.03, -0.16, 0.09, 0.5, 0.4, 0), (-0.02, 0.17, 0.08, 0.45, -0.4, 0.1)):
        with at(x, y, 0, tilt=(a, b)), dyed(glow_blue="lamp_blue"):
            cone("glow_blue", (0, 0, h * 0.35), r * 0.8, r, h * 0.7, n=5)
            cone("glow_blue", (0, 0, h * 0.85), r, 0, h * 0.3, n=5)


@events
def seam_crack():
    """A crack that glows, on the rock: one more with each few pieces."""
    path("glow_violet", [(-0.5, -0.1, 0.0), (-0.2, 0.08, 0.04), (0.05, -0.06, 0.05), (0.3, 0.1, 0.03), (0.55, 0.0, 0.0)], 0.035, 0.015, n=4)
    path("glow_violet", [(0.05, -0.06, 0.05), (0.15, -0.35, 0.0)], 0.03, 0.01, n=4)


@events
def seam_dust():
    """All that is left when it shattered."""
    for i in range(9):
        a, r = i * 2.4, 0.5 * math.sqrt(i)
        ball("cream" if i % 2 else "crystal", (r * math.cos(a) * 1.1, r * math.sin(a) * 0.7, 0.2), (0.38, 0.3, 0.12), rot=(0, 0, a), sub=1)
    for i in range(6):
        cone("crystal", (0.9 * math.cos(i * 1.1), 0.6 * math.sin(i * 1.1), 0.32), 0.06, 0, 0.2, rot=(i, 0.7, 0), n=4)
