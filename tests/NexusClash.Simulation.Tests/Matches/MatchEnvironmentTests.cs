using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>A match is played in the Environment its settings name, and its Replay plays only in that one.</summary>
public sealed class MatchEnvironmentTests
{
    private static readonly EnvironmentRecord _other = TestMatches.Forest with { Id = new DefinitionId("test_world") };

    [Fact]
    public void AMatchIsInTheEnvironmentItNamesAndTheFirstOneWhenItNamesNone()
    {
        Assert.Equal(TestMatches.Forest, Create(null).Environment);
        Assert.Equal(_other, Create(_other.Id).Environment);
        Assert.Throws<ArgumentException>(() => Create(new DefinitionId("gone")));
    }

    [Fact]
    public void AReplayNamesItsEnvironmentAndPlaysOnlyOnAMatchInIt()
    {
        Match match = Create(_other.Id);
        MatchRunner runner = new(match, []);
        runner.Run(TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        ReplayPlayback playback = new(replay, Create(replay.Header.Environment));
        playback.PlayToEnd();

        Assert.Equal(_other.Id, replay.Header.Environment);
        Assert.False(playback.IsOutOfSync);
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(replay, Create(null)));
    }

    private static Match Create(DefinitionId? environment)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Environment = environment, MapSize = new(32f, 32f) };
        return new Match(settings, TestMatches.Definitions().With(environments: [TestMatches.Forest, _other]), TestMaps.FlatPathfinder(32, 32));
    }
}
