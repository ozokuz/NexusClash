using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using System.Collections.Generic;
using System.Numerics;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Studies, the queue and what a Side has learned are the same from a Keyframe and from a Replay with every Order there is for them.</summary>
public sealed class ResearchReplayTests
{
    private const int Changed = 3 * TickRate.TicksPerSecond;
    private const int Ticks = 25 * TickRate.TicksPerSecond;

    [Fact]
    public void AKeyframeAndAReplayGoOnWithTheSameResearch()
    {
        MatchRunner runner = new(NewMatch(out EntityId hall, out EntityId[] crew), []);
        Match match = runner.Match;
        List<ulong> hashes = [];
        SimulationKeyframe? keyframe = null;
        while (match.Tick < Ticks)
        {
            foreach (MatchOrder order in OrdersAt(match.Tick, hall, crew))
            {
                match.Submit(SideId.Cyan, order);
            }

            runner.Step();
            hashes.Add(match.ComputeStateHash());
            keyframe = match.Tick == Changed + 5 ? match.CaptureKeyframe() : keyframe;
        }

        Assert.True(TestResearch.Knows(match, TestResearch.Second));
        Assert.NotNull(TestResearch.StudyOf(match, TestResearch.First));

        Match resumed = NewMatch(out _, out _);
        resumed.RestoreKeyframe(keyframe!);
        Assert.Equal(TestResearch.NotesOf(match).Shown, TestResearch.NotesOf(resumed).Shown);
        while (resumed.Tick < Ticks)
        {
            foreach (MatchOrder order in OrdersAt(resumed.Tick, hall, crew))
            {
                resumed.Submit(SideId.Cyan, order);
            }

            resumed.Step();
            Assert.Equal(hashes[(int)resumed.Tick - 1], resumed.ComputeStateHash());
        }

        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        ReplayPlayback playback = new(ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header))), NewMatch(out _, out _));
        playback.PlayToEnd();
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(match.ComputeStateHash(), playback.Match.ComputeStateHash());
    }

    private static Match NewMatch(out EntityId hall, out EntityId[] crew)
    {
        Match match = TestResearch.Begin(TestResearch.Three());
        hall = match.AddBuilding(SideId.Cyan, TestResearch.Hall, new Vector3(-4f, 0f, 0f));
        crew = [TestColonies.WorkerBeside(match, hall, new Vector3(3.5f, 0f, 0f)), TestColonies.WorkerBeside(match, hall, new Vector3(3.5f, 0f, 1f))];
        return match;
    }

    private static MatchOrder[] OrdersAt(long tick, EntityId hall, EntityId[] crew) => tick switch
    {
        0 => [MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, hall)],
        5 => [MatchOrder.Study(SideId.Cyan, hall, TestResearch.First), MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Third), MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Second), MatchOrder.MoveStudy(SideId.Cyan, TestResearch.Second, 0)],
        Changed => [MatchOrder.UnqueueStudy(SideId.Cyan, TestResearch.Third), MatchOrder.StopStudy(SideId.Cyan, hall)],
        Ticks - 20 => [MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Third)],
        _ => [],
    };
}
