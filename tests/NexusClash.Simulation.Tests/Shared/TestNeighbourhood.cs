using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Matches in <see cref="TestEconomy"/>'s Match mode where good neighbours save input, chimneys smoke, buildings can be made Bigger and Sides
/// trade over the fence. The Kitchen (1 Wood + 1 Ore → 1 Crystal in 1 s, or 2 Ore → 1 Metal in 1 s) minds smoke, the Metal Factory has a chimney. All are 3 by 3.
/// </summary>
internal static class TestNeighbourhood
{
    public const int CycleTicks = TickRate.TicksPerSecond;
    public const int BiggerSeconds = 4;
    public const int BiggerCredits = 100;

    public static readonly DefinitionId Kitchen = new("test_kitchen");
    public static readonly DefinitionId Soup = new("test_soup");
    public static readonly DefinitionId Stew = new("test_stew");

    /// <summary>Where a Kitchen stands, and the middles of the places whose edges it shares.</summary>
    public static readonly Vector3 Middle = new(0.5f, 0f, 0.5f);
    public static readonly Vector3 West = new(-2.5f, 0f, 0.5f);
    public static readonly Vector3 East = new(3.5f, 0f, 0.5f);
    public static readonly Vector3 North = new(0.5f, 0f, -2.5f);
    public static readonly Vector3 South = new(0.5f, 0f, 3.5f);

    public static EconomyRecord Economy { get; } = TestEconomy.Economy with
    {
        StockpileRoom = 1000,
        Land = TestLand.Land,
        Neighbourhood = new NeighbourhoodRecord { MostGoodNeighbours = 2, FreeBatchEvery = 5, SmokeSlowsPerMille = 250, TradesOverTheFence = true },
        Bigger = new BiggerRecord { Times = 2, Credits = BiggerCredits, CostPerMille = 500, Seconds = BiggerSeconds },
    };

    /// <summary>The same with a public Worth, in which a building counts for what it cost.</summary>
    public static EconomyRecord WithWorth { get; } = Economy with
    {
        Worth = new WorthRecord { ClaimCredits = 100, BuildingSharePerMille = 1000, DebtFactor = 1, UpdateSeconds = 1 },
    };

    public static MatchDefinitions NeighbourDefinitions(EconomyRecord? economy = null)
    {
        MatchDefinitions from = TestEconomy.Definitions(economy ?? Economy);
        BuildingRecord factory = from.GetBuilding(TestMatches.MetalFactory);
        BuildingRecord kitchen = factory with { Id = Kitchen, MindsSmoke = true, Cost = ShippedGoods.Of(wood: 20, ore: 10) };
        return from.With(
            buildings: [.. from.Buildings.Select(building => building.Id == factory.Id ? building with { HasChimney = true } : building), kitchen],
            recipes:
            [
                .. from.Recipes,
                new FactoryRecipeRecord { Id = Soup, Factory = Kitchen, Inputs = ShippedGoods.Of(wood: 1, ore: 1), Outputs = ShippedGoods.Of(crystal: 1), CycleSeconds = 1f },
                new FactoryRecipeRecord { Id = Stew, Factory = Kitchen, Inputs = ShippedGoods.Of(ore: 2), Outputs = ShippedGoods.Of(metal: 1), CycleSeconds = 1f },
            ],
            factions: [.. from.Factions.Select(faction => faction with { Buildings = [.. faction.Buildings, Kitchen] })]);
    }

    /// <summary>A match on flat ground without HQs; every Side holds 50 Wood and 50 Ore.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.OneVsOne, MatchDefinitions? definitions = null, bool fogOfWar = false)
    {
        Match match = new(
            new MatchStartSettings(format, 7) { Mode = TestEconomy.Mode.Id, MapSize = new(32f, 32f), FogOfWar = fogOfWar },
            definitions ?? NeighbourDefinitions(),
            TestMaps.FlatPathfinder(32, 32));
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 50, ore: 50));
        }

        return match;
    }

    /// <summary>The batches <paramref name="factory"/> finishes while <paramref name="ticks"/> pass, told by the Crystal of its Side.</summary>
    public static int CrystalMadeIn(Match match, SideId side, int ticks)
    {
        int before = TestMatches.GoodsOf(match, side)[ShippedGoods.Crystal];
        TestMatches.RunTicks(match, ticks);
        return TestMatches.GoodsOf(match, side)[ShippedGoods.Crystal] - before;
    }
}
