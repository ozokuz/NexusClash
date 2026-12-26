"""The icons of the Goods that only the wider modes have, for build_ui_icons.py.

Each Good has a silhouette of its own, because the Stockpile bar shows them at 18 pixels: the
drawings are few big shapes, and no two Goods share both an outline and a colour.
"""

from __future__ import annotations

from collections.abc import Callable

from icon_shapes import (
    COLOR_WHITE,
    Color,
    Ellipse,
    RoundRect,
    Shape,
    add_cubic,
    hex_color,
    line,
    polygon,
)

LEAF = hex_color("#6fae54")
LEAF_DARK = hex_color("#47803a")
STEEL = hex_color("#a9bccf")
STEEL_LIGHT = hex_color("#dbe6f0")
STEEL_DARK = hex_color("#6f8296")
HANDLE = hex_color("#9c6a40")
GOLD = hex_color("#deb04a")


def rock(
    s: list[Shape], x: float, y: float, k: float, light: Color, mid: Color, dark: Color
) -> None:
    """A lump of `k` across with three facets, centred on (x, y)."""
    outline = (-0.5, 0.2, -0.32, -0.32, 0.08, -0.5, 0.46, -0.16, 0.5, 0.28, 0.2, 0.5, -0.3, 0.46)
    s.append(polygon(mid, *(c * k + (x, y)[i % 2] for i, c in enumerate(outline))))
    top = (-0.5, 0.2, -0.32, -0.32, 0.08, -0.5, 0.06, -0.06)
    s.append(polygon(light, *(c * k + (x, y)[i % 2] for i, c in enumerate(top))))
    side = (0.06, -0.06, 0.46, -0.16, 0.5, 0.28, 0.2, 0.5)
    s.append(polygon(dark, *(c * k + (x, y)[i % 2] for i, c in enumerate(side))))


def cube(
    s: list[Shape], x: float, y: float, k: float, light: Color, mid: Color, dark: Color
) -> None:
    """A cube of `k` across seen from a corner, its top's near corner at (x, y)."""
    w, h = k / 2.0, k / 4.0
    s.append(polygon(light, x, y - 2 * h, x + w, y - h, x, y, x - w, y - h))
    s.append(polygon(mid, x - w, y - h, x, y, x, y + k * 0.56, x - w, y + k * 0.31))
    s.append(polygon(dark, x + w, y - h, x, y, x, y + k * 0.56, x + w, y + k * 0.31))


def mound(color: Color, left: float, right: float, top: float, bottom: float) -> Shape:
    middle = (left + right) / 2.0
    points = [(left, bottom)]
    reach = (right - left) * 0.2
    add_cubic(
        points, (left, bottom), (left + reach, bottom - 1.0), (middle - reach, top), (middle, top)
    )
    add_cubic(
        points,
        (middle, top),
        (middle + reach, top),
        (right - reach, bottom - 1.0),
        (right, bottom),
    )
    return polygon(color, *(c for point in points for c in point))


def stone() -> list[Shape]:
    s: list[Shape] = []
    light, mid, dark = hex_color("#c9ccd0"), hex_color("#9a9ea5"), hex_color("#6d727b")
    rock(s, 12.4, 7.6, 11.0, light, mid, dark)
    rock(s, 6.6, 13.2, 10.0, light, mid, dark)
    return s


def clay() -> list[Shape]:
    # A wet lump that somebody has pushed a thumb into.
    s: list[Shape] = [
        RoundRect(1.0, 9.0, 18.0, 9.0, 4.4, hex_color("#b5705e")),
        Ellipse(8.4, 9.0, 6.4, 6.4, hex_color("#b5705e")),
        Ellipse(6.4, 6.0, 2.8, 1.8, hex_color("#e6aa96")),
        Ellipse(12.4, 11.6, 3.8, 3.2, hex_color("#74392f")),
        Ellipse(13.0, 12.6, 2.8, 2.1, hex_color("#97574a")),
    ]
    return s


