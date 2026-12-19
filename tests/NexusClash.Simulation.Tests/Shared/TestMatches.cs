using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Builds matches for tests from Match settings, definition records and a pathfinder, as the game does.</summary>
internal static class TestMatches
{
    public const int WoodYield = 300;
    public const int OreYield = 200;
    public const int CrystalYield = 100;

    /// <summary>Wood, Ore and Crystal with their Deposit yields; no Robots, buildings or recipes.</summary>
    public static MatchDefinitions Definitions() => new(
        new MatchRulesRecord(),
        new BotTuningRecord(),
        goods:
        [
            new GoodRecord { Id = new DefinitionId("wood"), DepositYield = WoodYield },
            new GoodRecord { Id = new DefinitionId("ore"), DepositYield = OreYield },
            new GoodRecord { Id = new DefinitionId("crystal"), DepositYield = CrystalYield },
        ],
        robots: [],
        buildings: [],
        recipes: []);

    /// <summary>A 1v1 match on the Standard Map generated from <paramref name="seed"/>.</summary>
    public static Match OnGeneratedMap(int seed = 4242, float depositYieldMultiplier = 1f)
    {
        MapGenerationResult result = MapGenerator.Generate(TestMapSettings.Default, seed, TestMapRules.Shipped());
        GeneratedMap map = result.Map!;
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed) { Map = map, DepositYieldMultiplier = depositYieldMultiplier };
        return new Match(settings, Definitions(), new DotRecastPathfinder(map.Terrain));
    }

    /// <summary>A 1v1 match with no generated Map, on flat ground, holding no Deposits until a test adds some.</summary>
    public static Match OnFlatGround(int seed = 7)
    {
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, seed), Definitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
    }
}
