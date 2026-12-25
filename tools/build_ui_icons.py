"""Draws the flat UI icons (goods, Unit cap, pause/play, arrow) into PNGs in
src/NexusClash.Game/Game/Ui/Kit/Icons/.

Ported 1:1 from Unity's Assets/NexusClash/Editor/UiIconBuilder.cs.
Shapes follow the HUD prototype's 20x20 SVG icons.
"""

from __future__ import annotations

import math
from dataclasses import dataclass
from pathlib import Path
from typing import Protocol

from godot_env import GAME_PROJECT
from PIL import Image

SIZE = 64
SAMPLES = 5
ICON_DIR = Path(__file__).resolve().parent.parent / GAME_PROJECT / "Game" / "Ui" / "Kit" / "Icons"

Color = tuple[float, float, float]


def rgb(r: int, g: int, b: int) -> Color:
    return (r / 255.0, g / 255.0, b / 255.0)


def hex_color(code: str) -> Color:
    code = code.lstrip("#")
    return rgb(int(code[0:2], 16), int(code[2:4], 16), int(code[4:6], 16))


# Colours matching UiTheme.cs
COLOR_WOOD = rgb(192, 138, 85)
COLOR_ORE = rgb(208, 106, 63)
COLOR_CRYSTAL = rgb(180, 140, 255)
COLOR_METAL = rgb(169, 188, 207)
COLOR_AMMO = rgb(224, 188, 92)
COLOR_MANA = rgb(92, 122, 255)
COLOR_UNIT = rgb(60, 199, 214)
COLOR_SKIN = rgb(226, 178, 140)
COLOR_SCRAP = rgb(158, 120, 92)
COLOR_GOBLIN = rgb(134, 168, 92)
COLOR_ORC = rgb(112, 140, 96)
COLOR_BONE = rgb(226, 216, 190)
COLOR_GLORY = rgb(222, 176, 74)
COLOR_KOBOLD = rgb(176, 112, 80)
COLOR_EMBER = rgb(236, 106, 52)
COLOR_BLOOD = rgb(178, 66, 54)
COLOR_HONEY = rgb(242, 178, 46)
COLOR_BEE_DARK = rgb(74, 56, 44)
COLOR_WING = rgb(206, 226, 236)
COLOR_STEEL = hex_color("#dbe6f0")
COLOR_HANDLE = hex_color("#9c6a40")
COLOR_STRAW = rgb(224, 190, 108)
COLOR_WHITE = (1.0, 1.0, 1.0)


class Shape(Protocol):
    color: Color

    def contains(self, x: float, y: float) -> bool: ...


@dataclass(frozen=True)
class Poly:
    points: tuple[tuple[float, float], ...]
    color: Color

    def contains(self, x: float, y: float) -> bool:
        inside = False
        pts = self.points
        n = len(pts)
        j = n - 1
        for i in range(n):
            ax, ay = pts[i]
            bx, by = pts[j]
            if (ay > y) != (by > y) and x < (bx - ax) * (y - ay) / (by - ay) + ax:
                inside = not inside
            j = i
        return inside


@dataclass(frozen=True)
class RoundRect:
    x: float
    y: float
    w: float
    h: float
    r: float
    color: Color

    def contains(self, x: float, y: float) -> bool:
        if x < self.x or x > self.x + self.w or y < self.y or y > self.y + self.h:
            return False
        cx = min(max(x, self.x + self.r), self.x + self.w - self.r)
        cy = min(max(y, self.y + self.r), self.y + self.h - self.r)
        dx = x - cx
        dy = y - cy
        return dx * dx + dy * dy <= self.r * self.r + 1e-4


@dataclass(frozen=True)
class Ellipse:
    cx: float
    cy: float
    rx: float
    ry: float
    color: Color

    def contains(self, x: float, y: float) -> bool:
        dx = (x - self.cx) / self.rx
        dy = (y - self.cy) / self.ry
        return dx * dx + dy * dy <= 1.0


def polygon(color: Color, *xy: float) -> Poly:
    points = tuple((xy[i], xy[i + 1]) for i in range(0, len(xy), 2))
    return Poly(points=points, color=color)


