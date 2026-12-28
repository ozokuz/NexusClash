using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Deposits that run out, grow back or give without end, where ground takes Claims and Goods are traded. Wood lives, Crystal is Steady here and Ore is rock.</summary>
public sealed class RegrowingLandTests
{
    private const int Yield = 100;
    private const int ReturnSeconds = 3;
    private const int SteadyPerSecond = 5;

    private static readonly Vector3 _spot = new(6.5f, 0f, 0.5f);

    private static readonly DepositGrowthRecord _growth = new()
    {
        HealthyShare = 0.25f,
        RefillSeconds = 1000f,
        SlowRefillSeconds = 1000f,
        ReturnSeconds = ReturnSeconds,
        ReturnShare = 0.1f,
        SteadySeconds = Yield / SteadyPerSecond,
    };

    [Fact]
    public void AStakeOnTheEmptyPlaceKeepsTheDepositAwayUntilItIsPulled()
    {
        Match match = TestLand.OnFlatGround(definitions: Growing(TestLand.Definitions()));
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        match.ExtractFromDeposit(deposit, Yield);
        TestMatches.SetGoods(match, SideId.Orange, []);
        TestMatches.RunTicks(match, 1);
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, _spot);
        Assert.True(TestLand.Stake(match, worker, TestMatches.Shed, _spot).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count == 1, 5f));
        TestOrders.Move(match, SideId.Orange, [worker], _spot + new Vector3(10f, 0f, 0f));

        TestLand.RunSeconds(match, ReturnSeconds + 5);
        Assert.True(match.GetDeposit(deposit).IsDepleted);

        Assert.True(TestOrders.For(match, MatchOrderKind.PullStake, [worker], match.Stakes[0].Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count == 0, 10f));
        TestOrders.Move(match, SideId.Orange, [worker], _spot + new Vector3(10f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetDeposit(deposit).IsDepleted, 5f));
    }

    /// <summary>No building may close the last way between the HQs, so what grows back may not either.</summary>
    [Fact]
    public void ADepositWaitsWhileItWouldCloseTheLastWayBetweenTheHqs()
    {
        Match match = TestLand.OnFlatGround(definitions: Growing(TestLand.Definitions()));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(16f, 0f, 0f));

        // A row of Deposits from edge to edge, in which only the emptied one leaves a way.
        EntityId[] row = [.. Enumerable.Range(0, 24).Select(i => match.AddDeposit(i == 12 ? ShippedGoods.Wood : ShippedGoods.Ore, new Vector3(0f, 0f, -23f + (2f * i)), Yield))];
        match.ExtractFromDeposit(row[12], Yield);

        TestLand.RunSeconds(match, ReturnSeconds + 3);
        Assert.True(match.GetDeposit(row[12]).IsDepleted);

        match.ExtractFromDeposit(row[3], Yield);
        TestLand.RunSeconds(match, 1.5f);
        Assert.False(match.GetDeposit(row[12]).IsDepleted);
    }

    /// <summary>Whether a last way stays open takes a search of the whole Map, so of several that need one no tick lets more than one return. Whose turn it is outlives a Keyframe.</summary>
    [Fact]
    public void OfSeveralThatMightCloseTheLastWayOneReturnsInATickUntilOneWayIsLeft()
    {
        Match match = TestLand.OnFlatGround(definitions: Growing(TestLand.Definitions()));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(16f, 0f, 0f));
        EntityId[] row = [.. Enumerable.Range(0, 24).Select(i => match.AddDeposit(i % 5 == 2 ? ShippedGoods.Wood : ShippedGoods.Ore, new Vector3(0f, 0f, -23f + (2f * i)), Yield))];
        EntityId[] gaps = [.. row.Where((_, i) => i % 5 == 2)];
        foreach (EntityId gap in gaps)
        {
            match.ExtractFromDeposit(gap, Yield);
        }

        int Open() => gaps.Count(gap => match.GetDeposit(gap).IsDepleted);
        int open = gaps.Length;
        for (int tick = 0; tick < (ReturnSeconds + 5) * TickRate.TicksPerSecond; tick++)
        {
            // Runs a copy from a Keyframe beside it.
            ScenarioKeyframes.Step(match);
            Assert.InRange(Open(), open - 1, open);
            open = Open();
        }

        Assert.Equal(1, open);
    }

    /// <summary>What comes back changes the navmesh as well, so no tick brings back more than eight, and the others don't wait for the next second.</summary>
    [Fact]
    public void OfManyDueAtOnceEightReturnInATick()
    {
        Match match = TestLand.OnFlatGround(definitions: Growing(TestLand.Definitions()));
        EntityId[] trees = [.. Enumerable.Range(0, 20).Select(i => match.AddDeposit(ShippedGoods.Wood, new Vector3((i % 5 * 6f) - 12f, 0f, (i / 5 * 6f) - 9f), Yield))];
        foreach (EntityId tree in trees)
        {
            match.ExtractFromDeposit(tree, Yield);
        }

        List<int> returned = [];
        int before = 0;
        for (int tick = 0; tick < (ReturnSeconds + 2) * TickRate.TicksPerSecond; tick++)
        {
            ScenarioKeyframes.Step(match);
            int now = trees.Count(tree => !match.GetDeposit(tree).IsDepleted);
            if (now != before)
            {
                returned.Add(now - before);
                before = now;
            }
        }

        Assert.Equal([8, 8, 4], returned);
    }

    [Theory]
    [InlineData("ore")]
    [InlineData("wood")]
    public void AClaimCountsInFullWhileItsDepositIsGone(string good)
    {
        DefinitionId station = good == "ore" ? TestMatches.OreStation : TestMatches.Station;
        Match match = TestLand.OnFlatGround(definitions: Growing(TestLand.Definitions(economy: TestDebt.Economy)));
        EntityId deposit = match.AddDeposit(new DefinitionId(good), _spot, Yield);
        match.AddBuilding(SideId.Cyan, station, _spot - new Vector3(6f, 0f, 0f));
        TestLand.RunSeconds(match, 1);
        Credits before = match.WorthOf(SideId.Cyan)!.Value.Claims;
        match.ExtractFromDeposit(deposit, Yield);

        TestLand.RunSeconds(match, 2);
        Assert.Equal(Credits.Of(100), before);
        Assert.Equal(before, match.WorthOf(SideId.Cyan)!.Value.Claims);

        // What lives comes back.
        TestLand.RunSeconds(match, ReturnSeconds);
        Assert.Equal(good == "ore", match.GetDeposit(deposit).IsDepleted);
    }

    /// <summary>Nobody can be asked for what lies nowhere any more; an emptied wood grows back in time.</summary>
    [Fact]
    public void ContractsAskForNothingWhoseDepositsAreGoneForGood()
    {
        Match match = TestDeals.OnFlatGround(definitions: Growing(TestDeals.Definitions()));
        foreach (DepositState deposit in match.Deposits.ToArray())
        {
            match.ExtractFromDeposit(deposit.Id, 1000);
        }

        TestLand.RunSeconds(match, TestDeals.Contracts.OpensAtSeconds + 0.5f);

        Assert.NotEmpty(match.Contracts);
        Assert.All(match.Contracts, contract => Assert.Equal(ShippedGoods.Wood, contract.Good));
    }

    /// <summary>A Worker of a Bigger Station takes two at a time, but a Steady Deposit has one ready: what it can't take yet must not cost it time.</summary>
    [Fact]
    public void ABiggerStationGetsAllASteadyDepositGives()
    {
        Match match = TestNeighbourhood.OnFlatGround(definitions: Growing(TestNeighbourhood.NeighbourDefinitions(), steady: ShippedGoods.Wood));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, TestNeighbourhood.Middle);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(6f, 0f, 0f), Yield);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        int single = TicksForALoad(match, worker, station);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, SideId.Cyan, station).Succeeded);
        TestLand.RunSeconds(match, TestNeighbourhood.BiggerSeconds + 1);

        int bigger = TicksForALoad(match, worker, station);

        // Twice the load in about the same time, give or take the first piece.
        Assert.InRange(bigger, single * 0.8, single * 1.2);
    }

    /// <summary>How many ticks <paramref name="worker"/> stands at the Deposit for one full load.</summary>
    private static int TicksForALoad(Match match, EntityId worker, EntityId station)
    {
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering is { Phase: GatheringPhase.Gathering, CargoAmount: > 0 }, 30f));
        long from = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering is { Phase: GatheringPhase.MovingToStation }, 30f));
        return (int)(match.Tick - from);
    }

    private static MatchDefinitions Growing(MatchDefinitions from, DefinitionId? steady = null) => from.With(
        goods: [.. from.Goods.Select(good => good with
        {
            DepositKind = good.Id == (steady ?? ShippedGoods.Crystal) ? DepositKind.Steady : good.Id == ShippedGoods.Wood ? DepositKind.Renewable : DepositKind.Finite,
        })],
        modes: [.. from.Modes.Select(mode => mode.Economy == null ? mode : mode with { DepositGrowth = _growth })]);
}
