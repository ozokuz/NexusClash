using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>
/// What a player builds and whom it sends where, Tier by Tier, up to a Capital. It is a plan somebody would write down after a few matches: sensible, not the fastest.
/// </summary>
/// <param name="Builds">For each Tier what is built there, in this order.</param>
/// <param name="Jobs">For each Tier who does what, the most urgent first. Whoever is left over hauls.</param>
/// <param name="Lines">The most lines with a Cart for each Tier.</param>
internal sealed record ColonyPlan(ColonyPlan.Build[][] Builds, ColonyPlan.Job[][] Jobs, int[] Lines)
{
    /// <summary>So many of a building, those of the Tiers before included. A Station stands by the Deposits of its Good, with a Depot of its own where the HQ is too far, and with <paramref name="At"/> it goes to the Depot where that Good is gathered. A building that is wanted with several recipes gets them in turn.</summary>
    internal readonly record struct Build(string Building, int Count = 1, string? Recipe = null, string? At = null);

    /// <summary>People at the Stations for a Good, or in every building of a kind, while the Side has less than <paramref name="Until"/> of <paramref name="Of"/>.</summary>
    internal readonly record struct Job(string Place, int People, int Until = int.MaxValue, string? Of = null);

    /// <summary>The job of whoever builds, digs, hauls for the HQ and pulls Carts.</summary>
    public const string Free = "free";

    public static ColonyPlan Of(DefinitionId faction, DefinitionId world) => (faction.Value, world.Value) switch
    {
        ("elarans", "forest_world") => ElaransInTheForest,
        ("clankers", "forest_world") => ClankersInTheForest,
        ("elarans", _) => ElaransOnThePlanet,
        _ => ClankersOnThePlanet,
    };

    private static readonly ColonyPlan ElaransInTheForest = new(
        [
            [
                new("wood_station"), new("stone_station"), new("ore_station"), new("sawmill"), new("house"), new("smelter", 1, "smelter_wood"), new("shelter"),
                new("berries_station"), new("cookhouse"), new("toolmaker"), new("house", 3), new("waste_heap", 2),
            ],
            [
                new("generator", 1, "generator_sawdust"), new("cart_yard"), new("clay_station"), new("coal_station"), new("house", 5), new("shelter", 2), new("brickworks"), new("glassworks", 1, "glassworks_coal"), new("house", 8), new("waste_heap", 5),
                new("water_station"), new("farm", 1, At: "water"), new("bakery", 1, At: "water"), new("commons"), new("shelter", 3),
            ],
            [
                new("crystal_station"), new("farm", 2, At: "water"), new("steelworks", 1, "steelworks_coal"), new("house", 11), new("parts_workshop"), new("instrument_maker"), new("engine_works"), new("shelter", 4), new("waste_heap", 9), new("house", 13),
            ],
        ],
        [
            [
                new(Free, 3), new("wood", 2, 80), new("stone", 1, 70), new("ore", 1, 60), new("berries", 2, 60), new("sawmill", 2, 60, "planks"), new("smelter", 2, 30, "metal"), new("toolmaker", 2, 12, "tools"),
                new("cookhouse", 1, 40, "rations"), new("wood", 4, 120), new("stone", 2, 100), new("ore", 2, 80), new(Free, 6), new("sawmill", 3, 100, "planks"),
            ],
            [
                new(Free, 5), new("wood", 3, 100), new("stone", 2, 80), new("berries", 2, 60), new("cookhouse", 2, 60, "rations"), new("ore", 2, 70), new("sawmill", 2, 80, "planks"), new("smelter", 2, 40, "metal"),
                new("toolmaker", 2, 24, "tools"), new("coal", 2, 60), new("clay", 2, 60), new("brickworks", 2, 80, "bricks"), new("glassworks", 2, 50, "glass"), new("water", 2, 60), new("farm", 3, 60, "grain"), new("bakery", 2, 60, "bread"),
                new(Free, 9), new("berries", 3, 80), new("clay", 3, 80),
            ],
            [
                new(Free, 8), new("wood", 3, 100), new("stone", 2, 80), new("berries", 3, 60), new("cookhouse", 2, 60, "rations"), new("water", 3, 60), new("farm", 3, 60, "grain"), new("bakery", 2, 80, "bread"), new("ore", 3, 80),
                new("smelter", 3, 60, "metal"), new("coal", 3, 80), new("sawmill", 2, 80, "planks"), new("toolmaker", 2, 20, "tools"), new("crystal", 2, 60), new("steelworks", 4, 30, "steel"), new("parts_workshop", 2, 20, "parts"),
                new("engine_works", 3, 5, "engines"), new("glassworks", 2, 40, "glass"), new("instrument_maker", 2, 12, "instruments"), new(Free, 14), new("clay", 2, 60), new("brickworks", 2, 40, "bricks"),
            ],
        ],
        [1, 6, 9]);

