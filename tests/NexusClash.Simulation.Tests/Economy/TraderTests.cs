using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Traders: when they come, whom they serve, and that they stop when they have nothing left.</summary>
public sealed class TraderTests
{
    [Fact]
    public void ATraderIsAnnouncedToEveryoneBeforeItLandsAndLeavesInTime()
    {
        EventTimesRecord times = TestDeals.Traders.Times;
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.WithTraders(), fogOfWar: true);
        TestMatches.RunTicks(match, (int)times.AnnouncedAt(0));
        Assert.Null(match.Trader);
        TestMatches.RunTicks(match, 1);

        TraderVisit visit = match.Trader!;
        Assert.False(match.HasTraderLanded);
        foreach (SideId? viewer in (SideId?[])[SideId.Cyan, SideId.Orange, null])
        {
            MarketView market = TestDeals.Seen(match, viewer).Market!;
            Assert.Equal((visit, match.Landings[0]), (market.Trader, market.Landings[0]));
            Assert.Equal(visit.Good, Assert.IsType<TraderAnnounced>(market.Ticker[^1]).Good);
        }

        TestMatches.RunTicks(match, (int)(times.ComesAt(0) - match.Tick));
        Assert.True(match.HasTraderLanded);
        TestMatches.RunTicks(match, (int)(times.GoesAt(0) - match.Tick) + 1);
        Assert.Null(match.Trader);
        TestMatches.RunTicks(match, (int)(times.AnnouncedAt(1) - match.Tick) + 1);
        Assert.NotEqual(visit.Id, match.Trader!.Id);
    }

    /// <summary>It wants what every Side can make for more than the Market pays, and brings what nobody can make for less than it asks.</summary>
    [Fact]
    public void WhatATraderDealsInIsFairAndWorthTheWay()
    {
        HashSet<DefinitionId> wanted = [];
        HashSet<DefinitionId> brought = [];
        for (int seed = 1; seed <= 24; seed++)
        {
            Match match = TestDeals.OnFlatGround(seed, definitions: TestDeals.WithTraders(traders => traders with { WantsPerMille = 500 }));
            TestMatches.RunTicks(match, (int)TestDeals.Traders.Times.AnnouncedAt(0) + 1);
            TraderVisit visit = match.Trader!;
            Credits price = Credits.Of(match.Definitions.GetGood(visit.Good).Price);
            Assert.True(visit.Wants ? visit.Each > price : visit.Each < price, $"{visit} is no better than the Market.");
            (visit.Wants ? wanted : brought).Add(visit.Good);
        }

        Assert.Equal([ShippedGoods.Ore, ShippedGoods.Wood], wanted.OrderBy(good => good.Value));
        Assert.NotEmpty(brought);
        Assert.Empty(brought.Intersect(wanted));
    }

    [Fact]
    public void WorkersAreServedInTheOrderTheyCameUntilTheTraderHasEnough()
    {
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.WithTraders());
        TestMatches.RunTicks(match, (int)TestDeals.Traders.Times.AnnouncedAt(0) + 1);
        TraderVisit visit = match.Trader!;
        int bills = (visit.Left + TestDeals.Traders.GoodsPerBill - 1) / TestDeals.Traders.GoodsPerBill;

        // One Orange Worker is nearest; then all of Cyan's; the last Orange one comes too late for anything.
        EntityId first = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(0f, 0f, 7f));
        EntityId[] cyan = [.. Enumerable.Range(0, bills).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-12f, 0f, (i * 1.5f) - 4f)))];
        EntityId last = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(21f, 0f, 0f));
        EntityId fighter = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(21f, 0f, 4f));
        Dictionary<SideId, int> before = [];
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Orange])
        {
            TestMatches.SetGoods(match, side, [new GoodAmount(visit.Good, 40)]);
            before[side] = 40;
        }

        Credits opening = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, Send(match, SideId.Cyan, visit.Id, cyan));
        Assert.Equal(OrderRejection.CannotRace, Send(match, SideId.Orange, visit.Id, fighter));
        Assert.Equal(OrderRejection.None, Send(match, SideId.Orange, visit.Id, first, last));
        Assert.Equal((bills, 2), (match.SentTo(visit.Id, SideId.Cyan), match.SentTo(visit.Id, SideId.Orange)));

        // Nobody is served before it lands.
        TestMatches.RunTicks(match, (int)(visit.LandsAt - match.Tick));
        Assert.Equal(visit.Left, match.Trader!.Left);
        Assert.True(match.RaceOf(first)!.Value.HasArrived);
        TestMatches.RunTicks(match, 1);
        Assert.Null(match.RaceOf(first));
        Assert.Equal(35, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, visit.Good));

        Assert.True(TestMatches.RunUntil(match, () => match.Trader == null, 18f), "The Trader didn't run out.");
        Assert.True(match.Tick < visit.LeavesAt);
        Assert.Equal(visit.Left - 5, 40 - match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, visit.Good));
        Assert.Equal(opening + new Credits(visit.Each.Hundredths * 5), TestLand.CreditsOf(match, SideId.Orange));

        // Whoever still waited is free again.
        Assert.All((EntityId[])[.. cyan, last], unit => Assert.Null(match.RaceOf(unit)));
        Assert.Equal(OrderRejection.InvalidTarget, Send(match, SideId.Orange, visit.Id, last));
    }

    /// <summary>A Side that can't pay loses its turn but takes none of the others' time; one that can pay for part gets that.</summary>
    [Fact]
    public void ABillIsForWhatItsSideCanPay()
    {
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.WithTraders(traders => traders with { WantsPerMille = 0 }));
        TestMatches.RunTicks(match, (int)TestDeals.Traders.Times.AnnouncedAt(0) + 1);
        TraderVisit visit = match.Trader!;
        EntityId poor = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-6f, 0f, 0f));
        EntityId some = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 0f));
        match.BooksOf(SideId.Cyan)!.TryPay(TestLand.CreditsOf(match, SideId.Cyan));
        match.BooksOf(SideId.Orange)!.TryPay(TestLand.CreditsOf(match, SideId.Orange) - new Credits(visit.Each.Hundredths * 2));
        int stored = match.Goods.Available(SideId.Orange, GoodsContext.SideWide, visit.Good);
        Send(match, SideId.Cyan, visit.Id, poor);
        Send(match, SideId.Orange, visit.Id, some);

        TestMatches.RunTicks(match, (int)(visit.LandsAt - match.Tick) + 1);

        Assert.Equal((null, null), (match.RaceOf(poor), match.RaceOf(some)));
        Assert.Equal(visit.Left - 2, match.Trader!.Left);
        Assert.Equal(stored + 2, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, visit.Good));
        Assert.Equal(default, TestLand.CreditsOf(match, SideId.Orange));
    }

    private static OrderRejection Send(Match match, SideId side, EntityId place, params EntityId[] units) =>
        TestMatches.Order(match, side, MatchOrder.JoinRace(side, units, place)).Rejection;
}
