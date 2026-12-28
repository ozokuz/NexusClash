"""Draws the flat UI icons (goods, Unit cap, pause/play, arrow) into PNGs in
src/NexusClash.Game/Game/Ui/Kit/Icons/.

Ported 1:1 from Unity's Assets/NexusClash/Editor/UiIconBuilder.cs.
Shapes follow the HUD prototype's 20x20 SVG icons.
"""

from __future__ import annotations

import math
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from godot_env import GAME_PROJECT
from good_icons import GOOD_SHAPES
from icon_shapes import (
    COLOR_AMMO,
    COLOR_BEAK,
    COLOR_BEE_DARK,
    COLOR_BLOOD,
    COLOR_BONE,
    COLOR_CROW,
    COLOR_CRYSTAL,
    COLOR_EMBER,
    COLOR_GLORY,
    COLOR_GOBLIN,
    COLOR_HANDLE,
    COLOR_HONEY,
    COLOR_KOBOLD,
    COLOR_MANA,
    COLOR_METAL,
    COLOR_ORC,
    COLOR_ORE,
    COLOR_SACK,
    COLOR_SCRAP,
    COLOR_SHINIES,
    COLOR_SKIN,
    COLOR_STEEL,
    COLOR_STRAW,
    COLOR_UNIT,
    COLOR_WHITE,
    COLOR_WING,
    COLOR_WOOD,
    Color,
    Ellipse,
    Poly,
    RoundRect,
    Shape,
    add_cubic,
    hex_color,
    polygon,
)
from PIL import Image

SIZE = 64
SAMPLES = 5
ICON_DIR = Path(__file__).resolve().parent.parent / GAME_PROJECT / "Game" / "Ui" / "Kit" / "Icons"


def add_round(shapes: list[Shape], x: float, color: Color) -> None:
    o = 0.0 if x < 10.0 else 1.0
    points: list[tuple[float, float]] = [(x, 18.0), (x, 9.5 + o)]
    add_cubic(points, (x, 9.5 + o), (x, 6.0 + o), (x + 1.5, 3.5 + o), (x + 3.0, 2.5 + o))
    add_cubic(
        points, (x + 3.0, 2.5 + o), (x + 4.5, 3.5 + o), (x + 6.0, 6.0 + o), (x + 6.0, 9.5 + o)
    )
    points.append((x + 6.0, 18.0))
    shapes.append(Poly(points=tuple(points), color=color))
    shapes.append(RoundRect(x, 15.0, 6.0, 3.0, 0.0, hex_color("#a3843a")))


def add_goblin_head(s: list[Shape], x: float, y: float) -> None:
    """A goblin's head with its long ears and amber eyes, centred on (x, y)."""
    s.append(polygon(COLOR_GOBLIN, x - 2.4, y - 1.6, x - 7.0, y - 3.6, x - 2.4, y + 1.4))
    s.append(polygon(COLOR_GOBLIN, x + 2.4, y - 1.6, x + 7.0, y - 3.6, x + 2.4, y + 1.4))
    s.append(Ellipse(x, y, 3.6, 3.3, COLOR_GOBLIN))
    s.append(Ellipse(x - 1.4, y - 0.3, 0.8, 0.8, hex_color("#ffd27a")))
    s.append(Ellipse(x + 1.4, y - 0.3, 0.8, 0.8, hex_color("#ffd27a")))


def add_orc_head(s: list[Shape], x: float, y: float, elite: bool = False) -> None:
    """An orc's head with its tusks, centred on (x, y); an elite wears a horned helmet."""
    s.append(polygon(COLOR_ORC, x - 3.0, y - 1.4, x - 5.6, y - 2.2, x - 3.0, y + 1.0))
    s.append(polygon(COLOR_ORC, x + 3.0, y - 1.4, x + 5.6, y - 2.2, x + 3.0, y + 1.0))
    s.append(RoundRect(x - 3.6, y - 3.4, 7.2, 6.8, 2.6, COLOR_ORC))
    s.append(Ellipse(x - 1.5, y - 0.6, 0.7, 0.7, hex_color("#2a1d16")))
    s.append(Ellipse(x + 1.5, y - 0.6, 0.7, 0.7, hex_color("#2a1d16")))
    s.append(polygon(COLOR_BONE, x - 2.6, y + 2.8, x - 2.2, y + 0.4, x - 1.2, y + 2.8))
    s.append(polygon(COLOR_BONE, x + 2.6, y + 2.8, x + 2.2, y + 0.4, x + 1.2, y + 2.8))
    if elite:
        s.append(polygon(COLOR_BONE, x - 3.2, y - 2.0, x - 6.2, y - 6.4, x - 1.6, y - 3.8))
        s.append(polygon(COLOR_BONE, x + 3.2, y - 2.0, x + 6.2, y - 6.4, x + 1.6, y - 3.8))
        s.append(RoundRect(x - 3.9, y - 4.4, 7.8, 3.2, 1.6, COLOR_METAL))
        s.append(RoundRect(x - 3.9, y - 2.0, 7.8, 0.9, 0.3, COLOR_GLORY))


def add_star(s: list[Shape], x: float, y: float, radius: float, color: Color) -> None:
    points: list[tuple[float, float]] = []
    for i in range(10):
        reach = radius if i % 2 == 0 else radius * 0.45
        angle = math.pi * (i / 5.0 - 0.5)
        points.append((x + reach * math.cos(angle), y + reach * math.sin(angle)))
    s.append(Poly(points=tuple(points), color=color))