    private static readonly ColonyPlan ClankersInTheForest = new(
        [
            [
                new("wood_station"), new("ore_station"), new("robot_factory"), new("metal_factory", 1, "metal_factory_wood"), new("stone_station"), new("sawmill"), new("crystal_station"), new("shelter"), new("generator", 1, "generator_sawdust"), new("toolmaker"), new("waste_heap", 2),
            ],
            [
                new("cart_yard"), new("coal_station"), new("generator", 2, "generator_coal"), new("munitions_factory", 1, "maintenance_kits"), new("clay_station"), new("shelter", 2), new("charging_station"), new("brickworks"), new("generator", 3, "generator_coal"),
                new("glassworks", 1, "glassworks_coal"), new("waste_heap", 5), new("charging_station", 2),
            ],
            [
                new("generator", 4, "generator_coal"), new("steelworks", 1, "steelworks_coal"), new("parts_workshop"), new("charging_station", 4), new("shelter", 3), new("engine_works"), new("instrument_maker"), new("generator", 5, "generator_coal"), new("metal_factory", 2, "metal_factory_coal"), new("waste_heap", 9),
            ],
        ],
        [
            [new(Free, 3), new("wood", 2, 80), new("ore", 2, 80), new("stone", 1, 80), new("crystal", 1, 20), new("wood", 3, 120), new(Free, 5), new("stone", 2, 100)],
            [new(Free, 6), new("wood", 2, 100), new("ore", 3, 80), new("coal", 2, 80), new("crystal", 2, 40), new("stone", 2, 80), new("clay", 2, 60), new(Free, 12), new("wood", 3, 120)],
            [new(Free, 8), new("wood", 3, 100), new("ore", 4, 100), new("coal", 4, 100), new("crystal", 3, 60), new("stone", 2, 80), new(Free, 18), new("clay", 1, 40)],
        ],
        [1, 6, 9]);

