using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A Rush Order (<see cref="RushOrders"/>): everybody who carries serves one building, and takes from the others.</summary>
public sealed class RushOrderTests
{
    private static readonly DefinitionId _rushOrder = new("rush_order");

    [Fact]
    public void IdleWorkersBringASiteWhatItLacksEvenOutOfOtherTraysAndBuildIt()
    {
        Match match = TestColonies.Begin();
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, 0f)).Created;
        EntityId other = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-8f, 0f, 10f));
        EntityId hq = TestColonies.HqOf(match);
        TestColonies.Empty(match, hq);
        GoodAmounts bill = match.Definitions.GetBuilding(TestColonies.Depot).Cost;
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, bill[TestColonies.Planks])]);
        match.StageGoods(other, StoreRole.InTray, [new GoodAmount(TestColonies.Stone, bill[TestColonies.Stone])]);

        Assert.Equal(OrderRejection.NeedsTechnology, Rush(match, site));
        match.StageTechnologies(SideId.Cyan, _rushOrder);
        Assert.Equal(OrderRejection.None, Rush(match, site));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 110f));
        Assert.Equal(0, TestColonies.In(match, other, StoreRole.InTray)[TestColonies.Stone]);

        // One in each cycle, however short it was.
        Assert.Equal(OrderRejection.AlreadyRushed, Rush(match, other));
        match.Weather!.Expect(match.Weather.Number + 1);
        Assert.Equal(OrderRejection.None, Rush(match, other));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void CartsLeaveTheirLinesAndBringItWhatLiesFarAway()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        match.StageTechnologies(SideId.Cyan, _rushOrder);
        TestCarts.Draw(match, east, west, TestCarts.Ore);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(18f, 0f, 20f));
        Assert.Equal(OrderRejection.None, Rush(match, mill));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart).Load?.Good == TestCarts.Wood, 60f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0 || TestColonies.In(match, mill, StoreRole.InTray).Total > 0, 60f), TestCarts.Describe(TestCarts.CartOf(match, cart)));

        // Then it goes back to its line.
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart).Load?.Good == TestCarts.Ore, 120f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
        Assert.Null(match.FindGoodsError());
    }

    private static OrderRejection Rush(Match match, EntityId building) => TestMatches.Order(match, SideId.Cyan, MatchOrder.Rush(SideId.Cyan, building)).Rejection;
}