def orc_unit_shapes(name: str) -> list[Shape]:
    """The Gorrakai's Units, told apart by an axe, a broad blade or a drum."""
    s: list[Shape] = []
    elite = name.startswith("elite_")
    s.append(polygon(COLOR_UNIT, 8.0, 7.0, 14.6, 18.5, 1.4, 18.5))
    add_orc_head(s, 8.0, 8.2, elite)
    if name.endswith("worker"):
        s.append(RoundRect(15.6, 4.6, 1.7, 14.0, 0.6, COLOR_HANDLE))
        s.append(polygon(COLOR_METAL, 12.4, 3.6, 17.4, 5.0, 17.4, 8.2, 12.4, 10.0))
    elif name.endswith("cleaver"):
        s.append(polygon(COLOR_STEEL, 14.0, 1.2, 19.4, 1.8, 19.0, 11.4, 14.8, 11.4))
        s.append(polygon(hex_color("#9fb2c6"), 14.0, 1.2, 15.6, 1.4, 16.2, 11.4, 14.8, 11.4))
        s.append(RoundRect(15.8, 11.2, 1.9, 6.4, 0.6, COLOR_HANDLE))
        if elite:
            s.append(RoundRect(14.2, 10.6, 5.2, 1.4, 0.5, COLOR_GLORY))
    else:
        s.append(RoundRect(8.6, 11.0, 10.2, 7.6, 1.0, COLOR_GLORY if elite else COLOR_BLOOD))
        s.append(polygon(COLOR_HANDLE, 8.6, 12.4, 11.2, 18.6, 13.7, 12.4, 16.2, 18.6, 18.8, 12.4))
        s.append(Ellipse(13.7, 11.2, 5.4, 1.9, COLOR_BONE))
        s.append(polygon(COLOR_HANDLE, 12.8, 10.2, 18.0, 3.6, 19.2, 4.6, 14.0, 11.2))
    return s


def crow_unit_shapes(name: str) -> list[Shape]:
    """The Blackquill's Units, told apart by a hammer, a sack or a hooked blade."""
    s: list[Shape] = []
    s.append(polygon(COLOR_UNIT, 7.6, 7.0, 14.2, 18.5, 1.0, 18.5))
    s.append(Ellipse(7.6, 6.4, 4.2, 4.2, COLOR_CROW))
    s.append(polygon(COLOR_CROW, 4.0, 5.0, 2.6, 1.0, 7.0, 2.8))
    s.append(polygon(COLOR_BEAK, 10.8, 4.8, 17.0, 7.4, 10.8, 8.8))
    s.append(Ellipse(8.8, 5.4, 1.1, 1.1, COLOR_STEEL))
    if name == "crow_worker":
        s.append(RoundRect(15.6, 9.0, 1.7, 9.8, 0.6, COLOR_HANDLE))
        s.append(RoundRect(12.8, 8.2, 7.0, 3.6, 0.8, COLOR_METAL))
    elif name == "pilferer":
        s.append(Ellipse(14.0, 14.6, 5.2, 4.4, COLOR_SACK))
        s.append(polygon(COLOR_SACK, 12.4, 11.4, 11.6, 8.8, 16.2, 8.8, 15.4, 11.4))
        s.append(RoundRect(11.9, 10.2, 4.0, 1.3, 0.5, COLOR_BLOOD))
    else:
        blade = (15.4, 13.0, 15.0, 5.4, 11.8, 3.6, 13.0, 1.0, 17.2, 1.6, 19.2, 5.4, 18.0, 13.0)
        s.append(polygon(COLOR_STEEL, *blade))
        s.append(RoundRect(13.6, 12.6, 6.0, 1.5, 0.5, COLOR_BEAK))
        s.append(RoundRect(15.8, 13.8, 1.9, 4.8, 0.6, COLOR_HANDLE))
    return s


def bee_unit_shapes(name: str) -> list[Shape]:
    """The Combhold's Units, told apart by a honey jar, a long sting or a shield."""
    s: list[Shape] = []
    s.append(Ellipse(3.6, 11.0, 3.2, 4.8, COLOR_WING))
    s.append(polygon(COLOR_UNIT, 8.4, 7.0, 14.2, 18.5, 2.6, 18.5))
    s.append(Ellipse(8.4, 6.8, 4.6, 4.4, COLOR_HONEY))
    s.append(RoundRect(4.2, 4.2, 8.4, 1.7, 0.6, COLOR_BEE_DARK))
    s.append(polygon(COLOR_BEE_DARK, 5.8, 3.4, 3.4, 0.6, 4.6, 0.2, 7.2, 3.0))
    s.append(polygon(COLOR_BEE_DARK, 11.0, 3.4, 13.4, 0.6, 12.2, 0.2, 9.6, 3.0))
    s.append(Ellipse(6.6, 7.6, 1.0, 1.3, COLOR_BEE_DARK))
    s.append(Ellipse(10.2, 7.6, 1.0, 1.3, COLOR_BEE_DARK))
    if name == "bee_worker":
        s.append(RoundRect(11.6, 11.0, 7.4, 7.6, 2.0, COLOR_HONEY))
        s.append(RoundRect(11.2, 9.8, 8.2, 2.2, 0.7, COLOR_HANDLE))
    elif name == "stinger":
        s.append(polygon(COLOR_STEEL, 18.8, 1.2, 17.4, 12.6, 14.6, 12.0))
        s.append(RoundRect(13.4, 11.6, 5.4, 1.5, 0.5, COLOR_HONEY))
        s.append(RoundRect(15.0, 12.8, 1.8, 5.6, 0.6, COLOR_HANDLE))
    else:
        shield = (11.0, 10.2, 15.0, 8.0, 19.0, 10.2, 19.0, 15.4, 15.0, 18.8, 11.0, 15.4)
        s.append(polygon(COLOR_METAL, *shield))
        core = (12.8, 11.4, 15.0, 10.2, 17.2, 11.4, 17.2, 14.6, 15.0, 16.4, 12.8, 14.6)
        s.append(polygon(COLOR_HONEY, *core))
    return s


