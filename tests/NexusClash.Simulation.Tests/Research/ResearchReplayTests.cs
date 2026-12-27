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

    private static readonly DefinitionId _otherWay = new("other_way");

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
        Assert.True(TestResearch.NotesOf(match).Broken.Contains(0));

        Match resumed = NewMatch(out _, out _);
        resumed.RestoreKeyframe(keyframe!);
        Assert.Equal(1, TestResearch.NoteOf(resumed, TestResearch.First).Progress);
        Assert.InRange(TestResearch.NoteOf(resumed, TestResearch.First).SecondsWatched, 1, 4);
        Assert.False(TestResearch.NotesOf(resumed).OutOfReach.IsEmpty);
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
        // Halfway to a Breakthrough, watching a rival's Granary, and past a fork when the Keyframe is taken.
        TechnologyRecord[] three = TestResearch.Three();
        Match match = TestResearch.Begin([three[0] with { Breakthrough = [new DeedRecord(DeedKind.LoseUnit, 2)] }, three[1] with { ForkPartner = _otherWay }, three[2],
            TestResearch.Technology(_otherWay, TestColonies.Sawmill) with { ForkPartner = TestResearch.Second }]);
        match.AddBuilding(SideId.Orange, TestResearch.Granary, new Vector3(20f, 0f, 20f));
        hall = match.AddBuilding(SideId.Cyan, TestResearch.Hall, new Vector3(-4f, 0f, 0f));
        crew = [TestColonies.WorkerBeside(match, hall, new Vector3(3.5f, 0f, 0f)), TestColonies.WorkerBeside(match, hall, new Vector3(3.5f, 0f, 1f)),
            TestColonies.WorkerBeside(match, hall, new Vector3(9f, 0f, 9f)), TestColonies.WorkerBeside(match, hall, new Vector3(9f, 0f, 11f))];
        return match;
    }

    private static MatchOrder[] OrdersAt(long tick, EntityId hall, EntityId[] crew) => tick switch
    {
        0 => [MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [crew[0], crew[1]], hall)],
        5 => [MatchOrder.Study(SideId.Cyan, hall, TestResearch.First), MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Third), MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Second), MatchOrder.MoveStudy(SideId.Cyan, TestResearch.Second, 0)],
        10 or Ticks - 40 => [MatchOrder.DebugDestroy(SideId.Cyan, crew[tick == 10 ? 2 : 3])],
        Changed => [MatchOrder.UnqueueStudy(SideId.Cyan, TestResearch.Third), MatchOrder.StopStudy(SideId.Cyan, hall)],
        Ticks - 20 => [MatchOrder.QueueStudy(SideId.Cyan, TestResearch.Third)],
        _ => [],
    };
}
