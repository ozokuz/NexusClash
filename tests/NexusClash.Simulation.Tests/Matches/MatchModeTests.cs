using System;
using System.IO;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>A match plays the Match mode its settings name, and its Replay says which one that was.</summary>
public sealed class MatchModeTests
{
    private static readonly MatchModeRecord _other = new()
    {
        Id = new DefinitionId("test_mode"),
        Victory = VictoryRuleKind.HqDestruction,
        Logistics = LogisticsKind.SideStockpile,
    };

    [Fact]
    public void AMatchPlaysTheModeItNamesAndTheFirstOneWhenItNamesNone()
    {
        Assert.Equal(TestMatches.ShortCombat, Create(null).Mode);
        Assert.Equal(_other, Create(_other.Id).Mode);
        Assert.Throws<ArgumentException>(() => Create(new DefinitionId("gone")));
    }

    [Fact]
    public void DefinitionsRefuseAModeWithoutAKnownVictoryRuleOrLogistics()
    {
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: []));
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [_other with { Victory = default }]));
        Assert.Throws<ArgumentException>(() => TestMatches.Definitions().With(modes: [_other with { Logistics = default }]));
    }

    [Fact]
    public void AReplayNamesItsModeAndPlaysOnlyOnAMatchInIt()
    {
        Replay replay = Record(_other.Id);

        ReplayPlayback playback = new(replay, Create(replay.Header.Mode));
        playback.PlayToEnd();

        Assert.Equal(_other.Id, replay.Header.Mode);
        Assert.False(playback.IsOutOfSync);
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(replay, Create(null)));
    }

    [Fact]
    public void AHeaderFromBeforeModesStillReads()
    {
        Replay replay = Record(_other.Id);
        byte[] file = ReplayCodec.Encode(replay);
        int length = BitConverter.ToInt32(file, 8);
        int modeBytes = 1 + _other.Id.Value.Length + 1 + replay.Header.Environment!.Value.Value.Length + sizeof(int) + sizeof(int); // The Event seed, and that there are no used Centres.
        BitConverter.GetBytes(length - modeBytes).CopyTo(file, 8);
        using MemoryStream older = new([.. file[..(12 + length - modeBytes)], .. file[(12 + length)..]]);

        ReplayHeader header = ReplayCodec.DecodeHeader(older);

        Assert.Null(header.Mode);
        Assert.Null(header.Environment);
        Assert.Equal(replay.Header.Factions, header.Factions);
    }

    private static Match Create(DefinitionId? mode)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Mode = mode, MapSize = new(32f, 32f) };
        return new Match(settings, TestMatches.Definitions().With(modes: [TestMatches.ShortCombat, _other]), TestMaps.FlatPathfinder(32, 32));
    }

    private static Replay Record(DefinitionId mode)
    {
        Match match = Create(mode);
        MatchRunner runner = new(match, []);
        runner.Run(TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        return ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));
    }
}
