using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Burning Warehouse's kind of contest: carry out what the fire hasn't reached yet, or hold the fire up for everybody.</summary>
public sealed class WarehouseTests
{
    private const int RowSeconds = 12;

    /// <summary>The row at the back has Ore, the one at the door Wood. Without a Rumour, as fires have none.</summary>
    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_fire"),
        RumourSeconds = 0,
        StaySeconds = 60,
        Places = [PlaceSharing.Everyone],
        Contest = new EmptyRows([new CrateRow(12, 12, Amount: 3), new CrateRow(10, 10, Amount: 5)], CratesPerRow: 2, RowSeconds, [ShippedGoods.Wood], BucketAmount: 5, BucketSeconds: 9),
    });

    [Fact]
    public void WhatIsCarriedHomeInTimeIsOnesOwn()
    {
        Match match = Open();
        EntityId[] workers = TestMapEvents.Workers(match, SideId.Orange, 3);
        Assert.Equal(OrderRejection.None, Fetch(match, SideId.Orange, 0, workers));
        TestKeyframes.AssertPlaysOn(match, Create, each => TestMatches.RunUntil(each, () => Seen(each).Rows.Sum(row => row.Left) == 1, RowSeconds));

        // Two found Ore, and the third took what comes next.
        Assert.Equal([(ShippedGoods.Ore, 0), (ShippedGoods.Wood, 1)], Seen(match).Rows.Select(row => (row.Good, row.Left)));
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, 40));
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Equal((SideId.Orange, 4), match.LastEvent!.Sides.Select(share => (share.Side, share.Score)).Single());
        Assert.Equal((40 + (2 * 3), 40 + (2 * 5)), (Have(match, SideId.Orange, ShippedGoods.Ore), Have(match, SideId.Orange, ShippedGoods.Wood)));
        Assert.All(workers, worker => Assert.False(match.IsAtMapEvent(worker)));
    }

    [Fact]
    public void ABucketHoldsTheFireUpForEverybody()
    {
        Match match = Open();
        EntityId[] workers = TestMapEvents.Workers(match, SideId.Cyan, 1);
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, workers);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Taken.Any(taker => taker is { Side: SideId.Cyan, Buckets: 1 }), RowSeconds));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, workers, new Vector3(10f, 0f, 10f), 1f, 0.5f));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + RowSeconds + 2);
        Assert.False(Seen(match).Rows[0].IsBurnt);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + RowSeconds + 9 + 1);
        Assert.True(Seen(match).Rows[0].IsBurnt);
    }

    /// <summary>A crate is nobody's before it is home: a Worker that is called away puts it down.</summary>
    [Fact]
    public void AWorkerThatIsCalledAwayPutsItsCrateDown()
    {
        Match match = Open();
        EntityId[] workers = TestMapEvents.Workers(match, SideId.Orange, 1);
        Fetch(match, SideId.Orange, 0, workers);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Rows[0].Left == 1, 10));
        TestMatches.Order(match, SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, workers, new Vector3(10f, 0f, 10f), 1f, 0.5f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal((ShippedGoods.Ore, 3), match.Piles.Select(pile => (pile.Good, pile.Amount)).Single());
        Assert.Equal(40, Have(match, SideId.Orange, ShippedGoods.Ore));
    }

    private static Match Create() => TestMapEvents.OnFlatGround(_events);

    private static Match Open()
    {
        Match match = Create();
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static EmptyRowsView Seen(Match match) => Assert.IsType<EmptyRowsView>(TestMapEvents.Seen(match, SideId.Cyan).Current!.Contest);

    private static int Have(Match match, SideId side, DefinitionId good) => match.Goods.Available(side, GoodsContext.SideWide, good);

    private static OrderRejection Fetch(Match match, SideId side, int row, params EntityId[] workers) =>
        TestMatches.Order(match, side, MatchOrder.FetchFromEvent(side, workers, TestMapEvents.Seen(match, null).Current!.Id, row)).Rejection;
}