def add_cubic(
    points: list[tuple[float, float]],
    p0: tuple[float, float],
    p1: tuple[float, float],
    p2: tuple[float, float],
    p3: tuple[float, float],
    steps: int = 16,
) -> None:
    for i in range(1, steps + 1):
        t = i / steps
        u = 1.0 - t
        x = (
            u * u * u * p0[0]
            + 3.0 * u * u * t * p1[0]
            + 3.0 * u * t * t * p2[0]
            + t * t * t * p3[0]
        )
        y = (
            u * u * u * p0[1]
            + 3.0 * u * u * t * p1[1]
            + 3.0 * u * t * t * p2[1]
            + t * t * t * p3[1]
        )
        points.append((x, y))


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
        s.append(RoundRect(4.0, 5.0, 12.0, 13.0, 2.0, COLOR_UNIT))
        s.append(Ellipse(10.0, 5.0, 6.0, 2.4, hex_color("#9cf0f7")))
        s.append(RoundRect(6.5, 9.0, 7.0, 2.4, 1.2, hex_color("#0d2a33")))
        s.append(RoundRect(9.3, 0.8, 1.4, 3.0, 0.0, COLOR_UNIT))
    elif name == "worker":
        s.append(RoundRect(2.5, 6.0, 11.0, 12.0, 2.0, COLOR_UNIT))
        s.append(Ellipse(8.0, 6.0, 5.5, 2.2, hex_color("#9cf0f7")))
        s.append(RoundRect(4.8, 9.6, 6.4, 2.2, 1.1, hex_color("#0d2a33")))
        s.append(RoundRect(7.3, 1.8, 1.4, 3.0, 0.0, COLOR_UNIT))
        s.append(RoundRect(11.5, 9.5, 7.0, 7.5, 1.0, hex_color("#9c6a40")))
        s.append(RoundRect(11.5, 9.5, 7.0, 2.2, 1.0, hex_color("#c08a55")))
        s.append(RoundRect(11.5, 15.0, 7.0, 2.0, 0.6, hex_color("#5e3c22")))
    elif name == "combat_robot":
        # A domed pill like the model, but with a lighter dome that shows on dark panels.
        s.append(RoundRect(9.0, 5.0, 9.5, 2.8, 0.8, hex_color("#8496ad")))
        s.append(RoundRect(17.0, 4.6, 2.0, 3.6, 0.6, hex_color("#56667d")))
        s.append(RoundRect(2.5, 1.5, 10.5, 12.0, 5.25, hex_color("#56667d")))
        s.append(Ellipse(6.2, 4.6, 1.9, 1.3, hex_color("#8496ad")))
        s.append(RoundRect(2.5, 8.6, 10.5, 5.0, 0.0, COLOR_UNIT))
        s.append(RoundRect(2.5, 8.6, 10.5, 9.9, 4.95, COLOR_UNIT))
        s.append(RoundRect(2.5, 8.6, 10.5, 1.2, 0.0, hex_color("#9cf0f7")))
    elif name == "human_worker":
        s.append(polygon(COLOR_UNIT, 8.0, 7.0, 14.0, 18.5, 2.0, 18.5))
        s.append(Ellipse(8.0, 7.6, 3.2, 3.4, COLOR_SKIN))
        s.append(polygon(COLOR_STRAW, 4.6, 5.8, 8.0, 1.0, 11.4, 5.8))
        s.append(RoundRect(1.8, 5.0, 12.4, 1.8, 0.9, hex_color("#c79a4a")))
        s.append(RoundRect(15.6, 5.0, 1.6, 13.5, 0.6, hex_color("#9c6a40")))
        s.append(polygon(hex_color("#a9bccf"), 12.6, 7.6, 14.2, 4.6, 18.6, 4.6, 20.0, 7.6))
    elif name == "guard":
        s.append(RoundRect(16.4, 1.0, 1.8, 11.5, 0.8, hex_color("#dbe6f0")))
        s.append(RoundRect(14.8, 11.6, 5.0, 1.8, 0.8, hex_color("#c08a55")))
        s.append(RoundRect(4.0, 8.0, 10.5, 10.5, 2.5, COLOR_UNIT))
        s.append(Ellipse(9.2, 6.2, 3.5, 3.8, COLOR_SKIN))
        s.append(polygon(COLOR_METAL, 5.2, 5.8, 6.4, 2.4, 9.2, 0.8, 12.0, 2.4, 13.2, 5.8))
        s.append(polygon(hex_color("#8496ad"), 0.8, 8.8, 9.6, 8.8, 9.6, 14.0, 5.2, 19.2, 0.8, 14.0))
        s.append(
            polygon(hex_color("#9cf0f7"), 2.6, 10.4, 7.8, 10.4, 7.8, 13.6, 5.2, 16.8, 2.6, 13.6)
        )
    elif name == "mage":
        s.append(polygon(COLOR_UNIT, 8.0, 7.0, 14.4, 18.5, 1.6, 18.5))
        s.append(Ellipse(8.0, 8.4, 3.0, 3.2, COLOR_SKIN))
        s.append(polygon(COLOR_UNIT, 4.4, 6.6, 9.4, 0.4, 11.6, 6.6))
        s.append(RoundRect(2.2, 5.8, 11.6, 1.8, 0.9, hex_color("#9cf0f7")))
        s.append(RoundRect(16.0, 5.0, 1.5, 13.5, 0.6, hex_color("#9c6a40")))
        s.append(Ellipse(16.7, 4.0, 2.7, 2.7, COLOR_MANA))
        s.append(Ellipse(16.1, 3.3, 0.9, 0.9, COLOR_WHITE))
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
    "honey",
    *BEE_UNITS,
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


def build_icons(output_dir: Path = ICON_DIR) -> list[Path]:
    output_dir.mkdir(parents=True, exist_ok=True)
    written: list[Path] = []
    for name in ICON_NAMES:
        out_path = output_dir / f"{name}.png"
        render(shapes_for(name)).save(out_path, format="PNG")
        written.append(out_path)
    return written


def main() -> None:
    written = build_icons()
    print(f"[NexusClash] Built {len(written)} UI icons in {ICON_DIR}.")


if __name__ == "__main__":
    main()