def oath_shapes(name: str) -> list[Shape]:
    """What each Oath of the Gorrakai is about, in few big shapes: they are drawn small."""
    s: list[Shape] = []
    if name == "oath_tear_it_down":
        # A wall with a gap broken into it.
        wall = (2.0, 18.0, 2.0, 6.0, 7.6, 6.0, 9.0, 10.0, 7.4, 12.6, 10.4, 14.6, 9.4, 18.0)
        s.append(polygon(COLOR_BONE, *wall))
        rest = (12.4, 18.0, 13.0, 14.4, 11.0, 12.0, 13.4, 9.0, 18.0, 9.0, 18.0, 18.0)
        s.append(polygon(COLOR_BONE, *rest))
        s.append(polygon(COLOR_BLOOD, 11.0, 7.4, 10.4, 2.4, 13.0, 4.6, 16.4, 1.6, 15.2, 6.4))
    elif name == "oath_first_blood":
        s.append(polygon(COLOR_BLOOD, 10.0, 1.2, 15.2, 10.4, 4.8, 10.4))
        s.append(Ellipse(10.0, 12.6, 5.8, 5.8, COLOR_BLOOD))
        s.append(Ellipse(7.8, 13.4, 1.3, 2.2, hex_color("#e08a78")))
    elif name == "oath_nobody_falls":
        shield = (3.0, 3.4, 10.0, 1.4, 17.0, 3.4, 17.0, 10.0, 10.0, 18.6, 3.0, 10.0)
        s.append(polygon(COLOR_METAL, *shield))
        inner = (5.4, 5.2, 10.0, 3.9, 14.6, 5.2, 14.6, 9.4, 10.0, 15.2, 5.4, 9.4)
        s.append(polygon(COLOR_UNIT, *inner))
    elif name == "oath_hold_the_ground":
        s.append(Ellipse(10.0, 19.0, 9.0, 4.6, COLOR_ORC))
        s.append(RoundRect(6.0, 1.6, 1.6, 14.6, 0.5, COLOR_HANDLE))
        s.append(polygon(COLOR_BLOOD, 7.6, 2.2, 17.4, 2.2, 14.6, 5.8, 17.4, 9.4, 7.6, 9.4))
    elif name == "oath_call_to_arms":
        # A war horn, wide at the right.
        horn = (1.6, 7.4, 3.4, 6.0, 7.0, 10.4, 11.0, 10.4, 17.0, 3.4, 18.8, 13.6)
        s.append(polygon(COLOR_BONE, *horn, 12.4, 16.0, 6.6, 15.0))
        s.append(polygon(COLOR_GLORY, 17.0, 3.4, 18.4, 3.0, 19.8, 14.0, 18.8, 13.6))
        s.append(polygon(COLOR_GLORY, 8.4, 10.4, 10.0, 10.4, 9.8, 15.6, 8.2, 15.3))
    elif name == "oath_raise_the_hall":
        s.append(polygon(COLOR_BLOOD, 10.0, 2.0, 19.0, 10.0, 1.0, 10.0))
        s.append(RoundRect(3.4, 10.0, 13.2, 8.0, 0.4, COLOR_WOOD))
        s.append(RoundRect(8.0, 12.2, 4.0, 5.8, 0.6, hex_color("#3a2a20")))
    else:
        raise ValueError(f"Unknown icon: {name}")
    return s


def add_kobold_head(s: list[Shape], x: float, y: float) -> None:
    """A kobold's head with its long snout and swept horns, looking right, centred on (x, y)."""
    s.append(polygon(COLOR_BONE, x - 2.2, y - 2.2, x - 6.4, y - 6.0, x - 0.6, y - 3.2))
    s.append(polygon(COLOR_BONE, x + 0.4, y - 2.6, x - 2.4, y - 7.2, x + 2.2, y - 2.8))
    s.append(Ellipse(x - 0.4, y, 3.4, 3.3, COLOR_KOBOLD))
    s.append(polygon(COLOR_KOBOLD, x, y - 2.4, x + 6.0, y + 0.2, x + 6.0, y + 2.0, x, y + 3.0))
    s.append(Ellipse(x + 1.0, y - 0.7, 0.9, 0.9, hex_color("#ffd27a")))


def add_flame(s: list[Shape], x: float, y: float, size: float) -> None:
    """A flame with a bright heart that stands on (x, y)."""
    for reach, color in ((size, COLOR_EMBER), (size * 0.55, hex_color("#ffd27a"))):
        tip = (x + reach * 0.15, y - reach * 2.6)
        s.append(polygon(color, x - reach, y - reach, *tip, x + reach, y - reach))
        s.append(Ellipse(x, y - reach, reach, reach, color))


def cinderhoard_shapes(name: str) -> list[Shape]:
    """What only the Cinderhoard have: their Units, their Embers and the Hoard itself."""
    s: list[Shape] = []
    if name == "embers":
        add_flame(s, 10.0, 15.4, 5.2)
        s.append(polygon(hex_color("#4a3a36"), 2.0, 15.0, 6.4, 13.0, 9.6, 18.6, 3.4, 18.6))
        s.append(polygon(hex_color("#5e4a44"), 8.8, 18.6, 11.4, 14.0, 17.4, 14.2, 18.0, 18.6))
        return s
    if name == "hoard":
        # A heap of coins with a gem on top.
        for x, y in ((3.6, 16.8), (10.0, 16.8), (16.4, 16.8), (6.8, 13.6), (13.2, 13.6)):
            s.append(Ellipse(x, y, 3.5, 2.3, hex_color("#8f6a2a")))
            s.append(Ellipse(x, y - 0.8, 3.5, 2.0, COLOR_GLORY))
            s.append(Ellipse(x, y - 0.8, 2.1, 1.1, hex_color("#ffe2a0")))
        s.append(polygon(COLOR_BLOOD, 6.0, 5.2, 8.0, 2.6, 12.0, 2.6, 14.0, 5.2, 10.0, 11.6))
        s.append(polygon(hex_color("#e08a78"), 8.0, 2.6, 12.0, 2.6, 10.0, 5.2))
        return s
    s.append(polygon(COLOR_UNIT, 7.4, 8.0, 13.4, 18.5, 1.4, 18.5))
    add_kobold_head(s, 7.4, 9.0)
    if name == "kobold_worker":
        s.append(RoundRect(15.6, 5.4, 1.7, 13.2, 0.6, COLOR_HANDLE))
        s.append(polygon(COLOR_METAL, 11.6, 7.0, 16.4, 3.0, 20.0, 7.4, 16.4, 5.6))
    elif name == "spearling":
        s.append(RoundRect(16.0, 5.0, 1.4, 14.0, 0.5, COLOR_HANDLE))
        s.append(polygon(COLOR_STEEL, 16.7, 0.6, 18.8, 4.4, 16.7, 7.4, 14.6, 4.4))
    else:
        s.append(RoundRect(15.8, 8.0, 1.5, 11.0, 0.5, COLOR_HANDLE))
        add_flame(s, 16.4, 9.0, 3.0)
    return s


