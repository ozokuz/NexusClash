"""How a model is fitted to the game, for the tables of tools/export_models.py."""

from __future__ import annotations

from dataclasses import dataclass

UNIT_WIDTH = 0.5
HERO_WIDTH = 0.75
# What the art of a Deposit covers. Its scene scales that to its footprint (Deposit.ArtFootprint).
DEPOSIT_WIDTH = 1.3

Point = tuple[float, float, float]


@dataclass(frozen=True)
class Model:
    """One model: its object in the .blend, where it goes, and how it is fitted."""

    source: str
    target: str
    # The most it may measure along x and along y, in metres, without a
    # Unit's gear and a Turret's head, whose barrels may stick out.
    widest: float
    has_side_color: bool = True
    # It is scaled until its longer side is this long, in metres, and centred on its footprint
    # unless its head turns; None keeps its size and place.
    longest_side: float | None = None
    # A Unit's or Hero's parts that reach no further from its middle, in metres as authored, are its
    # body, which is shrunk to `widest` if it is wider; the others are its arms and gear.
    body_reach: float | None = None
    # True when a body slimmer than `widest` grows to it.
    grows: bool = False
    # Parts whose lowest point lies above this height, in metres as authored, are the turning head.
    head_above: float | None = None
    # The .blend it is in when that isn't its Faction's, from docs/ideas.
    blend: str | None = None
    # Where in its picture the model is, when that shows more, as boxes from corner to corner in
    # metres as authored: of its loose parts, those whose middle lies in one of them are exported.
    keeps: tuple[tuple[Point, Point], ...] = ()

    @property
    def faction(self) -> str:
        return self.source.partition("_")[0]


def unit(source: str, target: str) -> Model:
    """A Unit in its own size; what reaches past the width of one (ADR 0016) is its gear."""
    return Model(source, target, UNIT_WIDTH, body_reach=UNIT_WIDTH / 2)


def hero(source: str, target: str, body_reach: float, grows: bool = False) -> Model:
    """A Hero, whose body is shrunk to the width of one if it is wider (ADR 0019)."""
    return Model(source, target, HERO_WIDTH, body_reach=body_reach, grows=grows)


def building(
    source: str,
    target: str,
    cells: int,
    longest_side: float | None = None,
    head_above: float | None = None,
) -> Model:
    """A building on `cells` by `cells`. Without `longest_side` it keeps the size it has."""
    return Model(source, target, cells, longest_side=longest_side, head_above=head_above)


def prop(source: str, target: str, widest: float = 2.0) -> Model:
    """A thing that belongs to no Side, so that it has no part in a Side's colour."""
    return Model(source, target, widest, has_side_color=False)
