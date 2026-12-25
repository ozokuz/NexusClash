using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>A match with Honey gathered, neighbours, paid arrivals turned off and on and a strike that kills its Unit is the same each time: played twice, from a Keyframe and from a Replay.</summary>
public sealed class KeepersReplayTests
{
    private const int Ticks = 40 * TickRate.TicksPerSecond;
    private const int Middle = 8 * TickRate.TicksPerSecond;

    [Fact]
    public void TwoRunsGiveTheSameHashes() => Assert.Equal(Run().Hashes, Run().Hashes);

    [Fact]
    public void AKeyframeFromTheMiddleGoesOnTheSameWay()
    {
        (List<ulong> hashes, _, SimulationKeyframe middle) = Run();
        Match resumed = NewMatch();

        resumed.RestoreKeyframe(middle);
        Assert.Contains(resumed.Units, unit => unit.Gathering is { CargoAmount: > 0 } job && job.CargoType == TestKeepers.Honey);
        Assert.Contains(resumed.Buildings, building => building.Arrivals is { PaysByItself: false });
        Assert.Contains(resumed.Buildings, building => building.Arrivals is { IsPaid: true });
        while (resumed.Tick < Ticks)
        {
            Submit(resumed);
            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }
    }

    [Fact]
    public void AReplayPlaysTheOrdersBack()
    {
        MatchRunner runner = Run().Runner;
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], runner.Match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, NewMatch());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(runner.Match.ComputeStateHash(), playback.Match.ComputeStateHash());
    }

    /// <summary>The Keepers against the Clankers, and a Stinger beside the enemy HQ.</summary>
    private static Match NewMatch()
    {
        Match match = TestKeepers.OnGeneratedMap();
        BuildingState enemyHq = match.GetBuilding(match.StartingHqOf(SideId.Orange));
        match.SpawnUnit(SideId.Cyan, TestKeepers.Stinger, enemyHq.Position + new Vector3(0f, 0f, 3f));
        return match;
    }

    /// <summary>Cyan puts a Press by the nearest Deposit and a Den against it, sends its Keepers for Honey, turns the payment off and on, and strikes the enemy HQ. The Keyframe is from while the payment is off at the Hall.</summary>
    private static (List<ulong> Hashes, MatchRunner Runner, SimulationKeyframe Middle) Run()
    {
        MatchRunner runner = new(NewMatch(), []);
        Match match = runner.Match;
        List<ulong> hashes = [];
        SimulationKeyframe? middle = null;
        int honey = 0;
        while (match.Tick < Ticks)
        {
            Submit(match);
            int before = TestMatches.GoodsOf(match, SideId.Cyan)[TestKeepers.Honey];
            runner.Step();
            honey += SimMath.Max(0, TestMatches.GoodsOf(match, SideId.Cyan)[TestKeepers.Honey] - before);
            hashes.Add(match.ComputeStateHash());
            if (match.Tick == Middle)
            {
                middle = match.CaptureKeyframe();
            }
        }

        Assert.True(honey > 0);
        Assert.DoesNotContain(match.Units, unit => unit.Definition == TestKeepers.Stinger);
        Assert.True(match.GetBuilding(match.StartingHqOf(SideId.Orange)).SecondsSinceLastDamage < Ticks / TickRate.TicksPerSecond);
        return (hashes, runner, middle!);
    }

    private static void Submit(Match match)
    {
        const SideId cyan = SideId.Cyan;
        EntityId hall = match.StartingHqOf(cyan);
        switch (match.Tick)
        {
            case 0:
                match.Submit(cyan, MatchOrder.SetPaidArrivals(cyan, hall, false));
                match.Submit(cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, cyan, [match.Units.First(unit => unit.Definition == TestKeepers.Stinger).Id], match.StartingHqOf(SideId.Orange)));
                match.Submit(cyan, MatchOrder.PlaceBuilding(cyan, TestKeepers.Press, SpotNear(match, TestKeepers.Press, NearestDeposit(match), 4f)));
                break;
            case 2:
                BuildingState press = match.Buildings.First(building => building.Definition == TestKeepers.Press);
                match.Submit(cyan, MatchOrder.PlaceBuilding(cyan, TestKeepers.Den, SpotNear(match, TestKeepers.Den, press.Position, 3f)));
                match.Submit(cyan, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, cyan, [.. match.Units.Where(unit => unit.Definition == TestKeepers.Keeper).Select(unit => unit.Id)], press.Id));
                break;
            case 4:
                Assert.Contains(match.Buildings, building => match.NeighbourBonusOf(building) is { Fitting: 1 });
                break;
            case Middle + 10:
                match.Submit(cyan, MatchOrder.SetPaidArrivals(cyan, hall, true));
                break;
        }
    }

    private static Vector3 NearestDeposit(Match match)
    {
        Vector3 hall = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        return match.Deposits.MinBy(deposit => Vector3.DistanceSquared(deposit.Position, hall))!.Position;
    }

    private static BuildPlacement SpotNear(Match match, DefinitionId building, Vector3 middle, float distance) =>
        new[] { new Vector3(distance, 0f, 0f), new Vector3(-distance, 0f, 0f), new Vector3(0f, 0f, distance), new Vector3(0f, 0f, -distance) }
            .Select(offset => match.CheckPlacement(SideId.Cyan, building, middle + offset))
            .First(check => check.IsValid).Placement;
}
