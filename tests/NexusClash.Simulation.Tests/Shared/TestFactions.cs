using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Clankers' id, and a test-only second Faction, the Settlers, with its own HQ, buildings and
/// Robots under other ids, to show that rosters belong to a Side. Add it to the shipped or the test
/// definitions with <see cref="WithSettlers"/> and name it in <see cref="MatchStartSettings.Factions"/>.
/// </summary>
internal static class TestFactions
{
    public static readonly DefinitionId Clankers = new("clankers");
    public static readonly DefinitionId Settlers = new("test_settlers");

    /// <summary>The Settlers' HQ, with half the HP of the Clankers' and three quarters of its sight.</summary>
    public static readonly DefinitionId Keep = new("test_keep");
    public static readonly DefinitionId Lodge = new("test_lodge");
    public static readonly DefinitionId Quarry = new("test_quarry");

    /// <summary>Their Robot Factory: makes the Settler and the Archer.</summary>
    public static readonly DefinitionId Hall = new("test_hall");

    /// <summary>Makes Ammo from Metal, and Archers Rearm at it.</summary>
    public static readonly DefinitionId Fletcher = new("test_fletcher");
    public static readonly DefinitionId Tower = new("test_tower");

    /// <summary>Their Worker.</summary>
    public static readonly DefinitionId Settler = new("test_settler");

    /// <summary>Their Combat robot.</summary>
    public static readonly DefinitionId Archer = new("test_archer");

    public const int SettlersCap = 5;
    public const int OpeningSettlers = 3;
    public const int OpeningArchers = 1;

    /// <summary>
    /// <paramref name="definitions"/> with the Settlers as their second Faction. The Settlers gather only
    /// Wood and Ore, need no Crystal, and share the Metal Factory with the Clankers.
    /// </summary>
    public static MatchDefinitions WithSettlers(MatchDefinitions definitions)
    {
        BuildingRecord hq = definitions.GetBuilding(TestMatches.Hq);
        return definitions.With(
            robots:
            [
                .. definitions.Robots,
                definitions.GetRobot(TestMatches.Worker) with { Id = Settler, BuildCost = [new GoodAmount(ShippedGoods.Metal, 4)] },
                definitions.GetRobot(TestMatches.CombatRobot) with { Id = Archer, BuildCost = [new GoodAmount(ShippedGoods.Metal, 8)] },
            ],
            buildings:
            [
                .. definitions.Buildings,
                hq with { Id = Keep, MaxHp = hq.MaxHp / 2, SightRange = hq.SightRange * 0.75f },
                definitions.GetBuilding(TestMatches.Station) with { Id = Lodge },
                definitions.GetBuilding(TestMatches.OreStation) with { Id = Quarry },
                definitions.GetBuilding(TestMatches.RobotFactory) with { Id = Hall, Produces = [Settler, Archer] },
                definitions.GetBuilding(TestMatches.MunitionsFactory) with { Id = Fletcher },
                definitions.GetBuilding(TestMatches.Turret) with { Id = Tower },
            ],
            recipes:
            [
                .. definitions.Recipes,
                new FactoryRecipeRecord
                {
                    Factory = Fletcher, OutputGood = ShippedGoods.Ammo, OutputAmount = 10, CycleSeconds = 6f,
                    Inputs = [new GoodAmount(ShippedGoods.Metal, 1)],
                },
            ],
            factions:
            [
                .. definitions.Factions,
                new FactionRecord
                {
                    Id = Settlers,
                    Hq = Keep,
                    Buildings = [Lodge, Quarry, TestMatches.MetalFactory, Hall, Fletcher, Tower, Keep],
                    OpeningRobots = [new OpeningRobots(Settler, OpeningSettlers), new OpeningRobots(Archer, OpeningArchers)],
                    OpeningGoods = [new GoodAmount(ShippedGoods.Wood, 61), new GoodAmount(ShippedGoods.Ore, 30)],
                    RobotCap = SettlersCap,
                },
            ]);
    }

    /// <summary>
    /// A 1v1 on 32 m of flat ground, without a generated Map and so without openings, on the test
    /// definitions with the Settlers: Cyan plays the Clankers, Orange the Settlers.
    /// </summary>
    public static Match OnFlatGround(bool fogOfWar = false, IReadOnlyList<SideId>? sidesKnowingEnemyHqs = null)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7)
        {
            FogOfWar = fogOfWar,
            MapSize = new Vector2(32f, 32f),
            Factions = [Clankers, Settlers],
            SidesKnowingEnemyHqs = sidesKnowingEnemyHqs ?? [],
        };
        return new Match(settings, WithSettlers(TestMatches.Definitions()), new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
    }

    /// <summary>
    /// A 1v1 on a Standard Map with the shipped definitions and the Settlers, Fog of war on, each Side
    /// opening as its Faction does: Cyan the Clankers and Orange the Settlers unless <paramref name="factions"/> says otherwise.
    /// </summary>
    public static Match OnGeneratedMap(int seed = 4242, float startingResourcesMultiplier = 1f, IReadOnlyList<DefinitionId>? factions = null)
    {
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.Default, seed, TestMapRules.Shipped()).Map
            ?? throw new System.InvalidOperationException($"Seed {seed} made no Map.");
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed)
        {
            Map = map,
            Factions = factions ?? [Clankers, Settlers],
            StartingResourcesMultiplier = startingResourcesMultiplier,
        };
        return new Match(settings, WithSettlers(ShippedDefinitions.Create()), new DotRecastPathfinder(map.Terrain));
    }
}
