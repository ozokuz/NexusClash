using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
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

    public static readonly DefinitionId Hq = new("hq");
    public static readonly DefinitionId Station = new("wood_station");
    public static readonly DefinitionId Turret = new("turret");

    /// <summary>
    /// Wood, Ore and Crystal with their Deposit yields; an HQ, a Wood Station (50 Wood, 10 s) and a
    /// Turret (at most one per Side); the shipped construction, placement and recovery rules; no Robots or recipes.
    /// </summary>
    public static MatchDefinitions Definitions() => new(
        new MatchRulesRecord
        {
            StartingStockpile = [new GoodAmount(new DefinitionId("wood"), 200), new GoodAmount(new DefinitionId("ore"), 100)],
            ConstructionMaxSpeedMultiplier = 2f,
            ConstructionAdditionalBuilderDecay = 0.5f,
            PlacementBoundsMargin = 0.5f,
            PlacementRobotClearancePadding = 0.2f,
            PlacementBuildingClearancePadding = 0.5f,
            PlacementDepositClearancePadding = 0.3f,
            PlacementObstacleClearancePadding = 0.2f,
            RecoveryDelaySeconds = 5f,
            BuildingRegenFractionPerSecond = 0.02f,
            DeconstructRefundFraction = 0.5f,
            DeconstructDurationFraction = 0.5f,
            RemovalUnderAttackSeconds = 5f,
        },
        new BotTuningRecord(),
        goods:
        [
            new GoodRecord { Id = new DefinitionId("wood"), DepositYield = WoodYield },
            new GoodRecord { Id = new DefinitionId("ore"), DepositYield = OreYield },
            new GoodRecord { Id = new DefinitionId("crystal"), DepositYield = CrystalYield },
        ],
        robots: [],
        buildings:
        [
            new BuildingRecord { Id = Hq, IsHq = true, MaxPerSide = 2, Buildable = true, MaxHp = 1000, ConstructionSeconds = 60f, FootprintWidth = 4f, FootprintDepth = 4f,
                Cost = [new GoodAmount(new DefinitionId("wood"), 150), new GoodAmount(new DefinitionId("ore"), 100)] },
            new BuildingRecord { Id = Station, Buildable = true, MaxHp = 200, ConstructionSeconds = 10f, FootprintWidth = 3f, FootprintDepth = 3f,
                Cost = [new GoodAmount(new DefinitionId("wood"), 50)] },
            new BuildingRecord { Id = Turret, Buildable = true, MaxPerSide = 1, MaxHp = 300, ConstructionSeconds = 8f, FootprintWidth = 2f, FootprintDepth = 2f,
                Cost = [new GoodAmount(new DefinitionId("wood"), 30), new GoodAmount(new DefinitionId("ore"), 20)] },
        ],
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

    /// <summary>The Goods <paramref name="side"/> holds, side-wide.</summary>
    public static GoodAmounts GoodsOf(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide);
}
