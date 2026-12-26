"""What stands on the ground of the Short Economy events. See roster_events.py."""

import math
import random

from build_models import PI, box, cone, disc, limb, path, prism
from events_parts import NOBODY, K, P, events
from pictures import at, ball, dyed, picture, pinned, ring, surface, without

# --- The Surveyor's Stakes ---------------------------------------------------------


@events
def claim_stake():
    """A planted stake with its number. Its flag is in the colour of whoever holds it."""
    limb("woodlight", (0, 0, 0), (0, 0, 1.45), 0.035, n=5)
    surface("side_color", [(0.02, 0, 1.42), (0.02, 0, 1.08), (0.5, 0.05, 1.16), (0.46, 0.05, 1.36)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    box("paper", (0, -0.05, 0.75), (0.26, 0.03, 0.2))
    for i in range(5):
        a = i * 2 * PI / 5
        ball("stone", (0.14 * math.cos(a), 0.14 * math.sin(a), 0.03), (0.08, 0.08, 0.06))


# --- The Locked Crate --------------------------------------------------------------


def _hanging(m, middle):
    return abs(middle.x) < 1.2 and 0.9 < middle.z < 3.95 and abs(middle.y - 0.3) < 1.1 or m == "brass" and middle.x < -0.9 and middle.z > 1


@events
def crate_gallows():
    """The crane it hangs on and the scale below, on 3 by 2. The crate is apart."""
    def by(m, middle):
        guys = math.hypot(middle.x - 1.75, middle.y + 1.5) < 0.8
        pipe = m == "brass" and -0.8 < middle.x < 0 and middle.y < -0.4
        return None if pipe or _hanging(m, middle) and middle.x < 0.85 or guys and m not in ("bark",) else (0, -0.2, 0)

    with at(s=K), without(P, *NOBODY):
        picture(P["locked_crate"], by)


@events
@pinned(1.9)
def crate_sealed():
    """The crate on its chain, which hangs from the origin. Swing it about that."""
    def by(m, middle):
        return (0, -0.3, -4.1) if _hanging(m, middle) and not (middle.x > 0.85 and m in ("brass", "paper", "red", "wood")) else None

    with at(s=K), without(P, *NOBODY):
        picture(P["locked_crate"], by)


@events
def crate_opened():
    """The same on the ground, its lid beside it: put a parcel of what was in it on top."""
    box("wood", (0, 0, 0.42), (1.08, 0.93, 0.84))
    box("black", (0, 0, 0.85), (0.92, 0.77, 0.02))
    for z in (0.08, 0.76):
        box("iron", (0, 0, z), (1.13, 0.98, 0.08))
    with at(0.86, -0.05, 0.42, tilt=(0, 1.15)):
        box("wood", (0, 0, 0), (0.98, 0.93, 0.08))
        for x in (-0.3, 0.3):
            box("iron", (x, 0, 0.0), (0.08, 0.97, 0.11))


# --- The Tender, and every table of an official ------------------------------------


@events
def tender_table():
    """A folding table with papers, and a board for the lowest offer. 2 by 1."""
    for x in (-0.55, 0.3):
        limb("bark", (x, -0.26, 0), (x, 0.26, 0.55), 0.025, n=4)
        limb("bark", (x, 0.26, 0), (x, -0.26, 0.55), 0.025, n=4)
    box("woodlight", (-0.12, 0, 0.57), (1.15, 0.6, 0.05))
    for x, y, r in ((-0.45, -0.08, 0.2), (-0.2, 0.06, -0.15), (0.05, -0.05, 0.05)):
        box("paper", (x, y, 0.605), (0.2, 0.28, 0.015), rot=(0, 0, r))
    box("rival", (0.3, 0.1, 0.63), (0.2, 0.26, 0.07), rot=(0, 0, 0.2))
    cone("brass", (0.24, -0.16, 0.64), 0.06, 0.03, 0.08, n=7)
    for x in (0.62, 0.96):
        limb("bark", (x, 0.12, 0), (x, 0.12, 1.45), 0.03, n=4)
    box("dark", (0.79, 0.1, 1.12), (0.52, 0.05, 0.56))
    box("paper", (0.79, 0.07, 1.12), (0.42, 0.02, 0.46))
    for z, w in ((1.26, 0.3), (1.14, 0.22), (1.02, 0.26)):
        box("dark", (0.79 - (0.3 - w) / 2, 0.055, z), (w, 0.02, 0.04))


# --- Half a Bridge, and the Unfinished Bridge of a Glade ---------------------------
# It lies on a Ramp of 5 by 4 cells: its foot at y = -2 on the ground, its head at y = 2, 2 m higher.

RISE = 0.5
TILT = math.atan(RISE)


def _height(y):
    return (y + 2) * RISE


def _deck(y1, y2):
    rnd = random.Random(int(y1 * 10))
    n = round((y2 - y1) / 0.25)
    for i in range(n):
        y = y1 + 0.125 + i * 0.25
        box(("plank", "deck", "plank")[i % 3], (rnd.uniform(-0.03, 0.03), y, _height(y) + 0.1), (3.0, 0.26, 0.06), rot=(TILT, 0, rnd.uniform(-0.012, 0.012)))
    for x in (-1.3, 0, 1.3):
        limb("timberdark", (x, y1, _height(y1) + 0.03), (x, y2, _height(y2) + 0.03), 0.07, n=4)
    for x in (-1.45, 1.45):
        steps = [y1 + 0.15 + (y2 - y1 - 0.3) * i / 2 for i in range(3)]
        for y in steps:
            limb("timberdark", (x, y, _height(y)), (x, y, _height(y) + 0.75), 0.045, n=5)
        path("cloth", [p for y in steps for p in ((x, y, _height(y) + 0.7), (x, y + 0.3, _height(y + 0.3) + 0.6))][:5], 0.02, n=4)


def _pier(y):
    h = _height(y)
    for x in (-1.15, 1.15):
        box("stonedark", (x, y, 0.12), (0.62, 0.62, 0.24))
        box("stone", (x, y, 0.24 + (h - 0.3) / 2), (0.46, 0.46, max(0.1, h - 0.24)), top=0.92)
        box("stonelight", (x, y, h - 0.03), (0.54, 0.54, 0.1), rot=(TILT, 0, 0))


@events
def bridge_half():
    """What is there from the start: the lower half of its deck, and the piers of the rest."""
    _deck(-2, -0.25)
    _pier(-0.4)
    _pier(1.3)
    # Where the builders stopped
    for x in (-0.9, 0.35):
        limb("timberdark", (x, -0.3, _height(-0.3) + 0.03), (x, 0.35, _height(0.35) + 0.03), 0.06, n=4)


@events
@pinned(0.0)
def bridge_rest():
    """The upper half. With it the bridge is open."""
    _deck(-0.25, 2)


@events
def bridge_blocks():
    """The cut blocks and beams that wait beside it, 2 by 1. Gone when it is finished, or sold."""
    rnd = random.Random(4)
    for i, (x, y, z) in enumerate(((-0.62, -0.18, 0), (-0.62, 0.22, 0), (-0.14, -0.18, 0), (-0.14, 0.22, 0), (-0.4, 0, 0.26), (-0.62, 0.2, 0.26))):
        box(("stonelight", "stone")[i % 2], (x, y, z + 0.13), (0.45, 0.36, 0.25), rot=(0, 0, rnd.uniform(-0.05, 0.05)))
    for i in range(5):
        limb("plank" if i % 2 else "timberdark", (0.32 + 0.15 * (i % 3) + 0.07 * (i // 3), -0.45, 0.07 + 0.13 * (i // 3)), (0.32 + 0.15 * (i % 3) + 0.07 * (i // 3), 0.45, 0.07 + 0.13 * (i // 3)), 0.07, n=5)


@events
def bridge_gate():
    """Two posts and a hut for whoever takes the toll, at the foot. The bar is apart."""
    for x in (-1.62, 1.62):
        box("stonedark", (x, 0, 0.1), (0.36, 0.36, 0.2))
        limb("timberdark", (x, 0, 0.1), (x, 0, 2.0), 0.09, n=6)
    limb("timberdark", (-1.85, 0, 1.98), (1.85, 0, 1.98), 0.08, n=5)
    box("side_color", (0, -0.09, 1.72), (0.8, 0.03, 0.42), top=1)
    box("plank", (0, -0.05, 1.96), (0.95, 0.05, 0.1))
    box("dark", (-1.62, -0.16, 1.45), (0.1, 0.14, 0.05))
    box("glow_amber", (-1.62, -0.2, 1.32), (0.11, 0.11, 0.2))
    box("plank", (2.05, 0.1, 0.55), (0.5, 0.7, 1.1))
    box("awning", (2.05, 0.05, 1.15), (0.66, 0.95, 0.09), rot=(0.12, 0, 0))
    box("black", (2.05, -0.26, 0.72), (0.34, 0.03, 0.4))


@events
def bridge_bar():
    """The bar: it turns about the origin, 3.1 long to +X."""
    for i in range(6):
        limb("rival" if i % 2 else "sheetwhite", (i * 0.52, 0, 0.06), ((i + 1) * 0.52, 0, 0.06), 0.05, n=5)
    box("iron", (-0.16, 0, 0.06), (0.3, 0.16, 0.16))


@events
def paid_board():
    """Who gave how much, 1.5 wide: up to four bars go before it, one per Side."""
    for x in (-0.68, 0.68):
        limb("bark", (x, 0, 0), (x, 0, 1.6), 0.045, n=5)
    box("timberdark", (0, 0, 1.08), (1.3, 0.06, 0.94))
    box("paper", (0, -0.035, 1.08), (1.2, 0.02, 0.84))
    prism("plank", (0, 0, 1.6), 0.3, 1.6, 0.14, PI / 2)
    for i in range(1, 4):
        box("cloth", (0, -0.047, 1.5 - i * 0.21), (1.16, 0.01, 0.015))


@events
def paid_bar():
    """A bar of the board, 1.12 long to +X from the origin when all is paid: scale it along X."""
    box("side_color", (0.56, 0, 0.065), (1.12, 0.04, 0.13))


# --- The Pact of Silence -----------------------------------------------------------


def _bell(m, middle):
    return math.hypot(middle.x, middle.y) < 0.25 and 1.5 < middle.z < 3.2 and m in ("brass", "gold", "iron")


@events
def pact_frame():
    """The frame, on 3 by 2. The bell is apart, and each Side has a post."""
    with at(s=K), without(P, *NOBODY):
        picture(P["pact_bell"], lambda m, middle: None if _bell(m, middle) or middle.y < -0.9 or m == "cloth" or middle.z > 3.6 else (0, 0, 0))


@events
@pinned(1.1)
def pact_bell():
    """Hangs from the origin. Swing it when somebody sells."""
    with at(s=K), without(P, *NOBODY), dyed(gold="brass"):
        picture(P["pact_bell"], lambda m, middle: (0, 0, -3.15) if _bell(m, middle) else None)


@events
def pact_post():
    """One Side's post with a small bell of its own."""
    limb("bark", (0, 0, 0), (0, 0, 0.98), 0.065, 0.055, n=7)
    for z in (0.58, 0.76):
        ring("side_color", (0, 0, z), 0.075, 0.035, n=8)
    box("side_color", (0, 0, 1.01), (0.2, 0.2, 0.07))
    limb("bark", (0, 0, 0.9), (0, -0.28, 0.9), 0.028, n=4)
    cone("brass", (0, -0.26, 0.79), 0.095, 0.05, 0.13, n=8)


@events
def pact_rope():
    """A rope, 1 m long to +X from the origin: stretch it from a post to the bell. Let it hang when it was pulled."""
    path("cloth", [(0, 0, 0.12), (0.3, 0, 0.05), (0.65, 0, 0.03), (1, 0, 0.1)], 0.018, n=4)


# --- The Exhibition ----------------------------------------------------------------


@events
def exhibition_stage():
    """A stage with a canopy, 5 by 2: four places for the tables, and the judges' bench in the middle."""
    box("plank", (0, 0.1, 0.09), (4.8, 1.7, 0.18))
    box("timberdark", (0, -0.76, 0.08), (4.9, 0.06, 0.2))
    for x in (-2.3, 2.3):
        limb("timberdark", (x, 0.85, 0), (x, 0.85, 2.15), 0.07, n=6)
        limb("timberdark", (x, 0.1, 0), (x, 0.1, 1.8), 0.05, n=5)
    surface("awning", [(-2.4, 0.9, 0.2), (2.4, 0.9, 0.2), (2.4, 0.9, 1.0), (-2.4, 0.9, 1.0)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    for i in range(8):
        x = -2.1 + i * 0.6
        box("cream" if i % 2 else "awning", (x, 0.47, 1.98), (0.6, 0.95, 0.05), rot=(0.38, 0, 0))
        box("cream" if i % 2 else "awning", (x, 0.03, 1.72), (0.6, 0.03, 0.2))
    # The bench: three chairs behind a red cloth
    box("rival", (0, 0.3, 0.44), (1.5, 0.34, 0.52))
    box("cream", (0, 0.3, 0.72), (1.6, 0.42, 0.05))
    for x in (-0.5, 0, 0.5):
        box("woodlight", (x, 0.74, 0.62), (0.34, 0.06, 0.9), top=0.7)
    ring("brass", (0, 0.85, 1.55), 0.2, 0.05, rot=(PI / 2, 0, 0), n=10)
    cone("glow_amber", (0, 0.85, 1.55), 0.15, 0.15, 0.04, rot=(PI / 2, 0, 0), n=8)


@events
def exhibition_table():
    """A small table for one crate, 0.8 square."""
    for x in (-0.3, 0.3):
        for y in (-0.3, 0.3):
            limb("bark", (x, y, 0), (x, y, 0.45), 0.03, n=4)
    box("woodlight", (0, 0, 0.47), (0.76, 0.76, 0.05))
    box("side_color", (0, -0.39, 0.37), (0.5, 0.02, 0.24))


@events
def exhibition_cloth():
    """The white cloth over what a Side brought, with its edge in the Side's colour. It goes on the table."""
    box("sheetwhite", (0, 0, 0.22), (0.62, 0.62, 0.44), top=0.68)
    box("side_color", (0, 0, 0.025), (0.66, 0.66, 0.05))
    ball("sheetwhite", (0, 0, 0.44), (0.17, 0.17, 0.06))


@events
def medal():
    """Over the HQ or the table of whoever won it."""
    cone("brass", (0, 0, 0.17), 0.17, 0.17, 0.05, rot=(PI / 2, 0, 0), n=10)
    cone("goods", (0, -0.03, 0.17), 0.11, 0.11, 0.03, rot=(PI / 2, 0, 0), n=10)
    for s in (-1, 1):
        box("rival", (0.05 * s, 0.02, 0.42), (0.09, 0.02, 0.28), rot=(0, 0.25 * s, 0))


# --- The Burning Warehouse ---------------------------------------------------------


@events
def warehouse():
    """6 by 5, open in front, its roof so thin that the rows of crates are seen from above."""
    box("stonedark", (0, 0, 0.05), (5.9, 4.9, 0.1))
    for i in range(6):
        y = -2.05 + i * 0.82
        for x in (-2.8, 2.8):
            limb("bark", (x, y, 0.1), (x, y, 1.75), 0.08, n=4)
            limb("bark", (x, y, 1.72), (0, y, 2.65), 0.06, n=4)
    for x in (-2.87, 2.87):
        for z in (0.35, 0.75, 1.15, 1.55):
            box("wood" if z != 0.75 else "plank", (x, 0.1, z), (0.06, 4.6, 0.34))
    for i in range(5):
        box("wood" if i % 2 else "plank", (0, 2.3, 0.35 + i * 0.4), (5.6 - max(0, i - 3) * 1.6, 0.07, 0.36))
    limb("bark", (0, -2.3, 2.66), (0, 2.4, 2.66), 0.07, n=4)
    slope = math.atan2(0.93, 2.8)
    for s in (-1, 1):
        for along, width in ((0.35, 0.5), (2.65, 0.45)):
            box("plank", (s * (2.8 - along * math.cos(slope)), 0.1, 1.8 + along * math.sin(slope)), (width, 4.7, 0.05), rot=(0, s * slope, 0))
    box("cream", (0, -2.2, 2.28), (1.4, 0.05, 0.4))
    box("rival", (0, -2.24, 2.28), (1.1, 0.03, 0.14))


@events
def warehouse_burnt():
    """What is left of it."""
    rnd = random.Random(3)
    box("char", (0, 0, 0.05), (5.9, 4.9, 0.1))
    for i in range(6):
        y = -2.05 + i * 0.82
        for x in (-2.8, 2.8):
            h = rnd.uniform(0.4, 1.7)
            limb("char", (x, y, 0.1), (x + rnd.uniform(-0.1, 0.1), y, h), 0.08, 0.05, n=4)
    for _ in range(9):
        x, y, a = rnd.uniform(-2, 2), rnd.uniform(-1.7, 1.7), rnd.uniform(0, 3)
        d = rnd.uniform(0.5, 1.2)
        limb("char", (x - d * math.cos(a), y - d * math.sin(a) * 0.7, 0.12), (x + d * math.cos(a), y + d * math.sin(a) * 0.7, rnd.uniform(0.15, 0.5)), 0.07, 0.04, n=4)
    for _ in range(8):
        ball("ash", (rnd.uniform(-2.3, 2.3), rnd.uniform(-1.9, 1.9), 0.1), (rnd.uniform(0.2, 0.5), rnd.uniform(0.2, 0.4), rnd.uniform(0.08, 0.2)))
    for x in (-1.1, 1.4):
        box("glow_red", (x, 0.4 * x, 0.13), (0.3, 0.2, 0.05), rot=(0, 0, x))


@events
def warehouse_crate():
    """One of the sixty, 0.44 wide. Its lid is in the colour of the Good."""
    box("plank", (0, 0, 0.2), (0.42, 0.42, 0.4))
    for z in (0.05, 0.36):
        box("timberdark", (0, 0, z), (0.45, 0.45, 0.06))
    box("goods", (0, 0, 0.4), (0.36, 0.36, 0.03))


@events
def fire():
    """Flames, 1 m high, for the Warehouse and for whatever else burns. Set several, and flicker their scale."""
    for x, y, r, h, m in ((0, 0.05, 0.27, 1.0, "glow_red"), (0.26, 0.0, 0.17, 0.6, "glow_red"), (-0.25, 0.08, 0.18, 0.68, "glow_red"), (0.05, -0.16, 0.15, 0.55, "glow_amber"), (-0.12, -0.12, 0.11, 0.36, "glow_amber")):
        cone(m, (x, y, h * 0.2), r * 0.72, r, h * 0.4, rot=(0, 0, x * 9), n=5)
        cone(m, (x, y, h * 0.7), r, 0, h * 0.6, rot=(0, 0, x * 9), n=5)


@events
def well():
    """A well with a bucket, on 2 by 2."""
    with at(s=K, y=0), without(P, *NOBODY, "crate", "barrel", "sheet", "flames", "win"):
        picture(P["burning_warehouse"], lambda m, middle: (-5.1, 2.7, -0.42) if math.hypot(middle.x - 5.1, middle.y + 2.7) < 1.1 else None)
    cone("iron", (0.62, -0.2, 0.13), 0.09, 0.13, 0.24, n=8)
    disc("water", (0.62, -0.2, 0.23), 0.11, 0.02, 8)
