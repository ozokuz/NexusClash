using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestEconomy"/>'s Match mode with Claims, Charters, Freight and a Warehouse, on flat ground.</summary>
internal static class TestLand
{
    public const int OpeningClaims = 3;
    public const int StakeSeconds = 5;
    public const int TakeDownSeconds = 4;

    public const int WarehouseRoom = 100;

    /// <summary>What one piece costs for each ten cells, in hundredths of a Credit.</summary>
    public const int FreightRate = 20;

    public static readonly DefinitionId Warehouse = new("test_warehouse");

    public static LandRecord Land { get; } = new()
    {
        OpeningClaims = OpeningClaims,
        ClaimsPerCharter = 2,
        Charters = [new CharterRecord(100, ShippedGoods.Of(wood: 10)), new CharterRecord(200, ShippedGoods.Of(ore: 10))],
        StakeSeconds = StakeSeconds,
        TakeDownSeconds = TakeDownSeconds,
    };

    public static MatchDefinitions Definitions(LandRecord? land = null, EconomyRecord? economy = null)
    {
        MatchDefinitions from = TestEconomy.Definitions();
        economy = (economy ?? TestEconomy.Economy) with
        {
            Land = land ?? Land,
            Freight = new FreightRecord { HundredthsPerGood = FreightRate, Cells = 10 },
        };
        BuildingRecord shed = from.GetBuilding(TestMatches.Shed);
        return from.With(
            buildings:
            [
                .. from.Buildings,
                shed with { Id = Warehouse, WidthCells = 4, DepthCells = 4, StockpileRoom = WarehouseRoom, Cost = ShippedGoods.Of(wood: 40) },
            ],
            modes: [.. from.Modes.Select(mode => mode.Id != TestEconomy.Mode.Id ? mode : mode with { Economy = economy, Victory = TestEconomy.VictoryOf(economy), Logistics = LogisticsKind.FreightedStockpile, Buildings = [Warehouse] })]);
    }

    /// <summary>A match, 1v1 by default, on <paramref name="size"/> m of flat ground without HQs, Units or Deposits; every Side opens with 500 Credits, 20 Wood and 20 Ore.</summary>
    public static Match OnFlatGround(int size = 48, bool fogOfWar = false, MatchDefinitions? definitions = null, ValueList<DefinitionId>? factions = null,
        MatchFormat format = MatchFormat.OneVsOne) => new(
        new MatchStartSettings(format, 7) { Mode = TestEconomy.Mode.Id, MapSize = new(size, size), FogOfWar = fogOfWar, Factions = factions ?? [] },
        definitions ?? Definitions(),
        TestMaps.FlatPathfinder(size, size));

    /// <summary>Orders <paramref name="worker"/> to stake <paramref name="building"/> at the cells nearest <paramref name="at"/> and runs the tick it applies in.</summary>
    public static OrderOutcome Stake(Match match, EntityId worker, DefinitionId building, Vector3 at)
    {
        SideId side = match.GetUnit(worker).Side;
        return TestMatches.Order(match, side, StakeOrder(match, worker, building, at));
    }

    public static MatchOrder StakeOrder(Match match, EntityId worker, DefinitionId building, Vector3 at) =>
        MatchOrder.SetStake(match.GetUnit(worker).Side, [worker], building, match.BuildGrid.Near(match.Definitions.GetBuilding(building), at));

    /// <summary>A Worker of <paramref name="side"/> beside <paramref name="at"/>, in reach of a 3 by 3 building there.</summary>
    public static EntityId WorkerAt(Match match, SideId side, Vector3 at) => match.SpawnUnit(side, TestMatches.Worker, at + new Vector3(2.5f, 0f, side == SideId.Cyan ? 0f : 1f));

    public static void RunSeconds(Match match, float seconds) => TestMatches.RunTicks(match, (int)(seconds * TickRate.TicksPerSecond));

    public static Credits CreditsOf(Match match, SideId side) => match.BooksOf(side)!.Credits;
}
