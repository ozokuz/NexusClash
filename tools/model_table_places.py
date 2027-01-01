"""The models of Glades, events, peoples and wildlife, each in the .blend file of its name.

Each keeps the size and place it is authored in. tools/model_table.py takes them into its MODELS.
"""

from __future__ import annotations

from model_fit import UNIT_WIDTH, Model, building, prop

EVENTS = "World/Events"
PEOPLES = "World/Peoples"
GLADES = "World/Glades"
WILDLIFE = "World/Wildlife"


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


def people(
    faction: str, folder: str, *names: str, width: float = UNIT_WIDTH, reach: float = UNIT_WIDTH / 2
) -> tuple[Model, ...]:
    """Who belongs to no Side and is the size of a Unit in play, whatever a creature's gear is."""
    return tuple(
        Model(
            f"{faction}_{name}",
            f"{folder}/{name}",
            width,
            has_side_color=False,
            body_reach=reach,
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
        {
            "pack_beast_legs_a": 0.7,
            "pack_beast_legs_b": 0.7,
            "pack_beast_load": 0.9,
            "feed_bowl": 1,
        },
    ),
    *people("events", f"{EVENTS}/PackTrain", "pack_beast"),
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
        {"mosshorn_legs_a": 2, "mosshorn_legs_b": 2, "herd_fence": 1.1},
    ),
    *people("glades", f"{GLADES}/QuietHerd", "mosshorn"),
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
        {"lamp_mother_legs_a": 3, "lamp_mother_legs_b": 3}
        | {"mother_nest": 2.9, "mother_egg": 1, "mother_track": 1.6},
    ),
    *people("glades", f"{GLADES}/LampMother", "lamp_mother"),
    *owned("glades", f"{GLADES}/LampMother", {"mother_lamp": 1.6}),
    *props(
        "glades",
        f"{GLADES}/Weaver",
        {"weaver_legs_a": 3, "weaver_legs_b": 3}
        | {"web_trees": 6.4, "web_threads": 4.2, "cocoon": 1},
    ),
    *people("glades", f"{GLADES}/Weaver", "weaver"),
    *props(
        "glades",
        f"{GLADES}/OldFoundry",
        {"old_foundry": 4, "foundry_plates": 1.5, "foundry_burst": 4},
    ),
    *props(
        "glades",
        f"{GLADES}/PennedStorm",
        {"storm_floor": 3.6, "storm_mast": 1.4, "storm_bolt": 1, "storm_crystals": 2},
    ),
    *people("glades", f"{GLADES}/PennedStorm", "storm_cloud"),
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

FORBIDDEN_GLADES: tuple[Model, ...] = (
    *props(
        "glades",
        f"{GLADES}/OldShoulder",
        {"giant_asleep": 7.4, "giant_crystals": 1.6, "giant_ladder": 1.6, "giant": 6.2}
        | {"giant_legs_a": 3.6, "giant_legs_b": 3.6},
    ),
    *owned("glades", f"{GLADES}/OldShoulder", {"giant_chains": 6}),
    *props(
        "glades",
        f"{GLADES}/ChainedStar",
        {"star": 2.2, "star_rings": 2.2, "star_cold": 1, "star_anchor": 1.1}
        | {"star_chain": 5.6, "star_chain_loose": 4.4, "star_ground": 8},
    ),
    *props(
        "glades",
        f"{GLADES}/KnockingDoor",
        {"knocking_door_rock": 5.5, "knocking_door": 2.4, "door_lock": 1}
        | {"warden_legs_a": 1, "warden_legs_b": 1},
    ),
    *owned("glades", f"{GLADES}/KnockingDoor", {"door_weld": 2.5}),
    *people("glades", f"{GLADES}/KnockingDoor", "husk", "prisoner", "warden"),
    *props(
        "glades",
        f"{GLADES}/LaterClock",
        {"later_clock": 4, "later_hand_long": 1, "later_hand_short": 1, "later_time": 2.1},
    ),
    *people("glades", f"{GLADES}/LaterClock", "old_worker"),
    *props("glades", f"{GLADES}/GreenHeart", {"green_heart_cage": 3.4, "green_heart": 1.1}),
    *props(
        "glades",
        f"{GLADES}/EmptyCourt",
        {"court_floor": 4, "court_chair": 1, "juror": 1}
        | {f"juror_head_{look}": 1 for look in "abc"},
    ),
    *props(
        "glades",
        f"{GLADES}/Ruins",
        {"nail": 3, "nail_clouds": 3.8, "mould": 2.8, "road_lamp": 1},
    ),
    *owned("glades", f"{GLADES}/Ruins", {"deep_cellar": 3.7}),
    *props(
        "glades",
        f"{GLADES}/Relics",
        {"relic_stand": 1, "honest_bell": 1, "honest_bell_cloth": 1, "slow_hour": 1}
        | {"pocket_star": 1, "relic_scorch": 2.1},
    ),
    *owned("glades", f"{GLADES}/Relics", {"empty_coat": 1.2}),
)