def coal() -> list[Shape]:
    # Black doesn't show on the dark panels, so its facets are lit blue.
    s: list[Shape] = []
    light, mid, dark = hex_color("#8493ad"), hex_color("#4b5568"), hex_color("#333b4b")
    rock(s, 10.2, 6.2, 9.0, light, mid, dark)
    rock(s, 5.6, 13.6, 9.0, light, mid, dark)
    rock(s, 14.6, 13.6, 9.0, light, mid, dark)
    return s


def berries() -> list[Shape]:
    red, light = hex_color("#c23a5e"), hex_color("#f08aa4")
    s: list[Shape] = line(LEAF_DARK, 1.3, 6.0, 9.0, 10.6, 2.0, 14.0, 9.0)
    s.append(polygon(LEAF, 10.4, 2.6, 14.0, 0.6, 19.0, 2.4, 15.0, 5.0))
    for x, y in ((5.4, 10.6), (14.6, 10.6), (10.0, 14.8)):
        s.append(Ellipse(x, y, 4.2, 4.2, red))
        s.append(Ellipse(x - 1.3, y - 1.4, 1.1, 1.1, light))
    return s


def meat() -> list[Shape]:
    bone = hex_color("#efe3c8")
    s: list[Shape] = line(bone, 2.4, 11.0, 11.0, 16.4, 16.0)
    s += [Ellipse(17.6, 15.2, 1.7, 1.7, bone), Ellipse(15.6, 17.4, 1.7, 1.7, bone)]
    s.append(Ellipse(8.0, 7.8, 7.0, 6.4, hex_color("#a83f3a")))
    s.append(Ellipse(7.4, 7.0, 5.2, 4.6, hex_color("#e0776a")))
    s.append(Ellipse(7.0, 6.6, 1.9, 1.6, bone))
    return s


def herbs() -> list[Shape]:
    # Three broad leaves tied together.
    s: list[Shape] = line(LEAF_DARK, 1.4, 10.0, 8.0, 10.0, 19.0)
    for side in (-1.0, 1.0):
        points = [(10.0, 15.4)]
        tip = (10.0 + side * 8.8, 4.6)
        add_cubic(points, (10.0, 15.4), (10.0 + side * 1.0, 8.0), (10.0 + side * 5.0, 5.0), tip)
        add_cubic(points, tip, (10.0 + side * 9.8, 11.0), (10.0 + side * 6.0, 15.4), (10.0, 15.4))
        s.append(polygon(LEAF_DARK, *(c for point in points for c in point)))
    points = [(10.0, 14.6)]
    add_cubic(points, (10.0, 14.6), (4.6, 11.0), (5.4, 4.6), (10.0, 0.6))
    add_cubic(points, (10.0, 0.6), (14.6, 4.6), (15.4, 11.0), (10.0, 14.6))
    s.append(polygon(LEAF, *(c for point in points for c in point)))
    s += line(hex_color("#b9e39a"), 0.9, 10.0, 4.0, 10.0, 13.4)
    s.append(RoundRect(7.4, 14.8, 5.2, 2.2, 0.6, hex_color("#e0be6c")))
    return s


def water() -> list[Shape]:
    # Waves, as a drop is Mana.
    s: list[Shape] = []
    colors = (hex_color("#9fe4f4"), hex_color("#4fbfe0"), hex_color("#2f8fbe"))
    for row, color in enumerate(colors):
        y = 4.6 + row * 5.4
        points = [(1.8, y + 1.2)]
        for i in range(2):
            x = 1.8 + i * 8.2
            add_cubic(points, (x, y + 1.2), (x + 2.4, y - 3.4), (x + 4.6, y - 1.6), (x + 5.0, y))
            add_cubic(
                points, (x + 5.0, y), (x + 5.4, y + 2.2), (x + 7.2, y + 2.4), (x + 8.2, y + 1.2)
            )
        s += line(color, 2.9, *(c for point in points for c in point))
    return s


def grain() -> list[Shape]:
    ear, light = hex_color("#e0a93c"), hex_color("#f6d27a")
    s: list[Shape] = line(hex_color("#b9822e"), 1.3, 10.0, 6.0, 10.0, 19.0)
    s.append(Ellipse(10.0, 3.0, 1.8, 2.8, light))
    for y in (6.6, 10.4, 14.2):
        s.append(polygon(light, 9.6, y + 2.6, 5.2, y + 0.8, 4.4, y - 3.0, 8.4, y - 0.8))
        s.append(polygon(ear, 10.4, y + 2.6, 14.8, y + 0.8, 15.6, y - 3.0, 11.6, y - 0.8))
    return s


