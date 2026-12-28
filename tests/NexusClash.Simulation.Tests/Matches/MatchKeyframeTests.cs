using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>
/// Keyframes and state hashes (ADR 0009) come from one walk over the match state: capturing,
/// restoring and continuing must hash exactly like a run that never stopped.
/// </summary>
public sealed class MatchKeyframeTests
{
    [Fact]
    public void TickAdvancesOneAtATime()
    {
        Match match = TestMatches.OnFlatGround();

        TickResult result = match.Step();

        Assert.Equal(0, result.Tick);
        Assert.Equal(1, match.Tick);
    }

    [Fact]
    public void TwoRunsOfTheSameMatchHashAlike()
    {
        Assert.Equal(Run(TestMatches.OnGeneratedMap(), 120), Run(TestMatches.OnGeneratedMap(), 120));
    }

    [Fact]
    public void HashChangesWithDepositYieldTickAndRandomDraws()
    {
        Match match = TestMatches.OnGeneratedMap();
        HashSet<ulong> hashes = [match.ComputeStateHash()];

        match.ExtractFromDeposit(match.Deposits[0].Id, 1);
        hashes.Add(match.ComputeStateHash());
        match.Step();
        hashes.Add(match.ComputeStateHash());
        match.Random.NextDouble();
        hashes.Add(match.ComputeStateHash());

        Assert.Equal(4, hashes.Count);
    }

    [Fact]
    public void HashChangesWithDamageGoodsAndAMoveOrderBeforeTheUnitMoves()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        HashSet<ulong> hashes = [match.ComputeStateHash()];
        Assert.Equal(match.ComputeStateHash(), match.ComputeStateHash());

        TestDamage.Deal(match, worker, 1);
        Assert.Equal(79, match.GetUnit(worker).Hp);
        hashes.Add(match.ComputeStateHash());
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore, 1);
        hashes.Add(match.ComputeStateHash());
        Assert.True(TestOrders.Move(match, SideId.Cyan, [worker], new Vector3(10f, 0f, 0f)).Succeeded);
        hashes.Add(match.ComputeStateHash());
        TestMatches.RunTicks(match, 1);
        hashes.Add(match.ComputeStateHash());

        Assert.Equal(5, hashes.Count);
    }

    [Fact]
    public void CaptureRestoreAndContinueEqualsAnUninterruptedRun()
    {
        List<ulong> uninterrupted = Run(TestMatches.OnGeneratedMap(), 200);

        Match match = TestMatches.OnGeneratedMap();
        List<ulong> resumed = Run(match, 80);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Run(match, 50);
        match.RestoreKeyframe(keyframe);
        resumed.AddRange(Run(match, 120));

        Assert.Equal(uninterrupted, resumed);
    }

    /// <summary>What the match looks up instead of going through every Deposit follows a restore: trees that fell, grew or returned since are as they were.</summary>
    [Fact]
    public void AMatchWoundBackKnowsItsDepositsAsTheyWereThen()
    {
        const int ticks = 8 * TickRate.TicksPerSecond;
        MatchRunner runner = ManyDeposits.Declare(LargeLongMatch.Mode, count: 200, StageScenarios.DefaultSeed, returnSeconds: 12f).Build().Runner;
        Match match = runner.Match;
        runner.Run(ticks);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        int stumps = match.Deposits.Count(deposit => deposit.IsDepleted);
        runner.Run(ticks);
        ulong uninterrupted = match.ComputeStateHash();
        Assert.True(match.Deposits.Count(deposit => deposit.IsDepleted) < stumps);

        match.RestoreKeyframe(keyframe);
        runner.Run(ticks);

        Assert.Equal(uninterrupted, match.ComputeStateHash());
    }

    [Fact]
    public void RestoringIntoAFreshMatchGivesTheSameHash()
    {
        Match match = TestMatches.OnGeneratedMap();
        Run(match, 150);
        Match fresh = TestMatches.OnGeneratedMap();

        fresh.RestoreKeyframe(match.CaptureKeyframe());

        Assert.Equal(match.ComputeStateHash(), fresh.ComputeStateHash());
        Assert.Equal(match.Deposits.Select(d => (d.Id, d.RemainingYield)), fresh.Deposits.Select(d => (d.Id, d.RemainingYield)));
    }

    [Fact]
    public void AKeyframeTakenBetweenAnOrderAndItsTickCarriesTheQueuedOrder()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [worker], new Vector3(10f, 0f, 0f), -1f, 0.5f), new OrderTag(4));
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestMatches.RunTicks(match, 40);
        ulong uninterrupted = match.ComputeStateHash();

        Match fresh = TestMatches.OnFlatGround();
        fresh.RestoreKeyframe(keyframe);
        TickResult first = fresh.Step();
        TestMatches.RunTicks(fresh, 39);

        Assert.Equal(new OrderTag(4), Assert.Single(first.Outcomes).Tag);
        Assert.Equal(uninterrupted, fresh.ComputeStateHash());
    }

    [Fact]
    public void AQueuedPlacementKeepsItsBuildingDefinitionThroughAKeyframe()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100));
        match.Submit(SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, TestMatches.Station, new BuildPlacement(20, 20)), new OrderTag(7));
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        Match fresh = TestMatches.OnFlatGround();
        fresh.RestoreKeyframe(keyframe);
        TickResult result = fresh.Step();

        OrderOutcome outcome = Assert.Single(result.Outcomes);
        Assert.True(outcome.Succeeded);
        Assert.Equal(TestMatches.Station, fresh.GetBuilding(outcome.Created).Definition);
        Assert.Equal(TestMatches.Station, Assert.Single(result.Applied).Order.Definition);
    }

    [Fact]
    public void RestoringForgetsWhatTheAbandonedTimelineQueued()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, Vector3.Zero);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [worker], new Vector3(10f, 0f, 0f), -1f, 0.5f));

        match.RestoreKeyframe(keyframe);
        TickResult result = match.Step();

        Assert.Empty(result.Outcomes);
        Assert.Empty(result.Applied);
        Assert.True(match.IsUnitIdle(worker));
    }

    [Fact]
    public void RestoreBumpsTheViewEpoch()
    {
        Match match = TestMatches.OnFlatGround();
        int epoch = match.ViewEpoch;
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        match.RestoreKeyframe(keyframe);

        Assert.Equal(epoch + 1, match.ViewEpoch);
        Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
    }

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks in which a scripted gatherer takes one Yield from a
    /// Deposit every few ticks (depleting some) and draws from the match RNG, hashing after each tick.
    /// </summary>
    private static List<ulong> Run(Match match, int ticks)
    {
        List<ulong> hashes = new();
        for (int i = 0; i < ticks; i++)
        {
            long tick = match.Tick;
            DepositState target = match.Deposits[(int)(tick % 7)];
            match.ExtractFromDeposit(target.Id, (int)(match.Random.NextDouble() * 40));
            match.Step();
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }
}