    private static readonly ColonyPlan ElaransOnThePlanet = new(
        [
            [
                new("petrified_wood_station"), new("stone_station"), new("ore_station"), new("stone_saw"), new("house"), new("shelter"), new("salt_station"), new("ice_station"), new("gas_station"), new("smelter", 1, "smelter_gas"),
                new("toolmaker"), new("ice_melter", 1, "ice_melter"), new("paste_vats"), new("house", 3), new("waste_heap", 2),
            ],
            [
                new("cart_yard"), new("house", 5), new("shelter", 2), new("brickworks", 1, "brickworks_slag_gas"), new("glassworks", 1, "glassworks_gas"), new("house", 8), new("waste_heap", 5),
                new("farm", 1, At: "ice"), new("bakery", 1, At: "ice"), new("commons"), new("shelter", 3),
            ],
            [
                new("crystal_station"), new("farm", 2, At: "ice"), new("steelworks", 1, "steelworks_gas"), new("house", 11), new("parts_workshop"), new("instrument_maker"), new("engine_works"), new("shelter", 4), new("waste_heap", 9), new("house", 13),
            ],
        ],
        [
            [
                new(Free, 3), new("petrified_wood", 2, 80), new("stone", 1, 70), new("ore", 1, 60), new("ice", 1, 40), new("salt", 1, 30), new("stone_saw", 2, 60, "planks"), new("gas", 1, 40), new("smelter", 2, 30, "metal"), new("toolmaker", 2, 12, "tools"),
                new("ice_melter", 1, 40, "water"), new("paste_vats", 1, 60, "paste"), new("petrified_wood", 3, 120), new("ore", 2, 80), new(Free, 6),
            ],
            [
                new(Free, 5), new("petrified_wood", 3, 100), new("stone", 2, 80), new("ice", 3, 60), new("salt", 1, 40), new("gas", 2, 60), new("ice_melter", 2, 60, "water"), new("paste_vats", 1, 80, "paste"), new("ore", 2, 70), new("stone_saw", 2, 80, "planks"),
                new("smelter", 2, 40, "metal"), new("toolmaker", 2, 24, "tools"), new("brickworks", 2, 80, "bricks"), new("glassworks", 2, 50, "glass"), new("farm", 3, 60, "grain"), new("bakery", 2, 60, "bread"), new(Free, 9),
            ],
            [
                new(Free, 8), new("petrified_wood", 3, 100), new("stone", 2, 80), new("ice", 4, 60), new("salt", 1, 40), new("gas", 4, 80), new("ice_melter", 2, 60, "water"), new("paste_vats", 1, 80, "paste"), new("farm", 3, 60, "grain"), new("bakery", 2, 80, "bread"),
                new("ore", 3, 80), new("smelter", 3, 60, "metal"), new("stone_saw", 2, 80, "planks"), new("toolmaker", 2, 20, "tools"), new("crystal", 2, 60), new("steelworks", 4, 30, "steel"), new("parts_workshop", 2, 20, "parts"),
                new("engine_works", 3, 5, "engines"), new("glassworks", 2, 40, "glass"), new("instrument_maker", 2, 12, "instruments"), new(Free, 14), new("brickworks", 2, 40, "bricks"),
            ],
        ],
        [1, 6, 9]);

    private static readonly ColonyPlan ClankersOnThePlanet = new(
        [
            [
                new("petrified_wood_station"), new("ore_station"), new("robot_factory"), new("gas_station"), new("metal_factory", 1, "metal_factory_gas"), new("stone_station"), new("stone_saw"), new("crystal_station"), new("shelter"), new("toolmaker"), new("waste_heap", 2),
            ],
            [
                new("generator", 1, "generator_gas"), new("cart_yard"), new("munitions_factory", 1, "maintenance_kits"), new("shelter", 2), new("charging_station"), new("brickworks", 1, "brickworks_slag_gas"), new("generator", 2, "generator_gas"),
                new("glassworks", 1, "glassworks_gas"), new("waste_heap", 5), new("charging_station", 2),
            ],
            [
                new("generator", 3, "generator_gas"), new("steelworks", 1, "steelworks_gas"), new("parts_workshop"), new("charging_station", 4), new("shelter", 3), new("engine_works"), new("instrument_maker"), new("generator", 4, "generator_gas"), new("metal_factory", 2, "metal_factory_gas"), new("waste_heap", 9),
            ],
        ],
        [
            [new(Free, 3), new("petrified_wood", 2, 80), new("ore", 2, 80), new("gas", 1, 40), new("stone", 1, 80), new("crystal", 1, 20), new(Free, 5), new("stone", 2, 100), new("petrified_wood", 3, 120)],
            [new(Free, 6), new("petrified_wood", 3, 100), new("ore", 4, 80), new("gas", 3, 80), new("crystal", 2, 40), new("stone", 2, 80), new(Free, 12)],
            [new(Free, 8), new("petrified_wood", 3, 100), new("ore", 5, 100), new("gas", 5, 100), new("crystal", 3, 60), new("stone", 2, 80), new(Free, 18)],
        ],
        [1, 6, 9]);
}