def fibre() -> list[Shape]:
    white, shade = hex_color("#f3eee2"), hex_color("#cfc6b2")
    s: list[Shape] = line(HANDLE, 1.4, 10.0, 13.0, 10.0, 19.2)
    s.append(polygon(LEAF, 10.0, 16.4, 3.0, 16.0, 1.6, 11.6, 7.6, 12.4))
    s.append(polygon(LEAF_DARK, 10.0, 16.4, 17.0, 16.0, 18.4, 11.6, 12.4, 12.4))
    for x, y, color in ((5.8, 8.4, white), (14.2, 8.4, shade), (10.0, 11.0, shade)):
        s.append(Ellipse(x, y, 4.0, 3.8, color))
    s.append(Ellipse(10.0, 5.0, 4.2, 4.0, white))
    return s


def ice() -> list[Shape]:
    s: list[Shape] = []
    cube(s, 10.0, 9.4, 17.0, hex_color("#e4f8ff"), hex_color("#9fdcf2"), hex_color("#63aed2"))
    s += line(COLOR_WHITE, 1.3, 4.4, 10.0, 4.4, 12.8)
    return s


def salt() -> list[Shape]:
    s: list[Shape] = []
    white, mid, dark = COLOR_WHITE, hex_color("#d9d2cc"), hex_color("#aaa09a")
    for x, y in ((10.0, 5.0), (5.4, 13.0), (14.6, 13.0)):
        cube(s, x, y, 8.6, white, mid, dark)
    return s


def sulphur() -> list[Shape]:
    light, mid, dark = hex_color("#fff08a"), hex_color("#e9cf2e"), hex_color("#a88f16")
    s: list[Shape] = [
        polygon(dark, 13.0, 18.0, 12.4, 9.0, 16.4, 5.6, 19.0, 10.4, 17.6, 18.0),
        polygon(mid, 13.0, 18.0, 12.4, 9.0, 16.4, 5.6, 15.4, 18.0),
        polygon(mid, 5.8, 18.0, 5.0, 5.6, 9.2, 0.8, 13.0, 5.6, 12.6, 18.0),
        polygon(light, 5.8, 18.0, 5.0, 5.6, 9.2, 0.8, 9.2, 18.0),
        polygon(mid, 2.4, 18.0, 1.0, 11.6, 4.0, 8.6, 7.0, 12.0, 7.4, 18.0),
        polygon(light, 2.4, 18.0, 1.0, 11.6, 4.0, 8.6, 4.4, 18.0),
    ]
    return s


def gas() -> list[Shape]:
    # A tank with a valve, and what gets out of it.
    green, light = hex_color("#7fae97"), hex_color("#b5dac7")
    s: list[Shape] = [
        RoundRect(5.0, 1.2, 4.6, 3.4, 0.8, STEEL_DARK),
        RoundRect(2.0, 4.0, 10.6, 15.0, 4.0, green),
        RoundRect(3.6, 6.6, 2.2, 9.6, 1.1, light),
        RoundRect(2.0, 10.2, 10.6, 3.6, 0.0, hex_color("#e8b23c")),
    ]
    s += line(light, 1.6, 14.4, 7.6, 16.2, 6.0, 15.0, 4.0, 16.8, 2.2)
    s += line(light, 1.6, 16.6, 11.6, 18.4, 10.0, 17.2, 8.0, 19.0, 6.2)
    return s


