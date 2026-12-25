"""The flat shapes that the UI icons are drawn with, in a box of 20 by 20 with y pointing down."""

from __future__ import annotations

import math
from dataclasses import dataclass
from typing import Protocol

Color = tuple[float, float, float]


def rgb(r: int, g: int, b: int) -> Color:
    return (r / 255.0, g / 255.0, b / 255.0)


def hex_color(code: str) -> Color:
    code = code.lstrip("#")
    return rgb(int(code[0:2], 16), int(code[2:4], 16), int(code[4:6], 16))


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


def line(color: Color, width: float, *xy: float) -> list[Shape]:
    """A line of `width` through the given points, with round ends and corners."""
    points = [(xy[i], xy[i + 1]) for i in range(0, len(xy), 2)]
    r = width / 2.0
    shapes: list[Shape] = [Ellipse(x, y, r, r, color) for x, y in points]
    for (ax, ay), (bx, by) in zip(points, points[1:], strict=False):
        length = math.hypot(bx - ax, by - ay)
        nx, ny = (ay - by) / length * r, (bx - ax) / length * r
        shapes.append(
            polygon(color, ax + nx, ay + ny, bx + nx, by + ny, bx - nx, by - ny, ax - nx, ay - ny)
        )
    return shapes
