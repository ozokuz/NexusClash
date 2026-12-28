using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

namespace NexusClash.Simulation.Tests.Replays;

/// <summary>
/// A Bot duel recorded, written to bytes and read back plays again to the same state hashes through
/// its final tick; a tampered order goes out of sync at its tick; seeking backward and forward lands
/// on the hashes of an uninterrupted run.
/// </summary>
public sealed class ReplayRoundTripTests
{
    private const int Seed = 4242;
    private const int Seconds = 75;

    [Fact]
    public void ADecodedReplayPlaysToTheRecordedHashesThroughItsFinalTick()
    {
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(Record()));
        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));

        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Header.LengthTicks, playback.Match.Tick);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.Equal(replay.Header.LengthTicks, replay.Hashes[^1].Tick);
    }

    [Fact]
    public void AnOrderForPaintedGroundIsReadBackAsItWasGiven()
    {
        var order = MatchOrder.Clear(SideId.Cyan, [], ClearArea.Of(new ClearStroke(12, [new(-40, 16), new(5, 90)])));
        AppliedOrder applied = new(1, default, order, null);

        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(new Replay(Header(2), [applied, applied], 1, [])));

        Assert.All(replay.Orders, read => Assert.Equal(order.Area, read.Order.Area));
        Assert.Equal(2, replay.Orders.Count);
    }

    [Fact]
    public void AMatchEndedByASurrenderReplaysToTheSameEndAndItsFinalHash()
    {
        MatchRunner runner = BotMatches.Create(Seed);
        runner.Run((5 * TickRate.TicksPerSecond) + 3);
        runner.Match.Submit(SideId.Cyan, MatchOrder.Surrender(SideId.Cyan));

        TickResult ended = runner.Step();

        Assert.Contains(ended.Events, e => e is MatchEnded);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder!.Finish(Header(runner.Match.Tick))));
        Assert.Equal(runner.Match.Tick, replay.Hashes[^1].Tick);
        Assert.Equal(runner.Match.ComputeStateHash(), replay.Hashes[^1].Hash);

        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
        Assert.True(playback.Match.Outcome.IsOver);
        Assert.Equal(runner.Match.Outcome.WinningTeam, playback.Match.Outcome.WinningTeam);
        Assert.Equal(MatchEndReason.Surrendered, playback.Match.Outcome.EndReason);
    }

    [Fact]
    public void AMatchEndedInsideATickRecordsTheHashAfterThatTick()
    {
        MatchRunner runner = BotMatches.Create(Seed, withAttackers: true);
        runner.Run(7);
        TestDamage.QueueDestroy(runner.Match, runner.Match.StartingHqOf(SideId.Orange));

        TickResult ended = runner.Step();

        Assert.Contains(ended.Events, e => e is MatchEnded);
        Assert.Equal(new StateHashEntry(runner.Match.Tick, runner.Match.ComputeStateHash()), runner.Recorder!.Hashes.Entries[^1]);
    }

    [Fact]
    public void ATamperedOrderGoesOutOfSyncAtTheFirstHashAfterIt()
    {
        Replay recorded = Record();
        int index = recorded.Orders.Count / 2;
        AppliedOrder original = recorded.Orders[index];
        List<AppliedOrder> orders = [.. recorded.Orders];
        orders.RemoveAt(index);
        Replay tampered = new(recorded.Header, orders, recorded.HashIntervalTicks, recorded.Hashes);
        ReplayPlayback playback = new(tampered, BotMatches.CreateMatch(Seed));

        playback.PlayToEnd();

        Assert.True(playback.IsOutOfSync);
        long expected = ((original.Tick / recorded.HashIntervalTicks) + 1) * recorded.HashIntervalTicks;
        Assert.Equal(expected, playback.OutOfSyncTick);
    }

    [Fact]
    public void SeekingBackThenForwardEqualsAnUninterruptedRun()
    {
        Replay replay = Record();
        ReplayPlayback straight = new(replay, BotMatches.CreateMatch(Seed));
        long target = replay.Header.LengthTicks - 50;
        straight.SeekTo(target);
        ulong expected = straight.Match.ComputeStateHash();

        ReplayPlayback seeking = new(replay, BotMatches.CreateMatch(Seed));
        seeking.SeekTo(replay.Header.LengthTicks);
        Assert.True(seeking.SeekTo(40 * TickRate.TicksPerSecond + 7));
        Assert.Equal(40 * TickRate.TicksPerSecond + 7, seeking.Match.Tick);
        Assert.True(seeking.SeekTo(target));

        Assert.False(seeking.IsOutOfSync);
        Assert.Equal(target, seeking.Match.Tick);
        Assert.Equal(expected, seeking.Match.ComputeStateHash());
    }

    /// <summary>A Replay file written by the build of simulation version 104, whose Orders name their kind in one byte (format 5).</summary>
    private const string FormatFiveFile =
        "UkNSUAUAAAA6AAAAaAAAAAkAAAAMMS4yLjMrc2ltMTA0AACzpp6h2ggDAAAAAQIDhAMAAAAAAAABAQEBAAAAAAAAs////wMAAAAFAAAAAAAAAAEQAgIAAAAD" +
        "AAAACQAAAAwAAAAAAMA/AAAAwAAAUEDNzMw/AAAAQAcAAAAGdHVycmV0/P///zkAAAABBgAAAAAAAAAAJCAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "FAAAAANvcmUAAAAAAAAAAADSBAAAAAAAAAcAAAAAAAAAAM4AAQAAAAQAAAAIAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB4AAAABAAAA" +
        "HgAAAAAAAADvvq3eAAAAAAAAAAAAAAAA";

    [Fact]
    public void AReplayThatNamesItsOrdersInOneByteIsStillRead()
    {
        Replay old = ReplayCodec.Decode(Convert.FromBase64String(FormatFiveFile));

        Assert.Equal((104, "1.2.3+sim104", 900L), (old.Header.SimulationVersion, old.Header.GameVersion, old.Header.LengthTicks));
        Assert.Equal([MatchOrderKind.AttackMove, MatchOrderKind.SetBuyLine, MatchOrderKind.StartGenerator], old.Orders.Select(order => order.Order.Kind));
        Assert.Equal([5L, 6L, 7L], old.Orders.Select(order => order.Tick));
        Assert.Equal((SideId.Lime, new EntityId(12), 7), (old.Orders[0].Order.Side, old.Orders[0].Order.Target, old.Orders[0].Order.Value));
        Assert.Equal([new EntityId(3), new EntityId(9)], old.Orders[0].Order.Units);
        Assert.Equal((SideId.Orange, 1234L), (old.Orders[1].OtherSeat, old.Orders[1].Order.Price.Hundredths));
        Assert.Equal([new StateHashEntry(30, 0xDEADBEEFUL)], old.Hashes);

        Replay written = ReplayCodec.Decode(ReplayCodec.Encode(old));
        Assert.Equal(old.Orders.Select(order => order.Order.Kind), written.Orders.Select(order => order.Order.Kind));
        Assert.Equal(old.Hashes, written.Hashes);
    }

    [Fact]
    public void TheCodecRoundTripsEveryField()
    {
        MatchOrder order = new(
            MatchOrderKind.AttackMove, SideId.Lime, [new(3), new(9)], new EntityId(12), new System.Numerics.Vector3(1.5f, -2f, 3.25f), 1.6f, 2f, 7,
            new DefinitionId("turret"), new BuildPlacement(-4, 57, BuildRotation.Deg90));
        ReplayHeader header = new(
            SimulationVersion.Current, MapGenerator.Version, "1.2.3+sim9", 638_000_000_000_000_000L, [1, 2, 3], 900, true, SideId.Orange,
            MatchEndReason.HqDestroyed, Kept: true)
        { EventSeed = -77 };
        Replay replay = new(header, [new AppliedOrder(5, MatchOrderPhase.Bots, order)], 30, [new StateHashEntry(30, 0xDEADBEEFUL)]);

        Replay decoded = ReplayCodec.Decode(ReplayCodec.Encode(replay));

        Assert.Equal(header with { Settings = decoded.Header.Settings }, decoded.Header);
        Assert.Equal(header.Settings, decoded.Header.Settings);
        AppliedOrder read = Assert.Single(decoded.Orders);
        Assert.Equal(5, read.Tick);
        Assert.Equal(MatchOrderPhase.Bots, read.Phase);
        Assert.Equal(order with { Units = read.Order.Units }, read.Order);
        Assert.Equal(order.Units, read.Order.Units);
        Assert.Equal(replay.Hashes, decoded.Hashes);
        Assert.Equal(header with { Settings = decoded.Header.Settings }, ReplayCodec.DecodeHeader(ReplayCodec.Encode(replay)) with { Settings = decoded.Header.Settings });
    }

    [Fact]
    public void ATurnedBuildingReplaysOnTheSameCellsAndTurn()
    {
        MatchRunner runner = BotMatches.Create(Seed);
        runner.Run(3);
        Match match = runner.Match;
        var station = new DefinitionId("wood_station");
        System.Numerics.Vector3 hq = match.Buildings.First(b => b.Side == SideId.Cyan).Position;
        PlacementCheck check = match.CheckPlacement(SideId.Cyan, station, hq + new System.Numerics.Vector3(8f, 0f, 0f), BuildRotation.Deg270);
        Assert.Equal(PlacementRejection.None, check.Rejection);
        match.Submit(SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, station, check.Placement));
        long placedTick = match.Tick + 1;
        runner.Run(TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();

        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(Header(match.Tick))));
        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));
        Assert.True(playback.SeekTo(placedTick));

        Assert.Contains(replay.Orders, o => o.Order.Kind == MatchOrderKind.PlaceBuilding && o.Order.Placement == check.Placement);
        BuildingState placed = Assert.Single(playback.Match.Buildings, b => b.Definition == station && b.Placement == check.Placement);
        Assert.Equal(check.Position, placed.Position);
        Assert.Equal(BuildRotation.Deg270.Yaw(), placed.Yaw);
        playback.PlayToEnd();
        Assert.False(playback.IsOutOfSync);
        Assert.Equal(replay.Hashes.Count, playback.VerifiedHashCount);
    }

    [Fact]
    public void BytesThatAreNotAReplayAreRejected()
    {
        byte[] bytes = ReplayCodec.Encode(Record(seconds: 2));

        Assert.Throws<InvalidDataException>(() => ReplayCodec.Decode(bytes[..^5]));
        Assert.Throws<InvalidDataException>(() => ReplayCodec.Decode([1, 2, 3, 4, 5, 6, 7, 8]));
    }

    [Fact]
    public void ACountLongerThanTheBytesLeftIsRejectedBeforeAnythingIsAllocated()
    {
        const int marker = 0x5EED_1234;
        MatchOrder order = new(MatchOrderKind.Move, SideId.Cyan, [new EntityId(marker)], EntityId.None, System.Numerics.Vector3.Zero, 1f, 0.5f, 0);
        Replay replay = Record(seconds: 1);
        replay = new Replay(replay.Header, [new AppliedOrder(1, MatchOrderPhase.Bots, order)], replay.HashIntervalTicks, replay.Hashes);
        byte[] bytes = ReplayCodec.Encode(replay);
        int at = IndexOf(bytes, System.BitConverter.GetBytes(marker));
        System.BitConverter.GetBytes(40_000_000).CopyTo(bytes, at - 4);

        long before = System.GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidDataException>(() => ReplayCodec.Decode(bytes));
        Assert.True(System.GC.GetAllocatedBytesForCurrentThread() - before < 1_000_000);
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
            {
                return i;
            }
        }

        throw new System.InvalidOperationException("Marker not found.");
    }

    [Fact]
    public void AReplayFromAnotherSimulationVersionIsNotPlayed()
    {
        Replay replay = Record(seconds: 2);
        Replay older = replay.WithHeader(replay.Header with { SimulationVersion = SimulationVersion.Current - 1 });
        Replay otherMaps = replay.WithHeader(replay.Header with { MapGeneratorVersion = MapGenerator.Version + 1 });

        Assert.True(replay.Header.IsPlayable);
        Assert.False(older.Header.IsPlayable);
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(older, BotMatches.CreateMatch(Seed)));
        Assert.Throws<InvalidOperationException>(() => new ReplayPlayback(otherMaps, BotMatches.CreateMatch(Seed)));
    }

    /// <summary>A Bot duel recorded for <paramref name="seconds"/>, with the hash after its final tick.</summary>
    private static Replay Record(int seconds = Seconds)
    {
        MatchRunner runner = BotMatches.Create(Seed);
        ReplayRecorder recorder = runner.Recorder!;
        runner.Run(seconds * TickRate.TicksPerSecond - 3);
        recorder.RecordFinalHash();
        Assert.NotEmpty(recorder.Orders);
        return recorder.Finish(Header(runner.Match.Tick));
    }

    private static ReplayHeader Header(long lengthTicks) =>
        new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], lengthTicks, false, null, MatchEndReason.None);
}
