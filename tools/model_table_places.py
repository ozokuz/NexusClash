"""The models of Glades, Map events and neutral peoples: glades, events and peoples.blend.

Each keeps the size and place it is authored in. tools/model_table.py takes them into its MODELS.
"""

from __future__ import annotations

from model_fit import Model, building, prop

EVENTS = "World/Events"
GLADES = "World/Glades"


def props(faction: str, folder: str, widths: dict[str, float]) -> tuple[Model, ...]:
    """Things nobody owns, by name: the most each may measure."""
    return tuple(
        prop(f"{faction}_{name}", f"{folder}/{name}", widest) for name, widest in widths.items()
    )


PLACES: tuple[Model, ...] = (
    *props("events", f"{EVENTS}/Ground", {"ground": 8}),
    *props(
        "events",
        f"{EVENTS}/LongBarge",
        {"barge": 7.3, "barge_crane": 2.9, "barge_sign": 0.9, "barge_basin": 7.8, "jetty": 6.7},
    ),
    building("events_barge_crate", f"{EVENTS}/LongBarge/barge_crate", 1),
    *props(
        "glades",
        f"{GLADES}/Covers",
        {f"{cover}_{look}": 1.7 for cover in ("thicket", "rockfall") for look in "abc"}
        | {"rockfall_rest": 1},
    ),
    *props(
        "glades",
        f"{GLADES}/Stones",
        {"standing_stone_a": 1, "standing_stone_b": 1, "standing_stone_fallen": 2},
    ),
    building("glades_camp", f"{GLADES}/Camp/camp", 2),
    *props("glades", f"{GLADES}/Camp", {"camp_fire": 1}),
    *props(
        "glades",
        f"{GLADES}/WarmStove",
        {"warm_stove": 4, "warm_stove_roof": 4, "warm_stove_washing": 2},
    ),
)
