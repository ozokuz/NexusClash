using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Replays;

/// <summary>A Replay names the Faction each Side played, and plays only on a match with the same ones.</summary>
public sealed class FactionReplayTests
{
    [Fact]
    public void AReplayOfTwoFactionsPlaysBackInSyncOnAMatchBuiltFromItsFactions()
    {
        Replay replay = Record();

        ReplayPlayback playback = new(replay, TestFactions.OnGeneratedMap(factions: replay.Header.Factions));
        playback.PlayToEnd();

        Assert.Equal([TestFactions.Clankers, TestFactions.Settlers], replay.Header.Factions);
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Contains(playback.Match.Buildings, building => building.Definition == TestMatches.Station);
        Assert.Contains(playback.Match.Buildings, building => building.Definition == TestFactions.Lodge);
    }

    [Fact]
    public void AReplayIsNotPlayedOnAMatchOfOtherFactions()
    {
        Replay replay = Record();

        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(replay, TestFactions.OnGeneratedMap(factions: [])));
        Assert.Throws<InvalidOperationException>(() =>
            new ReplayPlayback(replay, TestFactions.OnGeneratedMap(factions: [TestFactions.Settlers, TestFactions.Clankers])));
    }

    [Fact]
    public void AHeaderFromBeforeFactionsStillReads()
    {
        Replay replay = Record();
        byte[] file = ReplayCodec.Encode(replay);
        int length = BitConverter.ToInt32(file, 8);
        int factionBytes = 4 + replay.Header.Factions.Sum(faction => 1 + faction.Value.Length) + 1 + replay.Header.Mode!.Value.Value.Length
            + 1 + replay.Header.Environment!.Value.Value.Length + sizeof(int) + sizeof(int); // The Event seed, and that there are no used Centres.
        BitConverter.GetBytes(length - factionBytes).CopyTo(file, 8);
        using MemoryStream older = new([.. file[..(12 + length - factionBytes)], .. file[(12 + length)..]]);

        ReplayHeader header = ReplayCodec.DecodeHeader(older);

        Assert.Empty(header.Factions);
        Assert.Equal(replay.Header.LengthTicks, header.LengthTicks);
    }

    /// <summary>Ten seconds in which each Side places its own Wood Station beside its HQ.</summary>
    private static Replay Record()
    {
        Match match = TestFactions.OnGeneratedMap();
        MatchRunner runner = new(match, []);
        Place(match, SideId.Cyan, TestMatches.Station);
        Place(match, SideId.Orange, TestFactions.Lodge);
        runner.Run(10 * TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        return ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));
    }

    private static void Place(Match match, SideId side, DefinitionId building)
    {
        Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
        Vector3 near = Enumerable.Range(0, 16)
            .Select(i => hq + new Vector3(8f * (float)SimMath.Cos(i * SimMath.Pi / 8), 0f, 8f * (float)SimMath.Sin(i * SimMath.Pi / 8)))
            .First(at => match.CheckPlacement(side, building, at).IsValid);
        match.Submit(side, MatchOrder.PlaceBuilding(side, building, match.CheckPlacement(side, building, near).Placement));
    }
}