def shapes_for(name: str) -> list[Shape]:
    if name in GOOD_SHAPES:
        return GOOD_SHAPES[name]()
    s: list[Shape] = []
    if name == "wood":
        s.append(RoundRect(2.0, 6.5, 13.0, 8.0, 2.5, COLOR_WOOD))
        s.append(Ellipse(15.0, 10.5, 3.0, 4.0, hex_color("#e9c79c")))
        s.append(Ellipse(15.0, 10.5, 1.3, 1.8, COLOR_WOOD))
    elif name == "ore":
        s.append(
            polygon(COLOR_ORE, 2.5, 14.0, 5.5, 6.5, 11.5, 3.5, 17.5, 8.5, 16.0, 15.5, 8.0, 17.0)
        )
        s.append(polygon(hex_color("#f19c74"), 5.5, 6.5, 11.5, 3.5, 12.0, 9.0, 7.0, 10.5))
        s.append(polygon(hex_color("#9e4a2a"), 12.0, 9.0, 17.5, 8.5, 16.0, 15.5))
    elif name == "crystal":
        s.append(polygon(COLOR_CRYSTAL, 9.0, 1.5, 13.5, 7.5, 9.0, 18.5, 4.5, 7.5))
        s.append(polygon(hex_color("#dcc8ff"), 9.0, 1.5, 13.5, 7.5, 9.0, 9.0))
        s.append(polygon(hex_color("#8a63d6"), 15.0, 6.0, 17.5, 10.5, 15.0, 16.0, 12.5, 10.5))
    elif name == "metal":
        s.append(polygon(COLOR_METAL, 2.0, 15.0, 5.0, 9.0, 17.0, 9.0, 19.0, 15.0))
        s.append(polygon(hex_color("#dbe6f0"), 5.0, 9.0, 7.0, 5.5, 16.0, 5.5, 17.0, 9.0))
        s.append(polygon(hex_color("#6f8296"), 2.0, 15.0, 19.0, 15.0, 18.0, 16.5, 3.0, 16.5))
    elif name == "ammo":
        add_round(s, 4.0, COLOR_AMMO)
        add_round(s, 11.0, COLOR_AMMO)
    elif name == "mana":
        # A drop with a bright spark in it, unlike Crystal's faceted shard.
        s.append(polygon(COLOR_MANA, 10.0, 1.0, 15.2, 9.6, 4.8, 9.6))
        s.append(Ellipse(10.0, 12.4, 5.9, 6.1, COLOR_MANA))
        s.append(polygon(COLOR_WHITE, 10.0, 7.6, 11.3, 11.3, 10.0, 17.0, 8.7, 11.3))
        s.append(polygon(COLOR_WHITE, 5.8, 12.3, 10.0, 11.0, 14.2, 12.3, 10.0, 13.6))
    elif name == "unit":
        # Two figures of no Faction, one behind the other: every Faction counts its Units with it.
        back = hex_color("#2489a0")
        s.append(Ellipse(13.4, 6.0, 2.7, 2.7, back))
        s.append(RoundRect(9.4, 9.6, 8.6, 7.4, 2.8, back))
        s.append(Ellipse(7.6, 6.6, 4.1, 4.1, hex_color("#0d2a33")))
        s.append(RoundRect(1.4, 10.4, 12.4, 8.6, 3.8, hex_color("#0d2a33")))
        s.append(Ellipse(7.6, 6.6, 3.3, 3.3, hex_color("#9cf0f7")))
        s.append(RoundRect(2.2, 11.2, 10.8, 7.0, 3.2, COLOR_UNIT))
    elif name == "worker":
        # A barrel on tracks with a box for a head, and its pick.
        s.append(RoundRect(3.0, 14.4, 3.8, 4.6, 1.4, hex_color("#2c333d")))
        s.append(RoundRect(9.2, 14.4, 3.8, 4.6, 1.4, hex_color("#2c333d")))
        s.append(RoundRect(2.8, 8.6, 10.4, 7.6, 1.6, hex_color("#8496ad")))
        s.append(RoundRect(2.0, 8.0, 12.0, 3.6, 1.4, COLOR_UNIT))
        s.append(RoundRect(5.6, 12.6, 4.8, 0.9, 0.3, hex_color("#3b4656")))
        s.append(RoundRect(5.6, 14.2, 4.8, 0.9, 0.3, hex_color("#3b4656")))
        s.append(RoundRect(3.8, 2.2, 8.4, 6.0, 1.0, COLOR_METAL))
        s.append(RoundRect(6.8, 1.4, 2.4, 2.4, 0.4, COLOR_UNIT))
        s.append(RoundRect(4.8, 4.3, 6.4, 2.4, 0.8, hex_color("#0d2a33")))
        s.append(Ellipse(6.4, 5.5, 0.8, 0.8, hex_color("#f4e3b4")))
        s.append(Ellipse(9.6, 5.5, 0.8, 0.8, hex_color("#f4e3b4")))
        s.append(polygon(hex_color("#d49a35"), 13.4, 9.0, 16.6, 11.0, 16.0, 12.8, 13.0, 11.2))
        s.append(RoundRect(15.9, 4.6, 1.4, 13.0, 0.5, hex_color("#56667d")))
        for tip in (12.2, 20.0):
            s.append(polygon(COLOR_METAL, tip, 7.6, (tip + 16.6) / 2, 3.9, 16.6, 3.0, 16.6, 5.4))
    elif name == "combat_robot":
        # A hull on two bent legs, all of it behind one gun.
        for x in (3.4, 8.6):
            s.append(
                polygon(hex_color("#8496ad"), x, 11.0, x + 2.2, 11.0, x + 0.6, 14.6, x - 1.6, 14.6)
            )
            s.append(
                polygon(hex_color("#8496ad"), x - 1.6, 13.8, x + 0.6, 13.8, x + 2.2, 18.0, x, 18.0)
            )
            s.append(Ellipse(x - 0.5, 14.2, 1.3, 1.3, hex_color("#d49a35")))
            s.append(RoundRect(x - 0.4, 17.2, 4.4, 1.8, 0.5, hex_color("#3b4656")))
        s.append(RoundRect(1.6, 1.6, 1.6, 5.6, 0.4, hex_color("#3b4656")))
        s.append(
            polygon(
                hex_color("#8496ad"), 1.0, 7.0, 3.0, 4.6, 9.6, 4.6, 13.0, 7.4, 11.6, 12.2, 2.6, 12.2
            )
        )
        s.append(polygon(COLOR_UNIT, 1.6, 5.4, 3.4, 3.0, 9.4, 3.0, 12.6, 6.2, 10.0, 6.8, 2.4, 6.8))
        s.append(polygon(COLOR_UNIT, 3.4, 8.2, 7.8, 8.2, 7.0, 10.8, 3.8, 10.8))
        s.append(RoundRect(10.4, 7.0, 7.4, 2.8, 0.4, COLOR_METAL))
        s.append(RoundRect(13.4, 6.7, 1.6, 3.4, 0.3, COLOR_UNIT))
        s.append(RoundRect(16.8, 6.4, 2.8, 4.0, 0.6, hex_color("#3b4656")))
        s.append(Ellipse(9.4, 8.0, 0.9, 0.8, hex_color("#e0502c")))
    elif name == "human_worker":
        # A linen smock under a broad straw hat, and an axe.
        s.append(polygon(hex_color("#c9bb98"), 8.0, 8.0, 13.6, 18.5, 2.4, 18.5))
        s.append(polygon(hex_color("#7a5638"), 6.4, 12.4, 9.6, 12.4, 10.8, 18.5, 5.2, 18.5))
        s.append(polygon(COLOR_UNIT, 8.0, 7.4, 11.8, 12.0, 8.0, 13.6, 4.2, 12.0))
        s.append(Ellipse(8.0, 7.6, 3.1, 3.3, COLOR_SKIN))
        s.append(RoundRect(4.8, 1.2, 6.4, 5.0, 1.6, COLOR_STRAW))
        s.append(RoundRect(4.8, 3.6, 6.4, 1.6, 0.0, COLOR_UNIT))
        s.append(RoundRect(1.4, 5.0, 13.2, 1.8, 0.9, hex_color("#c79a4a")))
        s.append(RoundRect(15.8, 3.0, 1.5, 15.5, 0.6, hex_color("#9c6a40")))
        s.append(polygon(COLOR_METAL, 16.8, 3.6, 19.8, 2.2, 19.8, 9.0, 16.8, 7.2))
    elif name == "guard":
        # A pointed helmet with a crest, a round shield and a sword.
        s.append(RoundRect(16.4, 1.0, 1.8, 11.5, 0.8, hex_color("#dbe6f0")))
        s.append(RoundRect(14.8, 11.6, 5.0, 1.8, 0.8, hex_color("#c08a55")))
        s.append(RoundRect(4.6, 8.6, 10.0, 10.0, 2.5, hex_color("#8496ad")))
        s.append(RoundRect(8.4, 9.0, 3.4, 9.6, 0.4, COLOR_UNIT))
        s.append(Ellipse(9.8, 6.8, 3.3, 3.5, COLOR_SKIN))
        s.append(polygon(COLOR_METAL, 5.8, 6.4, 6.8, 3.6, 9.8, 1.0, 12.8, 3.6, 13.8, 6.4))
        s.append(RoundRect(9.1, 5.6, 1.4, 3.2, 0.3, COLOR_METAL))
        s.append(RoundRect(9.0, 0.2, 1.6, 5.0, 0.7, COLOR_UNIT))
        s.append(Ellipse(5.6, 13.4, 5.2, 5.2, hex_color("#9c6a40")))
        s.append(Ellipse(5.6, 13.4, 4.4, 4.4, COLOR_UNIT))
        s.append(Ellipse(5.6, 13.4, 2.8, 2.8, hex_color("#7a5638")))
        s.append(Ellipse(5.6, 13.4, 1.4, 1.4, COLOR_METAL))
    elif name == "mage":
        # A hood whose point falls to the side, over a mantle, and a crystal in a moon.
        robe = hex_color("#9a94b4")
        s.append(polygon(robe, 8.0, 7.0, 14.4, 18.5, 1.6, 18.5))
        s.append(polygon(COLOR_UNIT, 8.0, 7.6, 12.6, 12.2, 8.0, 14.2, 3.4, 12.2))
        s.append(polygon(robe, 3.6, 8.6, 5.0, 3.2, 8.4, 0.6, 13.0, 1.4, 11.0, 3.4, 12.4, 8.6))
        s.append(Ellipse(8.0, 7.8, 4.4, 4.2, robe))
        s.append(Ellipse(8.0, 8.0, 3.2, 3.4, hex_color("#2c2836")))
        s.append(Ellipse(8.0, 8.5, 2.3, 2.6, COLOR_SKIN))
        s.append(RoundRect(16.0, 7.6, 1.4, 11.0, 0.6, hex_color("#9c6a40")))
        moon = (13.4, 3.4, 14.4, 6.8, 16.7, 8.2, 19.0, 6.8, 20.0, 3.4, 18.2, 5.8, 16.7, 6.6)
        s.append(polygon(hex_color("#dbe6f0"), *moon, 15.2, 5.8))
        s.append(polygon(hex_color("#8a63d6"), 16.7, 0.8, 18.2, 3.4, 16.7, 6.2, 15.2, 3.4))
    elif name == "scrap":
        # A bent plate, a gear and a bolt, thrown together.
        s.append(polygon(hex_color("#8496ad"), 1.5, 12.0, 9.5, 8.6, 13.0, 15.6, 4.6, 18.6))
        s.append(polygon(COLOR_METAL, 1.5, 12.0, 9.5, 8.6, 10.4, 10.4, 2.4, 13.8))
        teeth = [(12.0, 2.0), (16.5, 4.0), (18.5, 8.4), (16.5, 12.6)]
        teeth += [(12.0, 14.6), (7.6, 12.6), (5.6, 8.4), (7.6, 4.0)]
        for x, y in teeth:
            s.append(RoundRect(x - 1.5, y - 1.5, 3.0, 3.0, 0.5, COLOR_SCRAP))
        s.append(Ellipse(12.0, 8.3, 5.4, 5.4, COLOR_SCRAP))
        s.append(Ellipse(12.0, 8.3, 2.2, 2.2, hex_color("#3a2a20")))
        s.append(polygon(hex_color("#c99d78"), 13.0, 16.0, 18.6, 14.2, 19.2, 16.4, 13.6, 18.2))
    elif name == "goblin_worker":
        s.append(polygon(COLOR_UNIT, 8.0, 7.0, 14.0, 18.5, 2.0, 18.5))
        add_goblin_head(s, 8.0, 7.4)
        s.append(RoundRect(3.8, 1.8, 8.4, 3.4, 0.8, COLOR_METAL))
        s.append(RoundRect(11.6, 2.6, 4.0, 1.2, 0.5, hex_color("#8496ad")))
        s.append(RoundRect(15.8, 7.0, 1.8, 11.5, 0.6, hex_color("#8496ad")))
        jaw = (14.0, 4.4, 15.8, 7.6, 17.6, 7.6, 19.4, 4.4, 17.6, 6.0, 15.8, 6.0)
        s.append(polygon(COLOR_METAL, *jaw))
    elif name == "stabber":
        s.append(polygon(COLOR_UNIT, 7.4, 9.0, 12.6, 18.5, 2.2, 18.5))
        add_goblin_head(s, 7.4, 9.4)
        s.append(polygon(hex_color("#9cf0f7"), 4.0, 7.4, 7.4, 4.8, 10.8, 7.4))
        blade = (13.6, 12.0, 13.6, 4.0, 16.4, 0.8, 18.4, 5.0, 17.2, 12.0)
        s.append(polygon(hex_color("#dbe6f0"), *blade))
        s.append(RoundRect(12.4, 11.8, 6.4, 1.8, 0.8, hex_color("#c08a55")))
        s.append(RoundRect(14.6, 13.4, 1.8, 4.0, 0.6, hex_color("#9c6a40")))
    elif name == "boomer":
        s.append(polygon(COLOR_UNIT, 8.0, 8.4, 14.4, 18.5, 1.6, 18.5))
        add_goblin_head(s, 8.0, 10.0)
        s.append(RoundRect(1.0, 2.6, 13.0, 4.6, 1.2, hex_color("#8496ad")))
        s.append(RoundRect(3.4, 2.6, 1.8, 4.6, 0.0, hex_color("#9cf0f7")))
        warhead = (14.0, 2.2, 16.6, 2.2, 19.6, 4.9, 16.6, 7.6, 14.0, 7.6)
        s.append(polygon(hex_color("#d0563c"), *warhead))
    elif name == "glory":
        # A gold medal with a star on two ribbons.
        s.append(polygon(COLOR_BLOOD, 5.0, 11.0, 10.0, 12.0, 8.0, 19.4, 5.8, 17.4, 3.0, 18.2))
        s.append(polygon(COLOR_BLOOD, 15.0, 11.0, 10.0, 12.0, 12.0, 19.4, 14.2, 17.4, 17.0, 18.2))
        s.append(Ellipse(10.0, 8.0, 7.2, 7.2, COLOR_GLORY))
        s.append(Ellipse(10.0, 8.0, 5.6, 5.6, hex_color("#8f6a2a")))
        add_star(s, 10.0, 8.2, 5.2, hex_color("#ffe2a0"))
    elif name == "shinies":
        # A ring with a cut stone, and a button beside it.
        s.append(Ellipse(8.4, 12.4, 6.4, 6.4, COLOR_GLORY))
        s.append(Ellipse(8.4, 12.4, 4.0, 4.0, hex_color("#6b5426")))
        s.append(polygon(COLOR_SHINIES, 4.4, 4.0, 6.4, 1.2, 10.4, 1.2, 12.4, 4.0, 8.4, 8.4))
        s.append(polygon(hex_color("#ffd9ec"), 6.4, 1.2, 10.4, 1.2, 8.4, 4.4))
        s.append(Ellipse(15.8, 14.8, 3.6, 3.6, COLOR_STEEL))
        s.append(Ellipse(14.6, 14.8, 0.7, 0.7, hex_color("#4a5568")))
        s.append(Ellipse(17.0, 14.8, 0.7, 0.7, hex_color("#4a5568")))
    elif name in CROW_UNITS:
        s = crow_unit_shapes(name)
    elif name == "honey":
        # A cell of comb with a drop of honey running out of it.
        cell = (10.0, 0.8, 17.6, 5.0, 17.6, 12.4, 10.0, 16.6, 2.4, 12.4, 2.4, 5.0)
        s.append(polygon(COLOR_HONEY, *cell))
        inner = (10.0, 3.8, 14.8, 6.4, 14.8, 11.0, 10.0, 13.6, 5.2, 11.0, 5.2, 6.4)
        s.append(polygon(hex_color("#a8641c"), *inner))
        s.append(Ellipse(10.0, 14.8, 3.2, 3.8, hex_color("#ffd766")))
        s.append(polygon(hex_color("#ffd766"), 7.2, 13.4, 10.0, 7.2, 12.8, 13.4))
    elif name in BEE_UNITS:
        s = bee_unit_shapes(name)
    elif name in ORC_UNITS:
        s = orc_unit_shapes(name)
    elif name in CINDERHOARD_ICONS:
        s = cinderhoard_shapes(name)
    elif name.startswith("oath_"):
        s = oath_shapes(name)
    elif name == "pause":
        s.append(RoundRect(4.0, 3.0, 4.0, 14.0, 1.5, COLOR_WHITE))
        s.append(RoundRect(12.0, 3.0, 4.0, 14.0, 1.5, COLOR_WHITE))
    elif name == "play":
        s.append(polygon(COLOR_WHITE, 5.0, 3.0, 17.0, 10.0, 5.0, 17.0))
    elif name == "arrow":
        s.append(RoundRect(2.5, 8.8, 10.0, 2.4, 1.2, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 10.5, 4.5, 17.5, 10.0, 10.5, 15.5))
    elif name == "sides":
        for x, top in ((3.5, 6.0), (10.5, 2.0)):
            s.append(RoundRect(x, top, 1.6, 17.5 - top, 0.8, COLOR_WHITE))
            s.append(
                polygon(COLOR_WHITE, x + 1.6, top + 0.4, x + 7.4, top + 3.2, x + 1.6, top + 6.0)
            )
    elif name == "market":
        # A list with prices of each length.
        for y, width in ((2.6, 7.0), (8.4, 11.0), (14.2, 5.0)):
            s.append(RoundRect(1.6, y, 3.6, 3.6, 0.8, COLOR_WHITE))
            s.append(RoundRect(7.0, y + 0.6, width, 2.4, 1.0, COLOR_WHITE))
    elif name == "small_market":
        # The same with one line, and what it is for: buying one more.
        s.append(RoundRect(1.6, 2.6, 3.6, 3.6, 0.8, COLOR_WHITE))
        s.append(RoundRect(7.0, 3.2, 11.0, 2.4, 1.0, COLOR_WHITE))
        s.append(RoundRect(5.0, 12.4, 10.0, 2.6, 0.8, COLOR_WHITE))
        s.append(RoundRect(8.7, 8.7, 2.6, 10.0, 0.8, COLOR_WHITE))
    elif name == "deals":
        # A gavel over its block.
        s.append(polygon(COLOR_WHITE, 7.6, 2.0, 13.6, 8.0, 10.2, 11.4, 4.2, 5.4))
        s.append(polygon(COLOR_WHITE, 10.9, 7.2, 18.6, 14.9, 16.7, 16.8, 9.0, 9.1))
        s.append(RoundRect(1.6, 15.4, 10.0, 2.6, 0.8, COLOR_WHITE))
    elif name == "schemes":
        # A dagger.
        s.append(polygon(COLOR_WHITE, 10.0, 19.0, 7.9, 15.6, 7.9, 8.0, 12.1, 8.0, 12.1, 15.6))
        s.append(RoundRect(4.4, 5.8, 11.2, 2.4, 1.0, COLOR_WHITE))
        s.append(RoundRect(8.7, 1.0, 2.6, 5.4, 1.2, COLOR_WHITE))
    elif name == "forecasts":
        # A cloud with rain.
        s.append(Ellipse(6.4, 8.4, 4.4, 3.8, COLOR_WHITE))
        s.append(Ellipse(11.4, 6.6, 5.0, 5.0, COLOR_WHITE))
        s.append(RoundRect(3.0, 7.6, 15.0, 4.8, 2.3, COLOR_WHITE))
        for x in (5.4, 10.0, 14.6):
            slant = (x + 0.6, 14.0, x + 2.4, 14.0, x + 0.6, 18.4, x - 1.2, 18.4)
            s.append(polygon(COLOR_WHITE, *slant))
    elif name == "events":
        # Something to look at.
        s.append(polygon(COLOR_WHITE, 7.6, 1.6, 12.4, 1.6, 11.4, 12.4, 8.6, 12.4))
        s.append(Ellipse(10.0, 16.2, 2.2, 2.2, COLOR_WHITE))
    elif name == "glades":
        # Two trees at the edge.
        for x, top in ((6.4, 5.0), (13.8, 1.6)):
            s.append(polygon(COLOR_WHITE, x, top, x + 4.8, 15.4, x - 4.8, 15.4))
            s.append(RoundRect(x - 1.0, 15.0, 2.0, 3.6, 0.4, COLOR_WHITE))
    elif name == "stock":
        # Three crates, one on two.
        for x, y in ((2.0, 10.6), (10.4, 10.6), (6.2, 2.6)):
            s.append(RoundRect(x, y, 7.6, 7.2, 0.8, COLOR_WHITE))
    elif name == "trade":
        # One arrow there and one back.
        s.append(RoundRect(2.0, 5.2, 10.0, 2.4, 0.4, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 11.4, 2.4, 17.6, 6.4, 11.4, 10.4))
        s.append(RoundRect(8.0, 12.4, 10.0, 2.4, 0.4, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 8.6, 9.6, 2.4, 13.6, 8.6, 17.6))
    elif name == "mood":
        # A heart.
        s.append(Ellipse(6.4, 7.2, 4.3, 4.3, COLOR_WHITE))
        s.append(Ellipse(13.6, 7.2, 4.3, 4.3, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 2.9, 9.7, 10.0, 5.4, 17.1, 9.7, 10.0, 17.8))
    elif name == "research":
        # A flask.
        s.append(RoundRect(6.6, 1.8, 6.8, 2.0, 0.6, COLOR_WHITE))
        s.append(RoundRect(8.0, 3.4, 4.0, 5.0, 0.2, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 8.0, 7.6, 12.0, 7.6, 17.2, 17.8, 2.8, 17.8))
    elif name == "weather":
        # A cloud with a bolt below it.
        s.append(Ellipse(6.2, 7.6, 3.8, 3.4, COLOR_WHITE))
        s.append(Ellipse(11.2, 5.8, 4.6, 4.2, COLOR_WHITE))
        s.append(RoundRect(3.4, 7.0, 14.0, 4.2, 2.0, COLOR_WHITE))
        s.append(
            polygon(
                COLOR_WHITE,
                10.6,
                11.8,
                7.4,
                15.6,
                9.8,
                15.6,
                8.6,
                18.8,
                12.8,
                14.4,
                10.4,
                14.4,
                12.6,
                11.8,
            )
        )
    elif name == "peoples":
        # A tent.
        s.append(
            polygon(
                COLOR_WHITE, 10.0, 2.4, 18.4, 17.4, 12.8, 17.4, 10.0, 11.4, 7.2, 17.4, 1.6, 17.4
            )
        )
    elif name == "standstills":
        # A hand glass that has run out.
        s.append(RoundRect(4.0, 1.8, 12.0, 2.2, 0.6, COLOR_WHITE))
        s.append(
            polygon(COLOR_WHITE, 5.4, 4.6, 14.6, 4.6, 10.9, 10.0, 14.6, 15.4, 5.4, 15.4, 9.1, 10.0)
        )
        s.append(RoundRect(4.0, 16.0, 12.0, 2.2, 0.6, COLOR_WHITE))
    elif name == "effects":
        # A house that something strikes.
        s.append(polygon(COLOR_WHITE, 1.6, 10.8, 7.8, 5.2, 14.0, 10.8))
        s.append(RoundRect(3.2, 10.6, 9.2, 7.2, 0.4, COLOR_WHITE))
        s.append(
            polygon(
                COLOR_WHITE,
                15.8,
                1.4,
                12.4,
                6.4,
                14.8,
                6.4,
                13.6,
                10.2,
                18.6,
                4.8,
                16.0,
                4.8,
                18.0,
                1.4,
            )
        )
    elif name == "rule_states":
        # A banner.
        s.append(RoundRect(3.6, 1.6, 2.0, 16.8, 0.6, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 6.4, 2.6, 17.4, 2.6, 14.2, 7.0, 17.4, 11.4, 6.4, 11.4))
    elif name == "star":
        add_star(s, 10.0, 10.6, 9.0, COLOR_WHITE)
    elif name == "eye":
        # Whose sight a Spectator shares.
        lens: list[tuple[float, float]] = [(1.0, 10.0)]
        add_cubic(lens, (1.0, 10.0), (5.0, 2.6), (15.0, 2.6), (19.0, 10.0))
        add_cubic(lens, (19.0, 10.0), (15.0, 17.4), (5.0, 17.4), (1.0, 10.0))
        s.append(Poly(points=tuple(lens), color=COLOR_WHITE))
        s.append(Ellipse(10.0, 10.0, 3.6, 3.6, hex_color("#0d2a33")))
    elif name == "pin":
        s.append(RoundRect(5.5, 1.5, 9.0, 2.6, 1.2, COLOR_WHITE))
        s.append(RoundRect(7.2, 3.5, 5.6, 6.0, 0.0, COLOR_WHITE))
        s.append(RoundRect(4.0, 9.0, 12.0, 2.6, 1.2, COLOR_WHITE))
        s.append(polygon(COLOR_WHITE, 9.0, 11.5, 11.0, 11.5, 10.0, 18.5))
    else:
        raise ValueError(f"Unknown icon: {name}")
    return s


