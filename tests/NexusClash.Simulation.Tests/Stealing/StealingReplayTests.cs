using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Stealing;

/// <summary>A match with thieves coming and going is the same each time: played twice, from a Keyframe and from a Replay.</summary>
public sealed class StealingReplayTests
{
    private const int Ticks = 30 * TickRate.TicksPerSecond;

    [Fact]
    public void TwoRunsGiveTheSameHashes() => Assert.Equal(Run().Hashes, Run().Hashes);

    [Fact]
    public void AKeyframeTakenWhileGoodsAreCarriedGoesOnTheSameWay()
    {
        (List<ulong> hashes, _, SimulationKeyframe middle) = Run();
        Match resumed = NewMatch();

        resumed.RestoreKeyframe(middle);
        Assert.Contains(resumed.Units, unit => unit.Stolen != null);
        while (resumed.Tick < Ticks)
        {
            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }
    }

    [Fact]
    public void AReplayPlaysTheStealOrderBack()
    {
        MatchRunner runner = Run().Runner;
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], runner.Match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, NewMatch());
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(runner.Match.ComputeStateHash(), playback.Match.ComputeStateHash());
        Assert.True(TestMatches.GoodsOf(playback.Match, SideId.Cyan)[ShippedGoods.Wood] > 0);
    }

    /// <summary>Four Filchers near an enemy Station, so one waits for its turn.</summary>
    private static Match NewMatch()
    {
        Match match = TestThieves.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestThieves.Hq, new Vector3(-14f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(14f, 0f, 14f));
        match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(6f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 200)]);
        for (int i = 0; i < 4; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, new Vector3(1f, 0f, i - 2f));
        }

        return match;
    }

    private static (List<ulong> Hashes, MatchRunner Runner, SimulationKeyframe Middle) Run()
    {
        MatchRunner runner = new(NewMatch(), []);
        Match match = runner.Match;
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(
            MatchOrderKind.Steal, SideId.Cyan, [.. match.Units.Select(unit => unit.Id)], match.Buildings.Single(building => building.Definition == TestMatches.Station).Id));
        List<ulong> hashes = [];
        SimulationKeyframe? middle = null;
        while (match.Tick < Ticks)
        {
            runner.Step();
            hashes.Add(match.ComputeStateHash());
            if (middle == null && match.Units.Any(unit => unit.Stolen != null))
            {
                middle = match.CaptureKeyframe();
            }
        }

        return (hashes, runner, middle!);
    }
}
