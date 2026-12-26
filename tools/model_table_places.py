"""The models of Glades, Map events and neutral peoples: glades, events and peoples.blend.

Each keeps the size and place it is authored in. tools/model_table.py takes them into its MODELS.
"""

from __future__ import annotations

from model_fit import UNIT_WIDTH, Model, building, prop

EVENTS = "World/Events"
GLADES = "World/Glades"


def props(faction: str, folder: str, widths: dict[str, float]) -> tuple[Model, ...]:
    """Things nobody owns, by name: the most each may measure."""
    return tuple(
        prop(f"{faction}_{name}", f"{folder}/{name}", widest) for name, widest in widths.items()
    )


def owned(faction: str, folder: str, widths: dict[str, float]) -> tuple[Model, ...]:
    """Things with a part in the colour of the Side that uses them."""
    return tuple(
        Model(f"{faction}_{name}", f"{folder}/{name}", widest) for name, widest in widths.items()
    )


def people(faction: str, folder: str, *names: str) -> tuple[Model, ...]:
    """Who belongs to no Side and is the size of a Unit."""
    return tuple(
        Model(
            f"{faction}_{name}",
            f"{folder}/{name}",
            UNIT_WIDTH,
            has_side_color=False,
            body_reach=UNIT_WIDTH / 2,
        )
        for name in names
    )


SHORT_EVENTS: tuple[Model, ...] = (
    *people("events", f"{EVENTS}/People", "auditor", "surveyor", "clerk"),
    *owned("events", f"{EVENTS}/Survey", {"claim_stake": 1}),
    *props("events", f"{EVENTS}/Survey", {"surveyor_tripod": 1}),
    *props(
        "events",
        f"{EVENTS}/LockedCrate",
        {"crate_gallows": 3, "crate_sealed": 2, "crate_opened": 2.4},
    ),
    *props("events", f"{EVENTS}/Tender", {"tender_table": 2.2}),
    *props(
        "events",
        f"{EVENTS}/Bridge",
        {"bridge_half": 4.1, "bridge_rest": 4.5, "bridge_blocks": 2, "bridge_bar": 6.3}
        | {"paid_board": 2},
    ),
    *owned("events", f"{EVENTS}/Bridge", {"bridge_gate": 5, "paid_bar": 2.3}),
    *props("events", f"{EVENTS}/Pact", {"pact_frame": 3, "pact_bell": 1, "pact_rope": 2.1}),
    *owned("events", f"{EVENTS}/Pact", {"pact_post": 1}),
    *props(
        "events",
        f"{EVENTS}/PackTrain",
        {"pack_beast": 2.4, "pack_beast_legs_a": 1.4, "pack_beast_legs_b": 1.4}
        | {"pack_beast_load": 1.6, "feed_bowl": 1},
    ),
    *props("events", f"{EVENTS}/Exhibition", {"exhibition_stage": 5, "medal": 1}),
    *owned("events", f"{EVENTS}/Exhibition", {"exhibition_table": 1, "exhibition_cloth": 1}),
    *props(
        "events",
        f"{EVENTS}/Warehouse",
        {"warehouse": 6, "warehouse_burnt": 6, "warehouse_crate": 1, "fire": 1, "well": 2},
    ),
)

QUIET_GLADES: tuple[Model, ...] = (
    *props(
        "glades",
        f"{GLADES}/Covers",
        {f"salt_crust_{look}": 1 for look in ("a", "b", "c", "broken")}
        | {f"old_wall_{look}": 1.3 for look in ("a", "b", "c", "rest")}
        | {"salt_spire": 1.1, "old_wall_gate": 3.1, "old_wall_leaf": 1.1},
    ),
    *props("glades", f"{GLADES}/StuckMerchant", {"merchant_wagon": 4.2, "merchant_goods": 2.4}),
    *people("glades", f"{GLADES}/StuckMerchant", "merchant"),
    *props("glades", f"{GLADES}/KettleSpring", {"kettle_spring": 4.3, "kettle_spring_water": 4}),
    *owned("glades", f"{GLADES}/KettleSpring", {"kettle_pipe": 2.2, "kettle_bathhouse": 3}),
    *props(
        "glades",
        f"{GLADES}/QuietHerd",
        {"mosshorn": 3.9, "mosshorn_legs_a": 2, "mosshorn_legs_b": 2, "herd_fence": 1.1},
    ),
    *props(
        "glades",
        f"{GLADES}/StarFloor",
        {"star_floor": 4, "star_floor_brass": 3.6, "star_floor_instrument": 1.6},
    ),
    *props(
        "glades",
        f"{GLADES}/Orchard",
        {"old_bush_a": 1, "old_bush_b": 1, "orchard_marker": 1},
    ),
)

PERILOUS_GLADES: tuple[Model, ...] = (
    *props(
        "glades",
        f"{GLADES}/LampMother",
        {"lamp_mother": 4.6, "lamp_mother_legs_a": 3, "lamp_mother_legs_b": 3}
        | {"mother_nest": 2.9, "mother_egg": 1, "mother_track": 1.6},
    ),
    *owned("glades", f"{GLADES}/LampMother", {"mother_lamp": 1.6}),
    *props(
        "glades",
        f"{GLADES}/Weaver",
        {"weaver": 2.8, "weaver_legs_a": 3, "weaver_legs_b": 3}
        | {"web_trees": 6.4, "web_threads": 4.2, "cocoon": 1},
    ),
    *props(
        "glades",
        f"{GLADES}/OldFoundry",
        {"old_foundry": 4, "foundry_plates": 1.5, "foundry_burst": 4},
    ),
    *props(
        "glades",
        f"{GLADES}/PennedStorm",
        {"storm_floor": 3.6, "storm_mast": 1.4, "storm_cloud": 2, "storm_bolt": 1}
        | {"storm_crystals": 2},
    ),
    *owned("glades", f"{GLADES}/PennedStorm", {"storm_ground": 1.6}),
    *props(
        "glades",
        f"{GLADES}/RollCall",
        {"grave": 1.1, "grave_open": 1.1, "roll_frame": 1.5, "roll_bell": 1, "roll_list": 1},
    ),
    *people("glades", f"{GLADES}/RollCall", "standing_dead"),
    *props(
        "glades",
        f"{GLADES}/MushroomChoir",
        {"mushroom_choir": 3.4, "choir_burnt": 3.2, "choir_herbs": 1},
    ),
    *people("glades", f"{GLADES}/MushroomChoir", "sleeper"),
    *props("glades", f"{GLADES}/TollKing", {"toll_gate": 3.4, "toll_bars": 1.5, "toll_throne": 2}),
    *people("glades", f"{GLADES}/TollKing", "king", "king_subject"),
    *props("glades", f"{GLADES}/AnsweringWell", {"answering_well": 2.3, "well_lid": 1.5}),
    *owned("glades", f"{GLADES}/AnsweringWell", {"well_hat": 1}),
    *props(
        "glades",
        f"{GLADES}/CourierShip",
        {"courier_ship": 6.1, "courier_engine": 1, "courier_cargo": 1},
    ),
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
    *SHORT_EVENTS,
    *QUIET_GLADES,
    *PERILOUS_GLADES,
)
