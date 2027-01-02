"""Every model that tools/export_models.py exports, and how each is fitted to the game.

A Faction's models are in docs/ideas/concept-art/<faction>.blend, one object each, whose name starts
with the Faction's. deposits.blend holds most Deposits, mineral.blend the Obstacles of the Mineral
Planet, land.blend Wood, Ore, Crystal and what lies and grows on the land of both worlds,
production.blend the production buildings all Factions share, logistics.blend what Long Combined
hauls and powers with, colony.blend what its people live by and research.blend what it studies with
and what its technologies build, which are nobody's. tiers.blend holds the HQs of its four Tiers,
shared.blend the Stations, sites and piles of every Faction. What Glades, Map events and neutral
peoples are made of is in model_table_places.py. A model from another .blend names that file. Add a
line per model to MODELS; its target is relative to src/NexusClash.Game/Game, without the ending.
"""

from __future__ import annotations

from collections.abc import Sequence

from model_fit import DEPOSIT_WIDTH, Model, building, hero, prop, unit
from model_table_places import PLACES, people

__all__ = ("DEPOSIT_WIDTH", "MODELS", "Model", "building", "chosen", "hero", "prop", "unit")

MODELS: tuple[Model, ...] = (
    Model(
        "exchange",
        "World/Exchange/exchange",
        6,
        has_side_color=False,
        longest_side=5.8,
        blend="modes/art/short-economy/blend/exchange.blend",
    ),
    Model(
        "claim_stake",
        "World/Stakes/claim_stake",
        2,
        longest_side=1.6,
        blend="modes/art/short-economy/blend/claim_stake.blend",
        keeps=(((-0.75, -0.6, 0.5), (0.9, -0.2, 3.0)),),  # the post with its flag and sign
    ),
    Model(
        "claim_stake",
        "World/Stakes/claim_peg",
        1,
        longest_side=0.2,
        blend="modes/art/short-economy/blend/claim_stake.blend",
        keeps=(((-1.8, -1.4, 0.2), (-1.6, -1.2, 0.7)),),
    ),
    Model(
        "warehouse",
        "Entities/Buildings/Warehouse/warehouse",
        4,
        longest_side=3.8,
        blend="modes/art/short-economy/blend/warehouse.blend",
        # Without its Worker, the cart and the crate on the hoist, which stand in front.
        keeps=(((-4.0, -1.5, 0.0), (4.0, 3.0, 5.0)), ((-3.0, -1.9, 2.3), (3.0, -1.5, 4.0))),
    ),
    Model(
        "depot",
        "Entities/Buildings/Depot/depot",
        4,
        longest_side=3.8,
        blend="modes/art/long-combined/blend/depot.blend",
        # Without the ground, the two people, the crane and its crates in front:
        # the store, its signs and its ramp.
        keeps=(
            ((-3.2, -1.2, 0.1), (3.2, 3.0, 5.0)),
            ((-2.3, -1.47, 0.4), (2.3, -1.2, 0.56)),
            ((0.1, -2.0, 0.3), (0.13, -1.9, 0.4)),
        ),
    ),
    # The pier and the skyship keep their size and place, so that they fit together.
    Model(
        "trader_skyship",
        "World/Traders/trader_landing",
        8,
        has_side_color=False,
        blend="modes/art/short-economy/blend/trader_skyship.blend",
        # The pier with its ladder, the crates below and the crane, without the two who trade on it.
        keeps=(((-3.0, -2.7, -0.1), (4.0, -0.45, 1.7)), ((-2.2, -1.9, 1.7), (0.1, -0.5, 4.2))),
    ),
    Model(
        "trader_skyship",
        "World/Traders/trader_skyship",
        8,
        has_side_color=False,
        blend="modes/art/short-economy/blend/trader_skyship.blend",
        keeps=(((-4.0, -0.3, 0.9), (4.0, 3.0, 6.0)),),
    ),
    Model(
        "contract_board",
        "World/Exchange/contract_board",
        2,
        has_side_color=False,
        longest_side=2.0,
        blend="modes/art/short-economy/blend/contract_board.blend",
        # Without the Side that signs and its seal.
        keeps=(
            ((-2.0, -0.15, -0.1), (0.1, 1.0, 3.0)),
            ((0.25, -0.15, -0.1), (2.0, 1.0, 3.0)),
            ((-1.4, -0.35, 1.7), (-1.0, 0.0, 2.2)),
        ),
    ),
    Model(
        "auction_house",
        "World/Exchange/auction_house",
        3,
        has_side_color=False,
        longest_side=2.4,
        blend="modes/art/short-economy/blend/auction_house.blend",
        # Without the one who sells behind the desk and the one who bids at the bench.
        keeps=(
            ((-3.0, -1.2, 0.0), (3.0, 3.0, 0.25)),
            ((-3.0, -0.35, 0.0), (3.0, 3.0, 6.0)),
            ((-0.6, -1.2, 0.0), (3.0, 3.0, 6.0)),
            ((-3.0, -1.2, 0.0), (-1.4, 3.0, 6.0)),
            ((-3.0, -1.2, 2.0), (3.0, 3.0, 6.0)),
            ((-1.2, -1.2, 0.5), (-0.7, -0.75, 0.7)),
        ),
    ),
    Model(
        "back_market",
        "World/Exchange/back_market",
        2,
        has_side_color=False,
        longest_side=2.0,
        blend="modes/art/short-economy/blend/back_market.blend",
    ),
    Model(
        "back_market",
        "Cards/Props/lantern",
        1,
        has_side_color=False,
        longest_side=0.35,
        blend="modes/art/short-economy/blend/back_market.blend",
        keeps=(((-1.2, -1.2, 1.7), (-0.7, -0.7, 2.38)),),  # the amber lantern under the awning
    ),
    Model(
        "building_on_strike",
        "Cards/Props/pickets",
        4,
        has_side_color=False,
        longest_side=3.0,
        blend="modes/art/short-economy/blend/building_on_strike.blend",
        # The people with their signs, left and right of the brazier.
        keeps=(((-2.4, -2.6, 0.0), (0.2, -1.0, 3.0)), ((0.9, -2.2, 0.0), (3.0, -0.55, 3.0))),
    ),
    Model(
        "building_on_strike",
        "Cards/Props/brazier",
        1,
        has_side_color=False,
        longest_side=0.45,
        blend="modes/art/short-economy/blend/building_on_strike.blend",
        keeps=(((0.21, -2.7, 0.0), (0.85, -1.95, 1.4)),),
    ),
    Model(
        "scheme_tells",
        "Cards/Props/painted_crates",
        2,
        has_side_color=False,
        longest_side=1.6,
        blend="modes/art/short-economy/blend/scheme_tells.blend",
        keeps=(((-3.3, -1.0, -0.1), (-1.0, 1.0, 2.0)),),
    ),
    Model(
        "scheme_tells",
        "Cards/Props/straw",
        2,
        has_side_color=False,
        longest_side=1.2,
        blend="modes/art/short-economy/blend/scheme_tells.blend",
        keeps=(((-0.9, -1.0, -0.1), (0.9, 1.0, 2.0)),),
    ),
    Model(
        "scheme_tells",
        "Cards/Props/reading_desk",
        1,
        has_side_color=False,
        longest_side=0.95,
        blend="modes/art/short-economy/blend/scheme_tells.blend",
        keeps=(((1.4, -1.0, -0.1), (2.9, 1.0, 2.0)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/forged_stake",
        1,
        has_side_color=False,
        longest_side=0.85,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((-7.6, -1.0, -0.1), (-6.3, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/toll_gate",
        3,
        has_side_color=False,
        longest_side=2.9,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((-5.65, -1.2, -0.1), (-2.6, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/inspector_hat",
        1,
        has_side_color=False,
        longest_side=0.75,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((-2.2, -1.0, -0.1), (-0.9, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/closed_window",
        2,
        has_side_color=False,
        longest_side=1.5,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((-0.5, -1.2, -0.1), (1.4, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/brass_plate",
        1,
        has_side_color=False,
        longest_side=0.72,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((1.6, -1.0, -0.1), (2.6, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/night_lamps",
        2,
        has_side_color=False,
        longest_side=2.0,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((3.0, -1.0, -0.1), (5.6, 1.0, 2.8)),),
    ),
    Model(
        "later_tells",
        "Cards/Props/bunting",
        3,
        has_side_color=False,
        longest_side=2.3,
        blend="modes/art/short-economy/blend/later_tells.blend",
        keeps=(((5.9, -1.0, -0.1), (8.9, 1.0, 2.8)),),
    ),
    Model(
        "brokers_office",
        "Entities/Buildings/BrokersOffice/brokers_office",
        3,
        longest_side=2.8,
        blend="modes/art/short-economy/blend/brokers_office.blend",
        # The house, its balcony and the ticker machine, without the people and the notices.
        keeps=(
            ((-1.4, -0.62, 0.0), (1.4, 1.5, 5.1)),
            ((-1.25, -1.1, 1.7), (1.25, -0.62, 2.22)),
            ((-1.25, -1.4, 2.2), (1.25, -1.1, 2.7)),
            ((-1.25, -1.1, 2.2), (-1.0, -0.62, 2.7)),
            ((1.0, -1.1, 2.2), (1.25, -0.62, 2.7)),
            ((0.25, -1.25, 0.1), (0.75, -0.8, 1.1)),
        ),
    ),
    Model(
        "covered",
        "Cards/Props/cover",
        2,
        has_side_color=False,
        longest_side=1.9,
        blend="modes/art/short-economy/blend/covered.blend",
    ),
    hero("clankers_foreman_01", "Heroes/Foreman01/foreman_01", body_reach=0.42),
    hero("clankers_bulwark", "Heroes/Bulwark/bulwark", body_reach=0.5),
    building("clankers_switch_room", "Heroes/SwitchRoom/switch_room", 4, 3.8),
    building("clankers_blast_dock", "Heroes/BlastDock/blast_dock", 4, 3.8),
    building("clankers_drop_turret", "Heroes/FieldTurret/field_turret", 2, 1.6, head_above=0.45),
    # From roster_clankers.py.
    building("clankers_hq", "Entities/Buildings/Hq/hq", 4),
    building("clankers_robot_factory", "Entities/Buildings/RobotFactory/robot_factory", 4),
    building("clankers_metal_factory", "Entities/Buildings/MetalFactory/metal_factory", 4),
    building(
        "clankers_munitions_factory", "Entities/Buildings/MunitionsFactory/munitions_factory", 4
    ),
    building("clankers_turret", "Entities/Buildings/Turret/turret", 2, head_above=1.08),
    unit("clankers_worker", "Entities/Units/Worker/worker"),
    unit("clankers_combat_robot", "Entities/Units/CombatRobot/combat_robot"),
    hero("elarans_captain_maren", "Heroes/MarenVale/maren_vale", body_reach=0.36),
    hero("elarans_archmage_ysolde", "Heroes/YsoldeTarn/ysolde_tarn", body_reach=0.36),
    building("elarans_captains_quarters", "Heroes/CaptainsQuarters/captains_quarters", 4, 3.8),
    building("elarans_mana_spire", "Heroes/ManaSpire/mana_spire", 4, 3.8),
    # From roster_elarans.py.
    building("elarans_hq", "Entities/Buildings/ElaranHq/elaran_hq", 4),
    building("elarans_house", "Entities/Buildings/House/house", 3),
    building("elarans_house_roof", "Entities/Buildings/House/house_roof", 3),
    prop("elarans_house_chimney", "Entities/Buildings/House/house_chimney"),
    building("elarans_house_upper_floor", "Entities/Buildings/House/house_upper_floor", 3),
    prop("elarans_house_stove", "Entities/Buildings/House/house_stove", widest=3.05),
    building("elarans_barracks", "Entities/Buildings/Barracks/barracks", 4),
    building("elarans_smelter", "Entities/Buildings/Smelter/smelter", 4),
    building("elarans_well", "Entities/Buildings/ManaWell/mana_well", 4),
    building(
        "elarans_arcane_tower", "Entities/Buildings/ArcaneTower/arcane_tower", 2, head_above=2.6
    ),
    unit("elarans_worker", "Entities/Units/HumanWorker/human_worker"),
    unit("elarans_guard", "Entities/Units/Guard/guard"),
    unit("elarans_mage", "Entities/Units/Mage/mage"),
    unit("snaggletooths_worker", "Entities/Units/GoblinWorker/goblin_worker"),
    unit("snaggletooths_stabber", "Entities/Units/Stabber/stabber"),
    unit("snaggletooths_boomer", "Entities/Units/Boomer/boomer"),
    building("snaggletooths_hq", "Entities/Buildings/GoblinHq/goblin_hq", 4),
    building("snaggletooths_hovel", "Entities/Buildings/Hovel/hovel", 3),
    building("snaggletooths_fight_pit", "Entities/Buildings/FightPit/fight_pit", 4),
    building(
        "snaggletooths_scrap_workshop", "Entities/Buildings/ScrapWorkshop/scrap_workshop", 4, 3.8
    ),
    building(
        "snaggletooths_rocket_post", "Entities/Buildings/RocketPost/rocket_post", 2, head_above=1.62
    ),
    building(
        "snaggletooths_wood_station", "Entities/Buildings/GoblinStations/goblin_wood_station", 3
    ),
    building(
        "snaggletooths_ore_station", "Entities/Buildings/GoblinStations/goblin_ore_station", 3
    ),
    building(
        "snaggletooths_crystal_station",
        "Entities/Buildings/GoblinStations/goblin_crystal_station",
        3,
    ),
    prop("snaggletooths_scrap_pile", "Entities/Piles/ScrapPile/scrap_pile"),
    prop("snaggletooths_sticky_bomb", "Heroes/Visuals/sticky_bomb"),
    prop("snaggletooths_rolling_barrel", "Heroes/Visuals/rolling_barrel"),
    hero("snaggletooths_boss_grizzik", "Heroes/BossGrizzik/boss_grizzik", body_reach=0.485),
    hero(
        "snaggletooths_boss_grizzik_on_foot",
        "Heroes/BossGrizzik/boss_grizzik_on_foot",
        body_reach=0.36,
        grows=True,
    ),
    hero("snaggletooths_auntie_fizz", "Heroes/AuntieFizz/auntie_fizz", body_reach=0.36),
    building("snaggletooths_walker_shed", "Heroes/WalkerShed/walker_shed", 4, 3.8),
    building("snaggletooths_bang_hut", "Heroes/BangHut/bang_hut", 4, 3.8),
    unit("gorrakai_worker", "Entities/Units/OrcWorker/orc_worker"),
    unit("gorrakai_cleaver", "Entities/Units/Cleaver/cleaver"),
    unit("gorrakai_drummer", "Entities/Units/Drummer/drummer"),
    unit("gorrakai_elite_cleaver", "Entities/Units/EliteCleaver/elite_cleaver"),
    unit("gorrakai_elite_drummer", "Entities/Units/EliteDrummer/elite_drummer"),
    building("gorrakai_hq", "Entities/Buildings/OrcHq/orc_hq", 4),
    building("gorrakai_hide_tent", "Entities/Buildings/HideTent/hide_tent", 3),
    building("gorrakai_fighting_ring", "Entities/Buildings/FightingRing/fighting_ring", 4),
    building("gorrakai_forge", "Entities/Buildings/Forge/forge", 4),
    building("gorrakai_moot_stone", "Entities/Buildings/MootStone/moot_stone", 3, 2.85),
    building(
        "gorrakai_boulder_tower",
        "Entities/Buildings/BoulderTower/boulder_tower",
        2,
        head_above=1.72,
    ),
    building("gorrakai_wood_station", "Entities/Buildings/OrcStations/orc_wood_station", 3),
    building("gorrakai_ore_station", "Entities/Buildings/OrcStations/orc_ore_station", 3),
    prop("gorrakai_moot_horn", "Heroes/Visuals/moot_horn"),
    hero("gorrakai_warmother_ursha", "Heroes/WarmotherUrsha/warmother_ursha", body_reach=0.36),
    hero("gorrakai_skarn_one_drum", "Heroes/SkarnOneDrum/skarn_one_drum", body_reach=0.36),
    building("gorrakai_tusk_hall", "Heroes/TuskHall/tusk_hall", 4, 3.8),
    building("gorrakai_great_drum", "Heroes/GreatDrum/great_drum", 4, 3.8),
    unit("blackquill_worker", "Entities/Units/CrowWorker/crow_worker"),
    unit("blackquill_pilferer", "Entities/Units/Pilferer/pilferer"),
    unit("blackquill_pilferer_sack", "Entities/Units/Pilferer/pilferer_sack"),
    unit("blackquill_hookblade", "Entities/Units/Hookblade/hookblade"),
    building("blackquill_hq", "Entities/Buildings/CrowHq/crow_hq", 4),
    building("blackquill_crows_nest", "Entities/Buildings/CrowsNest/crows_nest", 3, 2.85),
    building("blackquill_boarding_school", "Entities/Buildings/BoardingSchool/boarding_school", 4),
    building("blackquill_smithy", "Entities/Buildings/Smithy/smithy", 4),
    building("blackquill_fences_stall", "Entities/Buildings/FencesStall/fences_stall", 4),
    building(
        "blackquill_hook_tower", "Entities/Buildings/HookTower/hook_tower", 2, head_above=1.72
    ),
    building("blackquill_wood_station", "Entities/Buildings/CrowStations/crow_wood_station", 3),
    building("blackquill_ore_station", "Entities/Buildings/CrowStations/crow_ore_station", 3),
    building(
        "blackquill_crystal_station", "Entities/Buildings/CrowStations/crow_crystal_station", 3
    ),
    prop("blackquill_flying_crow", "Heroes/Visuals/flying_crow"),
    hero("blackquill_captain_jackdaw", "Heroes/JackdawFinch/jackdaw_finch", body_reach=0.4),
    hero("blackquill_madam_corvina", "Heroes/MadamCorvina/madam_corvina", body_reach=0.4),
    building("blackquill_wrecked_prow", "Heroes/WreckedProw/wrecked_prow", 4, 3.8),
    building("blackquill_back_room", "Heroes/BackRoom/back_room", 4, 3.8),
    unit("cinderhoard_worker", "Entities/Units/KoboldWorker/kobold_worker"),
    unit("cinderhoard_spearling", "Entities/Units/Spearling/spearling"),
    unit("cinderhoard_ember_priest", "Entities/Units/EmberPriest/ember_priest"),
    building("cinderhoard_hq", "Entities/Buildings/KoboldHq/kobold_hq", 4),
    building("cinderhoard_warren_hole", "Entities/Buildings/WarrenHole/warren_hole", 3),
    building("cinderhoard_drill_cave", "Entities/Buildings/DrillCave/drill_cave", 4),
    building("cinderhoard_melting_pit", "Entities/Buildings/MeltingPit/melting_pit", 4),
    building("cinderhoard_ember_shrine", "Entities/Buildings/EmberShrine/ember_shrine", 4),
    building("cinderhoard_the_hoard", "Entities/Buildings/TheHoard/the_hoard", 4, 3.65),
    building(
        "cinderhoard_ember_spitter",
        "Entities/Buildings/EmberSpitter/ember_spitter",
        2,
        head_above=1.4,
    ),
    building(
        "cinderhoard_wood_station", "Entities/Buildings/KoboldStations/kobold_wood_station", 3
    ),
    building("cinderhoard_ore_station", "Entities/Buildings/KoboldStations/kobold_ore_station", 3),
    building(
        "cinderhoard_crystal_station", "Entities/Buildings/KoboldStations/kobold_crystal_station", 3
    ),
    prop("cinderhoard_hoard_1", "Entities/Buildings/KoboldHq/hoard_1", widest=4),
    prop("cinderhoard_hoard_2", "Entities/Buildings/KoboldHq/hoard_2", widest=4),
    prop("cinderhoard_hoard_3", "Entities/Buildings/KoboldHq/hoard_3", widest=4),
    prop("cinderhoard_hoard_4", "Entities/Buildings/KoboldHq/hoard_4", widest=4),
    prop("cinderhoard_hoard_5", "Entities/Buildings/KoboldHq/hoard_5", widest=4),
    prop("cinderhoard_hoard_6", "Entities/Buildings/KoboldHq/hoard_6", widest=4),
    prop("cinderhoard_spike_trap", "Heroes/Visuals/spike_trap"),
    prop("cinderhoard_burning_ground", "Heroes/Visuals/burning_ground", widest=8),
    hero("cinderhoard_vexarra", "Heroes/Vexarra/vexarra", body_reach=0.6),
    hero("cinderhoard_skitch", "Heroes/Skitch/skitch", body_reach=0.36, grows=True),
    building("cinderhoard_volcano_nest", "Heroes/VolcanoNest/volcano_nest", 4, 3.8),
    building("cinderhoard_tax_vault", "Heroes/TaxVault/tax_vault", 4, 3.8),
    unit("combhold_worker", "Entities/Units/BeeWorker/bee_worker"),
    unit("combhold_stinger", "Entities/Units/Stinger/stinger"),
    unit("combhold_drone_guard", "Entities/Units/DroneGuard/drone_guard"),
    building("combhold_hq", "Entities/Buildings/BeeHq/bee_hq", 4),
    building("combhold_hex_hive", "Entities/Buildings/HexHive/hex_hive", 3, 2.85),
    building("combhold_honey_press", "Entities/Buildings/HoneyPress/honey_press", 3),
    building("combhold_royal_yard", "Entities/Buildings/RoyalYard/royal_yard", 3),
    building("combhold_wax_smelter", "Entities/Buildings/WaxSmelter/wax_smelter", 3),
    building("combhold_sting_post", "Entities/Buildings/StingPost/sting_post", 2, head_above=1.62),
    building("combhold_wood_station", "Entities/Buildings/BeeStations/bee_wood_station", 3),
    building("combhold_ore_station", "Entities/Buildings/BeeStations/bee_ore_station", 3),
    building("combhold_crystal_station", "Entities/Buildings/BeeStations/bee_crystal_station", 3),
    prop("combhold_honey_pile", "Entities/Piles/HoneyPile/honey_pile"),
    prop("combhold_swarm", "Heroes/Visuals/swarm"),
    hero("combhold_queen_amberlyn", "Heroes/QueenAmberlyn/queen_amberlyn", body_reach=0.36),
    hero("combhold_sir_bumble", "Heroes/SirBumble/sir_bumble", body_reach=0.36),
    building("combhold_queen_cell", "Heroes/QueenCell/queen_cell", 4, 3.8),
    building("combhold_wax_gate", "Heroes/WaxGate/wax_gate", 4, 3.8),
    *(
        prop(f"deposits_{good}", f"Entities/Deposits/Models/{good}_deposit", widest=DEPOSIT_WIDTH)
        for good in (
            "stone",
            "clay",
            "coal",
            "berries",
            "herbs",
            "water",
            "ice",
            "salt",
            "sulphur",
            "gas",
        )
    ),
    building("production_sawmill", "Entities/Buildings/Sawmill/sawmill", 4, 3.8),
    building("production_brickworks", "Entities/Buildings/Brickworks/brickworks", 4, 3.8),
    building("production_toolmaker", "Entities/Buildings/Toolmaker/toolmaker", 4, 3.8),
    building("production_farm", "Entities/Buildings/Farm/farm", 6, 5.8),
    building("production_boar_pen", "Entities/Buildings/BoarPen/boar_pen", 5, 4.8),
    building("production_cookhouse", "Entities/Buildings/Cookhouse/cookhouse", 4, 3.8),
    building("production_bakery", "Entities/Buildings/Bakery/bakery", 4, 3.8),
    building("production_weaver", "Entities/Buildings/Weaver/weaver", 4, 3.8),
    building("production_glassworks", "Entities/Buildings/Glassworks/glassworks", 4, 3.8),
    building(
        "production_instrument_maker",
        "Entities/Buildings/InstrumentMaker/instrument_maker",
        4,
        3.8,
    ),
    building("production_apothecary", "Entities/Buildings/Apothecary/apothecary", 4, 3.8),
    building(
        "production_parts_workshop", "Entities/Buildings/PartsWorkshop/parts_workshop", 4, 3.8
    ),
    building("production_steelworks", "Entities/Buildings/Steelworks/steelworks", 5, 4.8),
    building("production_engine_works", "Entities/Buildings/EngineWorks/engine_works", 5, 4.8),
    building("production_core_foundry", "Entities/Buildings/CoreFoundry/core_foundry", 6, 5.8),
    building("production_ice_melter", "Entities/Buildings/IceMelter/ice_melter", 4, 3.8),
    building("production_paste_vats", "Entities/Buildings/PasteVats/paste_vats", 4, 3.8),
    building("production_gas_rig", "Entities/Buildings/GasRig/gas_rig", 4, 3.8),
    building("production_stone_saw", "Entities/Buildings/StoneSaw/stone_saw", 4, 3.8),
    building("production_hothouse", "Entities/Buildings/Hothouse/hothouse", 5, 4.8),
    building("production_still", "Entities/Buildings/Still/still", 4, 3.8),
    building("production_fizz_works", "Entities/Buildings/FizzWorks/fizz_works", 4, 3.8),
    building("production_jeweller", "Entities/Buildings/Jeweller/jeweller", 4, 3.8),
    Model("logistics_cart", "Entities/Carts/cart", 1.7),
    Model("logistics_cart_broken", "Entities/Carts/cart_broken", 1.8),
    *(
        prop(f"logistics_load_{kind}", f"Entities/Carts/Loads/load_{kind}", widest=1.0)
        for kind in ("crates", "sacks", "barrels", "logs", "boards", "heap", "bars")
    ),
    *(
        prop(f"logistics_parcel_{kind}", f"Entities/Parcels/parcel_{kind}", widest=0.35)
        for kind in ("crate", "sack", "barrel", "logs", "boards", "heap", "bars")
    ),
    *(
        prop(f"logistics_{kind}_{shape}", f"World/Roads/{kind}_{shape}", widest=1.05)
        for kind in ("dirt", "paved", "rail")
        for shape in ("single", "end", "straight", "turn", "t", "cross")
    ),
    prop("logistics_rail_crossing", "World/Roads/rail_crossing", widest=1.2),
    building("logistics_right_of_way", "World/Roads/right_of_way", 1),
    building("logistics_cart_yard", "Entities/Buildings/CartYard/cart_yard", 4, 3.8),
    building("logistics_front_depot", "Entities/Buildings/FrontDepot/front_depot", 2, 1.9),
    building("logistics_generator", "Entities/Buildings/Generator/generator", 3, 2.9),
    building("logistics_generator_large", "Entities/Buildings/Generator/generator_large", 5, 4.8),
    building("logistics_pylon", "Entities/Buildings/Pylon/pylon", 1),
    building("logistics_pylon_high", "Entities/Buildings/Pylon/pylon_high", 2),
    building("logistics_accumulator", "Entities/Buildings/Accumulator/accumulator", 2),
    building(
        "logistics_charging_station",
        "Entities/Buildings/ChargingStation/charging_station",
        4,
        3.8,
    ),
    *(
        prop(f"logistics_upgrade_{kind}", f"Entities/Buildings/Upgrades/{kind}", widest=1.4)
        for kind in ("bigger", "cleaner")
    ),
    *(
        building(f"tiers_{look}", f"Entities/Buildings/TierLooks/{look}", 4, 3.8)
        for look in ("outpost", "settlement", "town", "capital")
    ),
    *(
        building(f"tiers_version_{n}", f"Entities/Buildings/TierLooks/version_{n}", 4, 3.8)
        for n in (1, 2, 3, 4)
    ),
    *(
        prop(f"mineral_{rocks}", f"World/Environments/MineralPlanet/{rocks}", widest)
        for rocks, widest in (("rocks_low", 3.0), ("rocks_deep", 7.0), ("rocks_wide", 7.0))
    ),
    # land.blend: what the land of both worlds is made of. Grown trees are as large as in
    # the game, and their crowns reach over their Deposits.
    *(
        prop(f"land_{look}", f"Entities/Deposits/Models/{look}", widest=4.4)
        for look in (
            "wood_fir",
            "wood_fir_slim",
            "wood_oak",
            "wood_oak_low",
            "wood_oak_amber",
        )
    ),
    prop("land_tree_stump", "Entities/Deposits/Growth/tree_stump", widest=1.05),
    *(
        prop(f"land_{tree}_{step}", f"Entities/Deposits/Growth/{tree}_{step}", widest=1.5)
        for tree in ("tree", "fir")
        for step in ("sapling", "sapling_planted", "young", "half_grown")
    ),
    prop("land_ore", "Entities/Deposits/Models/ore_deposit", widest=1.4),
    prop("land_crystal", "Entities/Deposits/Models/crystal_deposit", widest=DEPOSIT_WIDTH),
    prop("land_petrified_wood", "Entities/Deposits/Models/petrified_wood_deposit", widest=1.4),
    *(
        prop(f"land_forest_{rocks}", f"World/Environments/ForestWorld/{rocks}", widest)
        for rocks, widest in (("rocks_low", 3.0), ("rocks_deep", 7.0), ("rocks_wide", 7.0))
    ),
    *(
        prop(f"land_{piece}", f"World/Environments/ForestWorld/{piece}")
        for piece in (
            "grass_patch",
            "grass_tall",
            "grass_short",
            "flowers_pale",
            "flowers_blue",
            "bush",
            "bush_low",
            "bush_wide",
            "fern",
            "fern_low",
            "broad_leaves",
            "branch",
            "twigs",
            "stones",
            "mushrooms",
        )
    ),
    *(
        prop(f"land_{piece}", f"World/Environments/MineralPlanet/{piece}")
        for piece in (
            "scree",
            "scree_fine",
            "boulder",
            "splinters",
            "fallen_trunk",
        )
    ),
    *(
        prop(f"land_{crystal}", f"World/Environments/MineralPlanet/{crystal}", widest=3.8)
        for crystal in ("ridge_crystal_tall", "ridge_crystal_wide")
    ),
    # colony.blend: what the people of Long Combined live by.
    building("colony_granary", "Entities/Buildings/Granary/granary", 4),
    prop("colony_granary_stock", "Entities/Buildings/Granary/granary_stock"),
    building("colony_shelter", "Entities/Buildings/Shelter/shelter", 4),
    building("colony_shelter_bigger", "Entities/Buildings/Shelter/shelter_bigger", 4),
    building("colony_shelter_rock", "Entities/Buildings/Shelter/shelter_rock", 4),
    building("colony_shelter_rock_bigger", "Entities/Buildings/Shelter/shelter_rock_bigger", 4),
    prop("colony_shelter_door", "Entities/Buildings/Shelter/shelter_door", widest=2.2),
    prop("colony_bell", "Entities/Buildings/StormBell/bell", widest=0.5),
    building("colony_storm_bell", "Entities/Buildings/StormBell/storm_bell", 1),
    building("colony_weather_vane", "Entities/Buildings/WeatherVane/weather_vane", 2),
    building("colony_weather_arrow", "Entities/Buildings/WeatherVane/weather_arrow", 2),
    prop("colony_weather_cups", "Entities/Buildings/WeatherVane/weather_cups", widest=1.1),
    *(
        prop(f"colony_signal_{phase}", f"Entities/Buildings/WeatherVane/signal_{phase}", widest=0.5)
        for phase in ("calm", "omen", "storm")
    ),
    building("colony_lightning_rod", "Entities/Buildings/LightningRod/lightning_rod", 1),
    building("colony_commons", "Entities/Buildings/Commons/commons", 5),
    prop("colony_commons_cover", "Entities/Buildings/Commons/commons_cover", widest=3.8),
    *(
        prop(f"colony_comfort_{kind}", f"Entities/Buildings/Commons/comfort_{kind}", widest=1.4)
        for kind in ("loaves", "cloth", "bottles", "jars", "jewels", "crates", "blank")
    ),
    building("colony_infirmary", "Entities/Buildings/Infirmary/infirmary", 4),
    building("colony_service_bay", "Entities/Buildings/Infirmary/service_bay", 4),
    building("colony_watchtower", "Entities/Buildings/Watchtower/watchtower", 2),
    building("colony_road_gate", "Entities/Buildings/RoadGate/road_gate", 3),
    prop("colony_gate_beam", "Entities/Buildings/RoadGate/gate_beam", widest=2.7),
    prop("colony_gate_beam_broken", "Entities/Buildings/RoadGate/gate_beam_broken", widest=1.2),
    building("colony_market_post", "Entities/Buildings/MarketPost/market_post", 4),
    building("colony_guest_flag", "Entities/Buildings/MarketPost/guest_flag", 2),
    building("colony_air_post", "Entities/Buildings/AirPost/air_post", 2),
    prop("colony_air_post_ice", "Entities/Buildings/AirPost/air_post_ice", widest=1.3),
    *PLACES,
    # research.blend: what Long Combined studies with, and what its technologies build.
    building("research_study_hall", "Entities/Buildings/StudyHall/study_hall", 4),
    building("research_great_study_hall", "Entities/Buildings/StudyHall/great_study_hall", 4),
    prop("research_clock_hands", "Entities/Buildings/StudyHall/clock_hands", widest=0.6),
    building("research_observatory", "Entities/Buildings/Observatory/observatory", 3),
    building("research_observatory_dome", "Entities/Buildings/Observatory/dome", 3),
    prop("research_observatory_shutter", "Entities/Buildings/Observatory/shutter", widest=2.6),
    prop("research_observatory_telescope", "Entities/Buildings/Observatory/telescope", widest=2.6),
    building("research_field_laboratory", "Entities/Buildings/FieldLaboratory/field_laboratory", 2),
    building(
        "research_field_laboratory_packed",
        "Entities/Buildings/FieldLaboratory/field_laboratory_packed",
        2,
    ),
    building("research_testing_range", "Entities/Buildings/TestingRange/testing_range", 5),
    prop("research_test_gun", "Entities/Buildings/TestingRange/test_gun", widest=2.2),
    prop("research_test_engine", "Entities/Buildings/TestingRange/test_engine", widest=1.7),
    building("research_archive_vault", "Entities/Buildings/ArchiveVault/archive_vault", 4),
    building(
        "research_archive_vault_rock", "Entities/Buildings/ArchiveVault/archive_vault_rock", 4
    ),
    prop("research_archive_copies", "Entities/Buildings/ArchiveVault/archive_copies"),
    prop("research_archive_door", "Entities/Buildings/ArchiveVault/archive_door", widest=2.8),
    prop("research_parcel_paper", "Entities/Parcels/parcel_paper", widest=0.36),
    prop("research_parcel_sample", "Entities/Parcels/parcel_sample", widest=0.36),
    building("research_deep_pit", "Entities/Buildings/DeepPit/deep_pit", 3),
    prop("research_deep_pit_fallen", "Entities/Buildings/DeepPit/deep_pit_fallen", widest=3),
    *(
        prop(f"research_deep_pit_{part}", f"Entities/Buildings/DeepPit/deep_pit_{part}")
        for part in ("planks", "ore", "wheel", "cage")
    ),
    *(
        building(
            f"research_great_wheel_{kind}", f"Entities/Buildings/GreatWheel/great_wheel_{kind}", 3
        )
        for kind in ("water", "wind", "steam")
    ),
    *(
        prop(f"research_wheel_{kind}", f"Entities/Buildings/GreatWheel/wheel_{kind}", widest=3.3)
        for kind in ("water", "wind", "steam", "lock")
    ),
    building("research_boiler_house", "Entities/Buildings/BoilerHouse/boiler_house", 3),
    *(
        prop(f"research_boiler_{part}", f"Entities/Buildings/BoilerHouse/boiler_{part}")
        for part in ("gauge", "needle", "crack")
    ),
    building("research_waystation", "Entities/Buildings/Waystation/waystation", 2),
    building("research_cellar_hatch", "Entities/Buildings/StormCellar/cellar_hatch", 1),
    prop("research_cellar_leaf", "Entities/Buildings/StormCellar/cellar_leaf", widest=1),
    *(
        building(f"research_storm_{kind}", f"Entities/Buildings/StormCatchers/storm_{kind}", 2)
        for kind in ("pole", "basin", "net")
    ),
    *(
        prop(f"research_storm_{kind}_full", f"Entities/Buildings/StormCatchers/storm_{kind}_full")
        for kind in ("pole", "basin", "net")
    ),
    building("research_lee_wall", "Entities/Buildings/LeeWall/lee_wall", 4),
    building("research_field_camp", "Entities/Buildings/FieldCamp/field_camp", 3),
    prop("research_field_camp_fire", "Entities/Buildings/FieldCamp/field_camp_fire"),
    prop("research_field_camp_flaps", "Entities/Buildings/FieldCamp/field_camp_flaps", widest=2.8),
    building("research_border_stone", "Entities/Buildings/BorderStone/border_stone", 1),
    building("research_sounding_line", "Entities/Buildings/SoundingLine/sounding_line", 2),
    building("research_sounding_packed", "Entities/Buildings/SoundingLine/sounding_packed", 2),
    building("research_buried_deposit", "Entities/Buildings/SoundingLine/buried_deposit", 2),
    prop("research_sounding_reel", "Entities/Buildings/SoundingLine/sounding_reel"),
    prop("research_sounding_weight", "Entities/Buildings/SoundingLine/sounding_weight"),
    building("research_common_store", "Entities/Buildings/CommonStore/common_store", 5),
    *(
        prop(f"research_sign_{sign}", f"Entities/Signs/sign_{sign}")
        for sign in (
            "swing",
            "rations",
            "rations_short",
            "rations_normal",
            "rations_feast",
            "contract",
            "post",
            "rush",
        )
    ),
    building("research_convoy_pennant", "Entities/Signs/convoy_pennant", 1),
    prop("research_levy_pitchfork", "Entities/Signs/levy_pitchfork"),
    building(
        "research_everburning_furnace",
        "Entities/Buildings/EverburningFurnace/everburning_furnace",
        5,
    ),
    prop(
        "research_everburning_cracks",
        "Entities/Buildings/EverburningFurnace/everburning_cracks",
        widest=4,
    ),
    building("research_cliff_hoist", "Entities/Buildings/CliffHoist/cliff_hoist", 2),
    building("research_hoist_jib", "Entities/Buildings/CliffHoist/hoist_jib", 4),
    building("research_hoist_landing", "Entities/Buildings/CliffHoist/hoist_landing", 1),
    prop("research_hoist_rope", "Entities/Buildings/CliffHoist/hoist_rope"),
    prop("research_hoist_platform", "Entities/Buildings/CliffHoist/hoist_platform"),
    building("research_balloon_mast", "Entities/Buildings/BalloonMast/balloon_mast", 2),
    building("research_balloon", "Entities/Buildings/BalloonMast/balloon", 2),
    building("research_balloon_fallen", "Entities/Buildings/BalloonMast/balloon_fallen", 2.4),
    *(
        prop(
            f"research_trench_{piece}", f"Entities/Buildings/BuriedPipe/trench_{piece}", widest=1.05
        )
        for piece in ("straight", "turn", "end")
    ),
    building("research_pipe_end", "Entities/Buildings/BuriedPipe/pipe_end", 1),
    prop("research_pipe_valve", "Entities/Buildings/BuriedPipe/pipe_valve", widest=0.5),
    prop("research_stretcher", "Entities/Carried/stretcher"),
    prop("research_stretcher_blanket", "Entities/Carried/stretcher_blanket"),
    *(
        prop(f"research_stormweed_{step}", f"Entities/Crops/stormweed_{step}", widest=1.25)
        for step in ("sown", "growing", "ripe", "rotten")
    ),
    building("research_stormweed_field", "Entities/Buildings/StormweedField/stormweed_field", 3),
    building("research_great_dome", "Entities/Buildings/GreatDome/great_dome", 11),
    prop("research_great_dome_glass", "Entities/Buildings/GreatDome/great_dome_glass", 11),
    prop(
        "research_great_dome_glass_broken",
        "Entities/Buildings/GreatDome/great_dome_glass_broken",
        11,
    ),
    building("research_great_dome_gate", "Entities/Buildings/GreatDome/great_dome_gate", 1.2),
    building("research_weather_engine", "Entities/Buildings/WeatherEngine/weather_engine", 5),
    prop(
        "research_weather_engine_fan",
        "Entities/Buildings/WeatherEngine/weather_engine_fan",
        widest=2.4,
    ),
    *(
        prop(f"research_lever_{lever}", f"Entities/Buildings/WeatherEngine/lever_{lever}")
        for lever in ("now", "back", "worse")
    ),
    prop(
        "research_weather_engine_cloud",
        "Entities/Buildings/WeatherEngine/weather_engine_cloud",
        widest=2.9,
    ),
    building("research_free_port", "Entities/Buildings/MarketPost/free_port", 4),
    prop("research_port_marker", "Entities/Buildings/MarketPost/port_marker", widest=1),
    building("research_assembly_table", "Entities/Buildings/Assembly/assembly_table", 5),
    prop("research_assembly_law", "Entities/Buildings/Assembly/assembly_law"),
    prop("research_powder_charge", "Entities/Signs/powder_charge"),
    prop("research_sign_master", "Entities/Signs/sign_master"),
    building("research_pattern_kit", "Entities/Signs/pattern_kit", 1),
    prop("research_ear_trumpet", "Entities/Signs/ear_trumpet"),
    building("research_envoy_flag", "Entities/Signs/envoy_flag", 2),
    building("research_marque_hook", "Entities/Signs/marque_hook", 1),
    prop("research_parcel_gift", "Entities/Parcels/parcel_gift", widest=0.36),
    # dune.blend: what lies and stands on the land of the Restless Dunes. The game draws the sand.
    *(
        prop(f"dune_{piece}", f"World/Environments/RestlessDunes/{piece}", widest=9.0)
        for piece in (
            "stones",
            "shards",
            "tuft",
            "bones",
            "rocks_low",
            "rocks_deep",
            "rocks_wide",
            "old_arch",
            "old_ribs",
            "old_obelisk",
            "old_tower",
            "old_trunk",
            "rim_column",
            "rim_wall",
            "rim_cactus",
            "rim_bush",
        )
    ),
    # frost.blend: the land of the Long Frost, its pines, Deposits and animals.
    *(
        prop(f"frost_{piece}", f"World/Environments/LongFrost/{piece}", widest=9.0)
        for piece in (
            "pine",
            "pine_slim",
            "pine_small",
            "ice",
            "stone",
            "rocks_low",
            "rocks_deep",
            "rocks_wide",
            "stones",
            "ripple",
            "chips",
            "reeds",
            "floe",
            "hummock",
            "hole",
            "hearth",
            "block_tall",
            "block_wide",
            "block_slab",
            "block_low",
            "wall_a",
            "wall_b",
            "wall_c",
            "wall_rest",
            "gate",
            "gate_leaf",
            "fall_a",
            "fall_b",
            "fall_c",
            "fall_rest",
            "circle",
            "spring",
            "shards",
        )
    ),
    *people("frost", "World/Wildlife/Frost", "woolback"),
    # breaker.blend: the land of the Breaker Fields, its scrap, wrecks and animals, and the
    # buildings only it has.
    *(
        prop(f"breaker_{piece}", f"World/Environments/BreakerFields/{piece}", widest=9.0)
        for piece in (
            "rim_plates",
            "rim_engine",
            "rim_tank",
            "rim_girders",
            "hull_ribs",
            "hull_bow",
            "hull_fin",
            "hull_turret",
            "hull_tube",
            "metal",
            "parts",
            "cargo",
            "stone",
            "tank",
            "instruments",
            "foul_pool",
            "wreck_hull",
            "wreck_hold",
            "wreck_machine",
            "wreck_tank",
            "mark_hull",
            "mark_hold",
            "mark_machine",
            "mark_tank",
            "rocks_low",
            "rocks_deep",
            "rocks_wide",
            "stones",
            "chips",
            "sheet",
            "hoop",
            "hand",
        )
    ),
    # It only flies, with its trail of smoke.
    prop("breaker_falling", "World/Environments/BreakerFields/falling", widest=12.0),
    *people("breaker", "World/Wildlife/Breaker", "tin_crab"),
    building("breaker_purifier", "Entities/Buildings/Purifier/purifier", 4, 3.9),
    building(
        "breaker_metal_salvage", "Entities/Buildings/ResourceStation/metal_salvage_station", 3
    ),
    building(
        "breaker_parts_salvage", "Entities/Buildings/ResourceStation/parts_salvage_station", 3
    ),
    # shared.blend: what every Faction shares, first of all the Clankers and Elarans.
    building("shared_wood_station", "Entities/Buildings/ResourceStation/wood_station", 3),
    building("shared_ore_station", "Entities/Buildings/ResourceStation/ore_station", 3),
    building("shared_crystal_station", "Entities/Buildings/ResourceStation/crystal_station", 3),
    building("shared_any_good_station", "Entities/Buildings/ResourceStation/any_good_station", 3),
    prop("shared_site_floor", "Entities/Buildings/ConstructionSite/site_floor", widest=1.0),
    prop("shared_site_wall_bay", "Entities/Buildings/ConstructionSite/site_wall_bay", widest=1.2),
    Model("shared_site_frame", "Entities/Buildings/ConstructionSite/site_frame", 1.1),
    Model("shared_scaffold_bay", "Entities/Buildings/ConstructionSite/scaffold_bay", 2.2),
    prop("shared_band_bay", "Entities/Buildings/Upgrades/band_bay", widest=1.2),
    prop("shared_pallet", "Entities/Parcels/pallet", widest=0.9),
    prop("shared_pile", "Entities/Piles/pile"),
    building("shared_waste_marks", "Entities/Buildings/WasteHeap/waste_marks", 1),
    prop("shared_waste_load", "Entities/Buildings/WasteHeap/waste_load", widest=1.0),
    building("shared_charcoal_clamp", "Entities/Buildings/CharcoalClamp/charcoal_clamp", 2),
    prop("shared_wire_post", "World/Power/wire_post"),
    prop("shared_bird", "World/Glades/QuietHerd/bird", widest=1.1),
)


def chosen(factions: Sequence[str]) -> tuple[Model, ...]:
    """The models of `factions`, or of every Faction when none is named."""
    known = {model.faction for model in MODELS}
    if unknown := set(factions) - known:
        raise SystemExit(f"No models for {', '.join(sorted(unknown))}. Known: {sorted(known)}")
    return tuple(model for model in MODELS if not factions or model.faction in factions)