def petrified_wood() -> list[Shape]:
    # A broken trunk of grey stone, with the rings in the colours of agate.
    s: list[Shape] = [
        polygon(hex_color("#8d8791"), 6.0, 3.0, 16.0, 1.6, 19.4, 5.6, 17.8, 13.6, 7.0, 17.6),
        polygon(hex_color("#67626d"), 12.0, 10.4, 18.6, 9.0, 17.8, 13.6, 7.0, 17.6),
    ]
    ring = (-0.6, -1.0, 0.5, -0.9, 1.0, 0.0, 0.6, 1.0, -0.5, 0.96, -1.0, 0.0)
    colors = ("#cfc6cc", "#c4553d", "#f0b48c", "#5fa3a8")
    for color, k in zip(colors, (1.0, 0.76, 0.48, 0.22), strict=True):
        xy = (c * k * (5.6, 7.4)[i % 2] + (6.4, 10.4)[i % 2] for i, c in enumerate(ring))
        s.append(polygon(hex_color(color), *xy))
    return s


def planks() -> list[Shape]:
    top, edge, end = hex_color("#e2b273"), hex_color("#b27c43"), hex_color("#f5dcae")
    s: list[Shape] = []
    for y in (13.4, 8.6, 3.8):
        s.append(polygon(top, 1.0, y + 0.6, 13.6, y - 3.0, 19.0, y - 0.6, 6.4, y + 3.0))
        s.append(polygon(edge, 6.4, y + 3.0, 19.0, y - 0.6, 19.0, y + 1.8, 6.4, y + 5.4))
        s.append(polygon(end, 1.0, y + 0.6, 6.4, y + 3.0, 6.4, y + 5.4, 1.0, y + 3.0))
    return s


def bricks() -> list[Shape]:
    front, top = hex_color("#c4523c"), hex_color("#ea8a6e")
    s: list[Shape] = []
    for x, y in ((5.4, 3.4), (0.8, 11.2), (10.4, 11.2)):
        s.append(RoundRect(x, y, 8.8, 7.0, 0.6, front))
        s.append(RoundRect(x, y, 8.8, 2.4, 0.6, top))
    return s


def cloth() -> list[Shape]:
    # A bolt of cloth with its end hanging down.
    cream, shade = hex_color("#efe4c6"), hex_color("#c6b68f")
    s: list[Shape] = [
        RoundRect(3.0, 6.0, 11.0, 12.6, 0.6, shade),
        RoundRect(3.0, 11.0, 11.0, 1.6, 0.0, hex_color("#5b86b8")),
        RoundRect(3.0, 14.4, 11.0, 1.6, 0.0, hex_color("#5b86b8")),
        RoundRect(1.4, 1.8, 16.0, 6.8, 3.2, cream),
        Ellipse(16.0, 5.2, 2.6, 3.4, shade),
        Ellipse(16.0, 5.2, 1.1, 1.6, hex_color("#7d6d4a")),
    ]
    return s


def rations() -> list[Shape]:
    # A tin with its lid bent open and a fork's worth of stew in it.
    s: list[Shape] = [
        polygon(STEEL_LIGHT, 3.0, 5.6, 6.4, 0.8, 18.0, 1.6, 16.4, 6.0),
        RoundRect(2.4, 5.6, 15.2, 13.0, 1.6, STEEL),
        RoundRect(2.4, 9.2, 15.2, 6.2, 0.0, hex_color("#c8693c")),
        Ellipse(10.0, 6.0, 7.6, 2.0, hex_color("#8a4c2c")),
        Ellipse(10.0, 12.3, 2.4, 2.4, hex_color("#f3e2bd")),
    ]
    return s


def paste() -> list[Shape]:
    # A squeezed tube. Nobody would eat this from a bowl.
    s: list[Shape] = [
        polygon(hex_color("#d8b8c8"), 1.4, 3.4, 9.0, 1.0, 15.6, 11.4, 10.0, 15.0),
        polygon(hex_color("#f0dbe5"), 1.4, 3.4, 5.0, 2.2, 12.6, 13.4, 10.0, 15.0),
        polygon(hex_color("#8c6a80"), 0.6, 3.0, 9.0, 0.2, 9.8, 2.0, 1.6, 4.8),
        polygon(hex_color("#8c6a80"), 11.0, 14.6, 15.0, 12.0, 16.4, 14.0, 12.6, 16.6),
    ]
    s += line(hex_color("#e58fb0"), 2.4, 15.4, 16.4, 18.0, 18.0, 13.0, 18.6, 7.6, 18.4)
    return s