LONG_EVENTS: tuple[Model, ...] = (
    *props("events", f"{EVENTS}/Keep", {"keep": 5.8}),
    *owned("events", f"{EVENTS}/Keep", {"keep_flag": 1.7}),
    *people(
        "events",
        f"{EVENTS}/People",
        *("bandit", "paymaster", "pay_guard", "refugee_a", "refugee_b"),
    ),
    *people("events", f"{EVENTS}/Colossus", "colossus"),
    *people("events", f"{EVENTS}/WalkingOak", "walking_oak"),
    *people("events", f"{EVENTS}/BoarYear", "boar"),
    *people("events", f"{EVENTS}/Paymaster", "pay_wagon"),
    *props("events", f"{EVENTS}/Paymaster", {"pay_chest": 1}),
    *props("events", f"{EVENTS}/ChampionsRing", {"ring_rope": 7.2}),
    *props("events", f"{EVENTS}/Refugees", {"handcart": 1.8, "refugee_tent": 2}),
    *props("events", f"{EVENTS}/QuestionMachine", {"question_machine": 4, "machine_jam": 1}),
    *props("events", f"{EVENTS}/TruceFair", {f"white_stone_{look}": 1 for look in "abc"}),
    *owned("events", f"{EVENTS}/TruceFair", {"fair_stall": 2.1}),
    *props("events", f"{EVENTS}/TruceFair", {"trader_stall": 2.1}),
    *props(
        "events",
        f"{EVENTS}/Dam",
        {"dam": 8.4, "dam_lake": 6.9, "dam_crack": 3.4, "dam_broken": 8.4, "flood_mud": 1},
    ),
    *owned("events", f"{EVENTS}/Dam", {"dam_scaffold": 1.4}),
    *props("events", f"{EVENTS}/TwoKeys", {"vault": 5, "vault_door": 1.6, "key_post": 1.2}),
    *owned("events", f"{EVENTS}/TwoKeys", {"vault_key": 1}),
    *props(
        "events",
        f"{EVENTS}/RoadEater",
        {"road_eater": 5, "eater_hole": 4, "eater_ore": 2.1, "road_crack": 1.2},
    ),
    *owned("events", f"{EVENTS}/RoadEater", {"war_drum": 1.7}),
    *props(
        "events",
        f"{EVENTS}/Colossus",
        {"colossus_stalled": 5, "colossus_legs_a": 3, "colossus_legs_b": 3}
        | {"colossus_ladder": 1, "colossus_wreck": 6.4},
    ),
    *props(
        "events",
        f"{EVENTS}/WalkingOak",
        {"walking_oak_legs_a": 5, "walking_oak_legs_b": 4, "oak_felled": 6.8},
    ),
    *props(
        "events",
        f"{EVENTS}/BoarYear",
        {"boar_legs_a": 1, "boar_legs_b": 1, "eaten_field": 1},
    ),
    *props(
        "events",
        f"{EVENTS}/SingingSeam",
        {"seam_base": 4.6, "seam_crystal": 1, "seam_crack": 1.2, "seam_dust": 3.6},
    ),
)

