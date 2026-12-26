using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Truce Fair: what one brings earns tokens, and the tokens buy what lies there, also what a rival brought.</summary>
public sealed class TruceFairTests
{
    private static readonly HoldFair _fair = new(
        [new(TestLongEvents.Planks, Tokens: 2, Lot: 2, Stock: 0), new(TestColonies.Stone, Tokens: 1, Lot: 4, Stock: 4)], Wares: 2, DoubleFirst: 3, SellPerMille: 1500, PerTrip: 5, LeastSold: 3, KindsRenown: 1, StonesRadius: 9f, TestColonies.Stone, ChangePerMille: 500);

    [Fact]
    public void TheFirstOfEachGoodEarnDoubleAndTokensBuyWhatLiesThere()
    {
        Match match = Open();
        (int planks, int stone) = (WareOf(match, TestLongEvents.Planks), WareOf(match, TestColonies.Stone));
        Assert.Equal(OrderRejection.NotAffordable, TestLongEvents.Choose(match, SideId.Cyan, stone));
        Bring(match, SideId.Cyan, TestLongEvents.Planks);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[planks].Count == 5, 40f));

        // 3 at 4 tokens and 2 at 2.
        Assert.Equal(16, Of(match, SideId.Cyan).Said);
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Cyan, stone));
        Assert.Equal((10, 4), (Of(match, SideId.Cyan).Said, TestLongEvents.OnGround(match)[TestColonies.Stone]));
        Assert.Equal(OrderRejection.NothingLeftThere, TestLongEvents.Choose(match, SideId.Cyan, stone));

        // A rival buys what Cyan sold.
        Bring(match, SideId.Orange, TestColonies.Stone);
        Assert.True(TestMatches.RunUntil(match, () => TestLongEvents.Choose(match, SideId.Orange, planks) == OrderRejection.None, 40f));
        Assert.Equal(2, TestLongEvents.OnGround(match)[TestLongEvents.Planks]);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WhoeverSoldTheMostKindsHasRenownAndLeftTokensAreChanged()
    {
        Match match = Open();
        Bring(match, SideId.Cyan, TestLongEvents.Planks);
        Bring(match, SideId.Cyan, TestColonies.Stone);
        Bring(match, SideId.Orange, TestColonies.Stone);
        Assert.True(TestMatches.RunUntil(match, () => Of(match, SideId.Cyan).Score == 2 && Of(match, SideId.Orange).Score == 1, 40f));
        (int cyan, int orange) = (0, 0);
        while (match.CurrentEvent?.Contest != null)
        {
            (cyan, orange) = (Of(match, SideId.Cyan).Said, Of(match, SideId.Orange).Said);
            TestLongEvents.Run(match, 0.1f);
        }

        Assert.Equal((1, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Equal((cyan / 2) + (orange / 2), match.Piles.Where(pile => Vector3.Distance(pile.Position, TestLongEvents.Middle) < _fair.StonesRadius).Sum(pile => pile.Amount));
    }

    private static Match Open()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_fair, 60));
        TestLongEvents.Run(match, 0.1f);
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-12f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 5), new GoodAmount(TestColonies.Stone, 5));
        TestLongEvents.Depot(match, SideId.Orange, new Vector3(22f, 0f, 0f), new GoodAmount(TestColonies.Stone, 5));
        return match;
    }

    private static void Bring(Match match, SideId side, DefinitionId good) =>
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, good, TestLongEvents.Units(match, side, 1, new Vector3(side == SideId.Cyan ? -8f : 18f, 0f, 0f))));

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);

    private static FieldSide Of(Match match, SideId side) => Seen(match).Sides.FirstOrDefault(each => each.Side == side);

    private static int WareOf(Match match, DefinitionId good) => Array.FindIndex([.. Seen(match).Parts], part => part.Good == good);
}
