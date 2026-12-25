using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in a test Match mode with a Market and without combat, on flat ground.</summary>
internal static class TestEconomy
{
    public const int Room = 60;
    public const int SettlementSeconds = 10;

    public static EconomyRecord Economy { get; } = new()
    {
        OpeningCredits = 500,
        StockpileRoom = Room,
        SettlementSeconds = SettlementSeconds,
        SaleFeePerMille = 50,
        ShelfDriftPerMille = 100,
        ExchangeCells = 6,
        ExchangeClearCells = 2,
        LineTradesPerSecond = 5,
        LineTradeAmount = 3,
        PriceSampleSeconds = 5,
        PriceSamples = 36,
        LargeTrade = 10,
        TickerLength = 8,
    };

    public static MatchModeRecord Mode { get; } = TestMatches.ShortCombat with { Id = new DefinitionId("test_economy"), IsCombatOff = true, Economy = Economy };

    /// <summary>
    /// The test definitions with Wood at 10 Credits (40 on the Shelf), Ore at 12 (40) and Crystal at 30 (20); Metal and Ammo aren't traded.
    /// Upkeep is 1 Wood for each 2 Units, and a Side opens with 20 Wood and 20 Ore.
    /// </summary>
    public static MatchDefinitions Definitions(EconomyRecord? economy = null) => TestMatches.Definitions()
        .WithFaction(faction => faction with { Upkeep = new UpkeepRecord(ShippedGoods.Wood, 2), OpeningGoods = ShippedGoods.Of(wood: 20, ore: 20) })
        .With(
            goods: [.. TestMatches.Definitions().Goods.Select(Priced)],
            modes: [TestMatches.ShortCombat, Mode with { Economy = economy ?? Economy, Victory = VictoryOf(economy) }]);

    /// <summary>How a mode with <paramref name="economy"/> is won: by buyouts when it has the rules for them.</summary>
    public static VictoryRuleKind VictoryOf(EconomyRecord? economy) => economy?.Buyouts != null ? VictoryRuleKind.Buyout : VictoryRuleKind.HqDestruction;

    public static Match OnFlatGround(EconomyRecord? economy = null, bool fogOfWar = false, MatchFormat format = MatchFormat.OneVsOne) =>
        OnFlatGround(Definitions(economy), fogOfWar, format);

    public static Match OnFlatGround(MatchDefinitions definitions, bool fogOfWar = false, MatchFormat format = MatchFormat.OneVsOne) => new(
        new MatchStartSettings(format, 7) { Mode = Mode.Id, MapSize = new(32f, 32f), FogOfWar = fogOfWar },
        definitions,
        TestMaps.FlatPathfinder(32, 32));

    public static OrderRejection Buy(Match match, DefinitionId good, int amount, SideId side = SideId.Cyan) =>
        TestMatches.Order(match, side, MatchOrder.BuyGood(side, good, amount)).Rejection;

    public static OrderRejection Sell(Match match, DefinitionId good, int amount, SideId side = SideId.Cyan) =>
        TestMatches.Order(match, side, MatchOrder.SellGood(side, good, amount)).Rejection;

    /// <summary>Runs up to and with the tick of the next settlement.</summary>
    public static void RunToSettlement(Match match)
    {
        int ticks = SettlementSeconds * TickRate.TicksPerSecond;
        TestMatches.RunTicks(match, ticks - (int)(match.Tick % ticks));
    }

    private static GoodRecord Priced(GoodRecord good) =>
        good.Id == ShippedGoods.Wood ? good with { Price = 10, NormalShelf = 40 }
        : good.Id == ShippedGoods.Ore ? good with { Price = 12, NormalShelf = 40 }
        : good.Id == ShippedGoods.Crystal ? good with { Price = 30, NormalShelf = 20 }
        : good;
}
