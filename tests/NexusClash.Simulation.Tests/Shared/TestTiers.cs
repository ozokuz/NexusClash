using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using Xunit;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>What a player of a <see cref="TestColonies"/> match does to grow the HQ, and what comes of it.</summary>
internal static class TestTiers
{
    private static readonly ValueList<BillLineRecord> _settlementBill = ShippedDefinitions.Create().ModeOrDefault(TestColonies.Mode).Tiers!.Steps[LongTiers.Settlement].Bill;

    /// <summary>Everything the Bill of a Settlement asks for, each choice of it.</summary>
    public static readonly GoodAmounts SettlementGoods = [.. _settlementBill.SelectMany(line => line.Choices)];

    /// <summary>The line of that Bill with a choice: Planks, or Metal.</summary>
    public static readonly (GoodAmount Planks, GoodAmount Metal) FirstLine = (_settlementBill[0].Choices[0], _settlementBill[0].Choices[1]);

    /// <summary>
    /// A colony at <paramref name="tier"/> with exactly <paramref name="goods"/> in its HQ, meals for everybody in a Granary aside unless it isn't
    /// <paramref name="fed"/>, and two who haul for it. It has come through a Storm safely, which a Settlement wants.
    /// </summary>
    public static Match Begin(GoodAmounts goods, int tier = LongTiers.Outpost, bool fogOfWar = false, bool fed = true)
    {
        Match match = TestColonies.Begin(fogOfWar: fogOfWar, haulers: 2, tier: tier);
        match.StageSafeStorms(SideId.Cyan, 1);
        TestMatches.SetGoods(match, SideId.Cyan, goods);
        if (fed)
        {
            Feed(match);
        }

        return match;
    }

    /// <summary>Puts up a Granary with 40 meals, which no Bill asks for.</summary>
    public static void Feed(Match match)
    {
        EntityId granary = match.AddBuilding(SideId.Cyan, new DefinitionId("granary"), new Vector3(-20f, 0f, -26f));
        match.StageGoods(granary, StoreRole.Larder, [new GoodAmount(new DefinitionId("rations"), 40)]);
    }

    /// <summary>What Cyan has besides the meals in its Granary, which nobody ate yet.</summary>
    public static GoodAmounts GoodsBesideMeals(Match match) => TestMatches.GoodsOf(match, SideId.Cyan).Less(new DefinitionId("rations"), 40);

    public static OrderRejection Start(Match match, EntityId? hq = null) => Give(match, MatchOrder.StartUpgrade(SideId.Cyan, hq ?? TestColonies.HqOf(match)));

    public static OrderRejection Choose(Match match, int line, DefinitionId good) =>
        Give(match, MatchOrder.ChooseBillLine(SideId.Cyan, TestColonies.HqOf(match), line, good));

    public static OrderRejection Give(Match match, MatchOrder order) => TestMatches.Order(match, SideId.Cyan, order).Rejection;

    public static void Destroy(Match match, EntityId building) => Assert.Equal(OrderRejection.None, Give(match, MatchOrder.DebugDestroy(SideId.Cyan, building)));

    /// <summary>What has been brought for the Bill on <paramref name="hq"/>.</summary>
    public static GoodAmounts Paid(Match match, EntityId? hq = null) => TestColonies.In(match, hq ?? TestColonies.HqOf(match), StoreRole.Bill);

    public static SideView SideAsSeenBy(Match match, SideId viewer, SideId side = SideId.Cyan) => Observer.Observe(match, Viewer.Of(viewer)).SideOf(side)!;

    public static int TierOf(Match match) => match.ProgressOf(SideId.Cyan).Tier;

    public static bool IsClosed(Match match) => SideAsSeenBy(match, SideId.Cyan).Tier!.ClosedSeconds > 0f;

    /// <summary>Runs until the HQ closes for its next Tier.</summary>
    public static void RunUntilClosed(Match match) => Assert.True(TestMatches.RunUntil(match, () => IsClosed(match), 90f), $"Only {Paid(match)} was brought.");

    /// <summary>A second, finished HQ of Cyan's far from the first.</summary>
    public static EntityId SecondHq(Match match) => match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-20f, 0f, 20f));
}