ORC_UNITS: tuple[str, ...] = (
    "orc_worker",
    "cleaver",
    "drummer",
    "elite_cleaver",
    "elite_drummer",
)

CINDERHOARD_ICONS: tuple[str, ...] = (
    "embers",
    "hoard",
    "kobold_worker",
    "spearling",
    "ember_priest",
)

CROW_UNITS: tuple[str, ...] = ("crow_worker", "pilferer", "hookblade")

BEE_UNITS: tuple[str, ...] = ("bee_worker", "stinger", "drone_guard")

ICON_NAMES: tuple[str, ...] = (
    "wood",
    "ore",
    "crystal",
    "metal",
    "ammo",
    "unit",
    "pause",
    "play",
    "arrow",
    # The panels of the HUD, and the pin in their headers.
    "sides",
    "market",
    "small_market",
    "deals",
    "schemes",
    "forecasts",
    "events",
    "glades",
    "stock",
    "trade",
    "mood",
    "research",
    "weather",
    "peoples",
    "standstills",
    "effects",
    "rule_states",
    "star",
    "pin",
    "eye",
    "worker",
    "combat_robot",
    "mana",
    "human_worker",
    "guard",
    "mage",
    "scrap",
    "goblin_worker",
    "stabber",
    "boomer",
    "glory",
    *ORC_UNITS,
    "oath_tear_it_down",
    "oath_first_blood",
    "oath_nobody_falls",
    "oath_hold_the_ground",
    "oath_call_to_arms",
    "oath_raise_the_hall",
    *CINDERHOARD_ICONS,
    "shinies",
    *CROW_UNITS,
    "honey",
    *BEE_UNITS,
    *GOOD_SHAPES,
)