def tools() -> list[Shape]:
    s: list[Shape] = line(HANDLE, 2.2, 5.0, 18.0, 13.6, 5.6)
    s += line(hex_color("#c08a55"), 2.2, 15.0, 18.0, 6.4, 5.6)
    s.append(polygon(STEEL_LIGHT, 9.8, 4.6, 13.0, 0.8, 19.4, 5.4, 16.6, 9.2))
    pick = (0.8, 11.0, 1.8, 5.6, 5.4, 2.0, 10.4, 1.4, 6.2, 4.6, 3.4, 7.2)
    s.append(polygon(STEEL, *pick))
    return s


def glass() -> list[Shape]:
    s: list[Shape] = [
        polygon(hex_color("#5fa9b5"), 7.6, 1.0, 19.0, 3.0, 19.0, 15.0, 7.6, 13.0),
        polygon(hex_color("#bdeef2"), 1.0, 4.4, 13.0, 7.0, 13.0, 19.4, 1.0, 16.4),
        polygon(COLOR_WHITE, 2.6, 12.4, 8.0, 6.6, 10.6, 7.2, 2.6, 15.8),
    ]
    return s


def bread() -> list[Shape]:
    crust, light = hex_color("#c17f3a"), hex_color("#f2cf92")
    s: list[Shape] = [
        polygon(crust, 1.0, 12.0, 4.0, 7.0, 13.0, 3.4, 18.0, 4.6, 19.2, 9.0, 16.0, 13.6),
        polygon(crust, 1.0, 12.0, 16.0, 13.6, 7.0, 17.0, 2.4, 16.4),
        Ellipse(4.2, 12.8, 3.4, 4.0, crust),
        Ellipse(16.2, 8.2, 3.4, 4.2, crust),
    ]
    for x, y in ((5.4, 9.6), (9.6, 7.8), (13.8, 6.0)):
        s += line(light, 1.8, x, y, x + 1.6, y + 3.8)
    return s


def medicine() -> list[Shape]:
    white, red = hex_color("#f2f6f4"), hex_color("#d8453f")
    return [
        RoundRect(6.0, 2.4, 8.0, 5.0, 1.6, hex_color("#8fa6a0")),
        RoundRect(7.8, 4.2, 4.4, 3.2, 0.6, hex_color("#26323c")),
        RoundRect(1.0, 6.0, 18.0, 12.4, 2.0, white),
        RoundRect(1.0, 15.6, 18.0, 2.8, 1.4, hex_color("#bccac6")),
        RoundRect(8.4, 7.4, 3.2, 8.6, 0.4, red),
        RoundRect(5.7, 10.1, 8.6, 3.2, 0.4, red),
    ]


def _gear(s: list[Shape], x: float, y: float, r: float, color: Color, hole: Color) -> None:
    for dx, dy in ((1, 0), (0, 1), (0.71, 0.71), (0.71, -0.71)):
        reach = r * 1.32
        s.extend(
            line(color, r * 0.52, x - dx * reach, y - dy * reach, x + dx * reach, y + dy * reach)
        )
    s.append(Ellipse(x, y, r, r, color))
    s.append(Ellipse(x, y, r * 0.42, r * 0.42, hole))


def parts() -> list[Shape]:
    s: list[Shape] = []
    _gear(s, 13.8, 13.4, 3.7, STEEL_LIGHT, hex_color("#3a4656"))
    _gear(s, 7.2, 7.4, 4.9, hex_color("#d18a4a"), hex_color("#c9a8ff"))
    return s


def steel() -> list[Shape]:
    # A beam, as a bar is Metal.
    s: list[Shape] = [
        polygon(STEEL_DARK, 5.0, 6.4, 17.6, 2.2, 17.6, 12.4, 5.0, 16.4),
        polygon(STEEL_LIGHT, 0.8, 4.2, 12.6, 0.4, 19.4, 0.4, 9.2, 4.2),
        polygon(STEEL, 9.2, 4.2, 19.4, 0.4, 19.4, 2.8, 9.2, 6.8),
        polygon(STEEL, 9.2, 15.4, 19.4, 10.8, 19.4, 13.2, 9.2, 18.4),
        RoundRect(0.8, 4.2, 8.4, 2.8, 0.0, hex_color("#c3d2e0")),
        RoundRect(3.6, 6.8, 2.8, 9.0, 0.0, hex_color("#c3d2e0")),
        RoundRect(0.8, 15.6, 8.4, 2.8, 0.0, hex_color("#c3d2e0")),
    ]
    return s