NEUTRAL_PEOPLES: tuple[Model, ...] = (
    *owned("peoples", f"{PEOPLES}/Flags", {"flag_pole": 1.1}),
    *props(
        "peoples",
        f"{PEOPLES}/Flags",
        {
            f"emblem_{name}": 1
            for name in (
                *("long_wicks", "moth_abbey", "dry_ferry"),
                *("slow_court", "retired_regiment", "unpacked_circus"),
            )
        },
    ),
    *props("peoples", f"{PEOPLES}/LongWicks", {"wick_hut": 3.3}),
    *owned("peoples", f"{PEOPLES}/LongWicks", {"wick_lamp": 1}),
    *props("peoples", f"{PEOPLES}/MothAbbey", {"moth_abbey": 5}),
    *props(
        "peoples",
        f"{PEOPLES}/DryFerry",
        {"ferry_boat": 4.5, "ferry_goods": 1.4, "ferry_landing": 3.1}
        | {"river_bed_a": 1.1, "river_bed_b": 1.1, "river_water": 1},
    ),
    *props(
        "peoples",
        f"{PEOPLES}/SlowCourt",
        {"judge": 2.2, "judge_head_wig": 1, "judge_head": 1, "judge_hammer": 1, "court_bird": 1},
    ),
    *props(
        "peoples",
        f"{PEOPLES}/RetiredRegiment",
        {"old_colonel": 1.4, "bean_swords": 1.2, "regiment_yard": 2, "regiment_house": 3},
    ),
    *props(
        "peoples",
        f"{PEOPLES}/UnpackedCircus",
        {"circus_stage": 4, "circus_ball": 1, "circus_wagon": 4.7, "circus_star": 1},
    ),
    *people("peoples", f"{PEOPLES}/DryFerry", "ferryman", "ferry_lighter"),
    *people("peoples", f"{PEOPLES}/LongWicks", "long_wick"),
    *people("peoples", f"{PEOPLES}/MothAbbey", "moth_monk"),
    *people("peoples", f"{PEOPLES}/RetiredRegiment", "veteran"),
    *people("peoples", f"{PEOPLES}/UnpackedCircus", "ringmaster", "acrobat"),
)

EVENT_CHAINS: tuple[Model, ...] = (
    *props(
        "peoples",
        f"{EVENTS}/TheEgg",
        {"egg_ropes": 4.2, "egg_crater": 5.4, "egg_shell": 4, "mother_scale": 1.6}
        | {"egg_child_legs_a": 1.6, "egg_child_legs_b": 1.6}
        | {"egg_mother_legs_a": 5, "egg_mother_legs_b": 5},
    ),
    *people("peoples", f"{EVENTS}/TheEgg", "egg", "egg_child", "egg_mother"),
    *people("peoples", f"{EVENTS}/TheHeir", "heir", "old_nurse", "envoy"),
    *people("peoples", f"{EVENTS}/TheHeir", "heir_hen", width=0.3, reach=0.17),
    *props(
        "peoples",
        f"{EVENTS}/TheHeir",
        {"heir_suitcase": 1, "title_shop": 2, "paper_crown": 1},
    ),
    *people("peoples", f"{EVENTS}/TheCompany", "company_agent"),
    *props(
        "peoples",
        f"{EVENTS}/TheCompany",
        {"company_table": 1.6, "company_shop": 2, "company_workshop": 4}
        | {"plot_corner": 1.6, "plot_sign": 1},
    ),
)

WILD: tuple[Model, ...] = (
    *people("wildlife", f"{WILDLIFE}/Forest", "deer"),
    *props("wildlife", f"{WILDLIFE}/Forest", {"deer_legs_a": 1, "deer_legs_b": 1}),
    *people("wildlife", f"{WILDLIFE}/Mineral", "stone_grazer"),
    *props("wildlife", f"{WILDLIFE}/Mineral", {"stone_grazer_legs_a": 1, "stone_grazer_legs_b": 1}),
    *props(
        "wildlife",
        "World/Places/PetrifiedGrove",
        {f"grove_{look}": 2 for look in ("standing", "broken", "fallen")},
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
    *FORBIDDEN_GLADES,
    *LONG_EVENTS,
    *NEUTRAL_PEOPLES,
    *EVENT_CHAINS,
    *WILD,
)
