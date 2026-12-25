using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Races to a Trader: what a Hero counts for, who goes first in a tie, and what sending more helps.</summary>
public sealed class RaceTests
{
    private const int Bill = 5;

    /// <summary>It is as good as two Workers in what everybody reads and in what it trades; one that carries more trades its full load.</summary>
    [Theory]
    [InlineData(null, 2 * Bill)]
    [InlineData(14, 14)]
    public void AHeroCountsForTwoWorkers(int? capacity, int traded)
    {
        Match match = OnFlatGround(capacity is int most ? new PassiveHauling(1f, 1f, 1f, most) : null);
        TraderVisit visit = Announce(match);
        UnitState hero = TestTradingHero.Spawn(match, new Vector3(-5f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 0f));
        Send(match, SideId.Cyan, visit.Id, hero.Id);
        Send(match, SideId.Orange, visit.Id, worker);

        foreach (SideId? viewer in (SideId?[])[SideId.Cyan, SideId.Orange, null])
        {
            Assert.Equal([new RaceCount(SideId.Cyan, 2), new RaceCount(SideId.Orange, 1)], TestDeals.Seen(match, viewer).Market!.SentToTrader);
        }

        RunUntilLanded(match, visit);
        Assert.Equal((traded, 0), (SoldBy(match, SideId.Cyan, visit), SoldBy(match, SideId.Orange, visit)));
        Assert.Equal([new RaceCount(SideId.Orange, 1)], TestDeals.Seen(match, SideId.Cyan).Market!.SentToTrader);
    }

    [Fact]
    public void OfTwoThatComeInOneTickTheFirstSeatsIsServedFirst()
    {
        Match match = OnFlatGround();
        TraderVisit visit = Announce(match);
        EntityId orange = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(8f, 0f, 0f));
        EntityId cyan = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, 0f));
        match.Submit(SideId.Orange, MatchOrder.JoinRace(SideId.Orange, [orange], visit.Id));
        match.Submit(SideId.Cyan, MatchOrder.JoinRace(SideId.Cyan, [cyan], visit.Id));
        RunUntilLanded(match, visit, before: 1);
        Assert.Equal(match.RaceOf(orange)!.Value.ArrivedAt, match.RaceOf(cyan)!.Value.ArrivedAt);

        TestMatches.RunTicks(match, 1);
        Assert.Equal((Bill, 0), (SoldBy(match, SideId.Cyan, visit), SoldBy(match, SideId.Orange, visit)));
        TestLand.RunSeconds(match, 1);
        Assert.Equal((Bill, Bill), (SoldBy(match, SideId.Cyan, visit), SoldBy(match, SideId.Orange, visit)));
    }

    /// <summary>More Workers sent late are served after everyone who was there, and get what is left.</summary>
    [Fact]
    public void WorkersSentLateWaitBehindThoseThatAreThere()
    {
        Match match = OnFlatGround();
        TraderVisit visit = Announce(match);
        EntityId early = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(5f, 0f, 0f));
        EntityId[] waiting = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, i * 2f)))];
        EntityId[] late = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(8f, 0f, (i * 2f) - 3f)))];
        Send(match, SideId.Orange, visit.Id, early);
        Send(match, SideId.Cyan, visit.Id, waiting);
        Assert.True(TestMatches.RunUntil(match, () => waiting.All(unit => match.RaceOf(unit)!.Value.HasArrived), 8f));
        Send(match, SideId.Orange, visit.Id, late);
        Assert.Equal((2, 5), (match.SentTo(visit.Id, SideId.Cyan), match.SentTo(visit.Id, SideId.Orange)));

        RunUntilLanded(match, visit);
        TestLand.RunSeconds(match, 2);
        Assert.Equal((2 * Bill, Bill), (SoldBy(match, SideId.Cyan, visit), SoldBy(match, SideId.Orange, visit)));
        Assert.True(TestMatches.RunUntil(match, () => match.Trader == null, 12f));
        Assert.Equal(visit.Left - (2 * Bill), SoldBy(match, SideId.Orange, visit));
    }

    private static Match OnFlatGround(AbilityEffect? passive = null) => TestDeals.OnFlatGround(definitions: TestTradingHero.Definitions(
        passive, edit: economy => economy with { Traders = TestDeals.Traders with { LeastWorth = 600, MostWorth = 700 } }));

    private static TraderVisit Announce(Match match)
    {
        TestMatches.RunTicks(match, (int)TestDeals.Traders.Times.AnnouncedAt(0) + 1);
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Orange])
        {
            TestMatches.SetGoods(match, side, [new GoodAmount(match.Trader!.Good, 100)]);
        }

        return match.Trader!;
    }

    private static void Send(Match match, SideId side, EntityId place, params EntityId[] units) =>
        Assert.True(TestMatches.Order(match, side, MatchOrder.JoinRace(side, units, place)).Succeeded);

    private static void RunUntilLanded(Match match, TraderVisit visit, int before = 0) => TestMatches.RunTicks(match, (int)(visit.LandsAt - match.Tick) + 1 - before);

    private static int SoldBy(Match match, SideId side, TraderVisit visit) => 100 - match.Goods.Available(side, GoodsContext.SideWide, visit.Good);
}