def instruments() -> list[Shape]:
    brass, light = hex_color("#c8923a"), hex_color("#f0c878")
    s: list[Shape] = line(HANDLE, 1.7, 9.4, 11.0, 4.6, 19.0)
    s += line(HANDLE, 1.7, 9.4, 11.0, 14.2, 19.0)
    s.append(polygon(brass, 1.0, 11.0, 8.4, 6.6, 10.4, 10.2, 2.8, 14.2))
    s.append(polygon(light, 7.6, 6.2, 15.4, 1.2, 18.4, 6.6, 10.4, 11.2))
    s.append(polygon(hex_color("#a5ecf4"), 15.2, 0.6, 17.4, 0.4, 20.0, 5.6, 18.8, 7.2))
    return s


def clothes() -> list[Shape]:
    blue, dark = hex_color("#6f9bd0"), hex_color("#4a72a6")
    s: list[Shape] = [
        polygon(blue, 6.0, 1.6, 9.0, 3.4, 5.2, 10.6, 0.6, 8.4, 2.4, 3.6),
        polygon(dark, 14.0, 1.6, 11.0, 3.4, 14.8, 10.6, 19.4, 8.4, 17.6, 3.6),
        polygon(blue, 6.0, 1.6, 14.0, 1.6, 15.6, 18.6, 4.4, 18.6),
        polygon(hex_color("#f3e2bd"), 6.8, 1.6, 13.2, 1.6, 10.0, 5.8),
        RoundRect(4.8, 11.6, 10.4, 2.2, 0.0, hex_color("#8a5a34")),
        RoundRect(8.6, 11.2, 2.8, 3.0, 0.4, GOLD),
    ]
    return s


def engines() -> list[Shape]:
    red, light = hex_color("#b8483a"), hex_color("#e58468")
    s: list[Shape] = [
        RoundRect(3.6, 1.0, 3.2, 5.4, 0.6, STEEL_DARK),
        RoundRect(1.4, 5.2, 11.6, 10.6, 1.2, red),
        RoundRect(0.6, 15.6, 18.8, 3.2, 0.6, STEEL_DARK),
    ]
    for y in (6.8, 9.6, 12.4):
        s.append(RoundRect(1.4, y, 9.4, 1.4, 0.0, light))
    s.append(Ellipse(14.0, 10.6, 5.2, 5.2, STEEL_LIGHT))
    s.append(Ellipse(14.0, 10.6, 3.4, 3.4, hex_color("#3a4656")))
    s += line(STEEL_LIGHT, 1.2, 14.0, 6.8, 14.0, 14.4)
    s += line(STEEL_LIGHT, 1.2, 10.2, 10.6, 17.8, 10.6)
    return s


def nexus_cores() -> list[Shape]:
    s: list[Shape] = []
    for x, y, w, h in ((7.6, 0.2, 4.8, 19.6), (0.2, 7.6, 19.6, 4.8)):
        s.append(RoundRect(x, y, w, h, 0.8, GOLD))
    s.append(Ellipse(10.0, 10.0, 7.8, 7.8, STEEL_DARK))
    s.append(Ellipse(10.0, 10.0, 5.8, 5.8, hex_color("#5a2fae")))
    s.append(polygon(hex_color("#e6d2ff"), 10.0, 4.6, 13.4, 10.0, 10.0, 15.4, 6.6, 10.0))
    s.append(polygon(COLOR_WHITE, 10.0, 4.6, 10.0, 15.4, 6.6, 10.0))
    return s