def render(shapes: list[Shape]) -> Image.Image:
    """Rasterises shapes given in a 20x20 y-down box (SVG coordinates) with supersampling."""
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    pixels = img.load()
    assert pixels is not None
    scale = 20.0 / SIZE
    inv_samples_sq = 1.0 / (SAMPLES * SAMPLES)
    reversed_shapes = list(reversed(shapes))
    sample_offsets = tuple((s + 0.5) / SAMPLES for s in range(SAMPLES))

    for py in range(SIZE):
        ys = tuple((py + sy) * scale for sy in sample_offsets)
        for px in range(SIZE):
            xs = tuple((px + sx) * scale for sx in sample_offsets)
            r = 0.0
            g = 0.0
            b = 0.0
            a = 0.0
            for y in ys:
                for x in xs:
                    for shape in reversed_shapes:
                        if shape.contains(x, y):
                            sr, sg, sb = shape.color
                            r += sr
                            g += sg
                            b += sb
                            a += 1.0
                            break
            if a > 0.0:
                pixels[px, py] = (
                    round((r / a) * 255.0),
                    round((g / a) * 255.0),
                    round((b / a) * 255.0),
                    round((a * inv_samples_sq) * 255.0),
                )
    return img


def _build(name: str, output_dir: Path) -> Path:
    out_path = output_dir / f"{name}.png"
    render(shapes_for(name)).save(out_path, format="PNG")
    return out_path


def build_icons(output_dir: Path = ICON_DIR, names: tuple[str, ...] = ICON_NAMES) -> list[Path]:
    output_dir.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(max_workers=4) as pool:
        return list(pool.map(_build, names, [output_dir] * len(names)))


def main() -> None:
    """Draws every icon, or only the ones named on the command line."""
    written = build_icons(names=tuple(sys.argv[1:]) or ICON_NAMES)
    print(f"[NexusClash] Built {len(written)} UI icons in {ICON_DIR}.")


if __name__ == "__main__":
    main()