def slag() -> list[Shape]:
    # A clinker, still hot inside.
    s: list[Shape] = [
        polygon(hex_color("#6b5f78"), 1.0, 17.6, 3.0, 10.6, 7.0, 8.6, 9.4, 3.0, 13.6, 4.6)
    ]
    s.append(polygon(hex_color("#6b5f78"), 1.0, 17.6, 13.6, 4.6, 15.4, 10.0, 19.0, 17.6))
    s.append(polygon(hex_color("#93869f"), 3.0, 10.6, 7.0, 8.6, 9.4, 3.0, 9.6, 8.8, 5.4, 12.6))
    s += line(hex_color("#ff8a2e"), 1.8, 12.2, 6.6, 10.4, 11.0, 13.4, 13.0, 11.6, 16.4)
    for x, y in ((5.4, 15.2), (16.0, 15.0)):
        s.append(Ellipse(x, y, 1.4, 1.1, hex_color("#3c3448")))
    return s


def sawdust() -> list[Shape]:
    s: list[Shape] = [
        mound(hex_color("#e3bd7a"), 0.6, 19.4, 7.0, 18.4),
        mound(hex_color("#f5dba6"), 4.0, 12.4, 8.4, 14.4),
    ]
    curl = hex_color("#c98f4a")
    s += line(curl, 1.7, 3.4, 5.6, 4.0, 2.8, 6.8, 2.6)
    s += line(curl, 1.7, 13.6, 2.0, 16.6, 2.6, 16.4, 5.6)
    s += line(curl, 1.7, 9.6, 3.6, 11.2, 4.8)
    return s


def manure() -> list[Shape]:
    brown, light = hex_color("#7a5232"), hex_color("#a67a4c")
    s: list[Shape] = line(hex_color("#d3a066"), 1.8, 18.0, 1.4, 11.6, 9.2)
    s += [
        RoundRect(1.4, 14.0, 17.2, 4.8, 2.4, brown),
        RoundRect(3.4, 10.4, 12.0, 4.6, 2.3, light),
        RoundRect(5.6, 7.0, 7.4, 4.4, 2.2, brown),
    ]
    s += line(light, 2.0, 8.4, 6.6, 9.6, 4.4, 8.4, 3.4)
    return s


def brandy() -> list[Shape]:
    amber, light = hex_color("#c8702a"), hex_color("#f2ae5a")
    return [
        RoundRect(7.8, 0.6, 4.4, 2.6, 0.6, hex_color("#8c2f45")),
        RoundRect(8.2, 2.6, 3.6, 5.0, 0.0, amber),
        RoundRect(4.2, 6.4, 11.6, 12.8, 3.0, amber),
        RoundRect(5.6, 8.4, 1.8, 8.6, 0.9, light),
        RoundRect(4.2, 10.4, 11.6, 5.4, 0.0, hex_color("#f5e6c4")),
        Ellipse(10.0, 13.1, 1.9, 1.9, hex_color("#8c2f45")),
    ]


def fizz() -> list[Shape]:
    s: list[Shape] = line(hex_color("#e0503c"), 1.6, 12.0, 8.0, 15.4, 0.8)
    s.append(polygon(hex_color("#5fd08a"), 3.4, 6.0, 16.6, 6.0, 14.6, 19.0, 5.4, 19.0))
    for x, r in ((5.0, 2.8), (10.0, 3.4), (15.0, 2.8)):
        s.append(Ellipse(x, 6.0, r, r * 0.9, COLOR_WHITE))
    for x, y, r in ((7.8, 11.4, 1.1), (11.8, 13.4, 1.3), (8.6, 16.2, 0.9)):
        s.append(Ellipse(x, y, r, r, hex_color("#e2ffec")))
    return s


def jewels() -> list[Shape]:
    s: list[Shape] = [
        Ellipse(10.0, 13.2, 6.4, 6.4, GOLD),
        Ellipse(10.0, 13.2, 4.3, 4.3, hex_color("#1d2733")),
        polygon(hex_color("#ff5f8f"), 5.2, 3.4, 7.4, 0.6, 12.6, 0.6, 14.8, 3.4, 10.0, 9.4),
        polygon(hex_color("#ffc0d3"), 5.2, 3.4, 7.4, 0.6, 10.0, 3.4),
        polygon(hex_color("#c02a5e"), 10.0, 3.4, 14.8, 3.4, 10.0, 9.4),
    ]
    return s


def maintenance_kits() -> list[Shape]:
    case, dark = hex_color("#4f8f98"), hex_color("#2f5d66")
    s: list[Shape] = [
        RoundRect(6.2, 1.8, 7.6, 5.0, 1.4, STEEL_LIGHT),
        RoundRect(8.0, 3.6, 4.0, 3.4, 0.4, hex_color("#1d2733")),
        RoundRect(0.8, 5.4, 18.4, 13.0, 1.6, case),
        RoundRect(0.8, 13.8, 18.4, 4.6, 1.6, dark),
        RoundRect(0.8, 9.0, 18.4, 1.4, 0.0, dark),
    ]
    _gear(s, 10.0, 12.0, 3.6, hex_color("#f0c878"), dark)
    return s


def paper() -> list[Shape]:
    sheet, ink = hex_color("#f3e6c4"), hex_color("#8a7a58")
    s: list[Shape] = [
        polygon(hex_color("#cdb98a"), 4.6, 1.6, 17.6, 1.6, 17.6, 18.8, 4.6, 18.8),
        polygon(sheet, 2.6, 0.8, 15.6, 0.8, 15.6, 17.4, 2.6, 17.4),
    ]
    for y, end in ((4.2, 13.4), (6.8, 12.0), (9.4, 13.4)):
        s += line(ink, 1.1, 4.8, y, end, y)
    s.append(polygon(hex_color("#a8323e"), 10.4, 14.0, 12.4, 14.0, 13.6, 19.6, 11.6, 18.2))
    s.append(Ellipse(10.8, 13.4, 2.7, 2.7, hex_color("#d8505c")))
    return s


def sample() -> list[Shape]:
    glass, wood = hex_color("#bfe9ee"), hex_color("#8a5a34")
    return [
        Ellipse(10.0, 8.6, 7.2, 7.8, glass),
        RoundRect(2.8, 8.6, 14.4, 7.0, 0.0, glass),
        polygon(hex_color("#3aa893"), 6.4, 15.6, 7.6, 7.6, 10.6, 4.4, 13.0, 8.8, 13.8, 15.6),
        polygon(hex_color("#8ff0d8"), 7.6, 7.6, 10.6, 4.4, 9.8, 15.6, 6.4, 15.6),
        RoundRect(1.2, 15.4, 17.6, 3.6, 1.0, wood),
        Ellipse(10.0, 1.2, 1.3, 1.2, wood),
    ]


def stormweed() -> list[Shape]:
    # Dark blades with a pod that glows, under a drop of rain.
    dark, light, pod = hex_color("#3d3566"), hex_color("#7d6fc4"), hex_color("#c9f06a")
    s: list[Shape] = []
    for tip, foot in ((2.4, 8.4), (17.6, 11.6), (6.2, 9.2), (14.0, 10.8)):
        color = dark if tip in (2.4, 17.6) else light
        top = 9.4 if tip in (2.4, 17.6) else 4.6
        s.append(polygon(color, tip, top, foot + 1.7, 14.0, foot + 0.9, 19.2, foot - 0.9, 19.2))
    s += line(light, 1.4, 10.0, 19.0, 10.0, 7.6)
    s += [Ellipse(10.0, 6.4, 3.0, 3.6, pod), Ellipse(9.2, 5.2, 1.0, 1.3, hex_color("#f3ffd0"))]
    s.append(Ellipse(4.6, 13.4, 1.7, 2.0, pod))
    s.append(Ellipse(15.6, 13.8, 1.7, 2.0, pod))
    return s


GOOD_SHAPES: dict[str, Callable[[], list[Shape]]] = {
    good.__name__: good
    for good in (
        stone,
        clay,
        coal,
        berries,
        meat,
        herbs,
        water,
        grain,
        fibre,
        ice,
        salt,
        sulphur,
        gas,
        petrified_wood,
        planks,
        bricks,
        cloth,
        rations,
        paste,
        tools,
        glass,
        bread,
        medicine,
        parts,
        steel,
        instruments,
        clothes,
        engines,
        nexus_cores,
        slag,
        sawdust,
        manure,
        brandy,
        fizz,
        jewels,
        maintenance_kits,
        paper,
        sample,
        stormweed,
    )
}
