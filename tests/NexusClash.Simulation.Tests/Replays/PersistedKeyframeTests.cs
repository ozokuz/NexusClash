using System;
using System.IO;
using System.Linq;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Replays;

/// <summary>
/// Keyframes persisted in a Replay (ADR 0009): the recorder keeps one every interval, the file carries
/// them compressed with a seek table, and a freshly opened Replay seeks forward from the nearest one,
/// checking its state hash against the recording.
/// </summary>
public sealed class PersistedKeyframeTests(PersistedKeyframeTests.RecordedReplaysFixture fixture)
    : IClassFixture<PersistedKeyframeTests.RecordedReplaysFixture>
{
    private const int Seed = 4242;
    private const int Interval = 10 * TickRate.TicksPerSecond;

    private Replay Replay25 => fixture.Replay25;
    private Replay Replay12 => fixture.Replay12;

    public sealed class RecordedReplaysFixture
    {
        public Replay Replay25 { get; } = Record(seconds: 25);
        public Replay Replay12 { get; } = Record(seconds: 12);
    }

    [Fact]
    public void TheRecorderKeepsAKeyframeEveryIntervalMatchingTheRecordedHashes()
    {
        Replay replay = Replay25;

        Assert.Equal(new long[] { Interval, 2 * Interval }, replay.Keyframes.Select(k => k.Tick));
        foreach (SimulationKeyframe keyframe in replay.Keyframes)
        {
            Assert.Contains(new StateHashEntry(keyframe.Tick, keyframe.StateHash), replay.Hashes);
        }
    }

    [Fact]
    public void TheFileCarriesTheKeyframesCompressedAndTheyRestoreToTheRecordedHashes()
    {
        Replay replay = Replay25;
        byte[] bytes = ReplayCodec.Encode(replay);

        Replay decoded = ReplayCodec.Decode(bytes);

        Assert.Equal(replay.Keyframes.Select(k => (k.Tick, k.StateHash)), decoded.Keyframes.Select(k => (k.Tick, k.StateHash)));
        Assert.Equal(replay.Hashes, decoded.Hashes);
        Assert.Equal(replay.Orders.Count, decoded.Orders.Count);
        long raw = replay.Keyframes.Sum(k => (long)k.CopyState().Length);
        Assert.True(bytes.Length < raw, $"a {bytes.Length}-byte file should hold {raw} bytes of Keyframes compressed");
        foreach (SimulationKeyframe keyframe in decoded.Keyframes)
        {
            Match match = BotMatches.CreateMatch(Seed);
            match.RestoreKeyframe(keyframe);
            Assert.Equal(keyframe.Tick, match.Tick);
            Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
        }

        Assert.Equal(replay.Header.LengthTicks, ReplayCodec.DecodeHeader(bytes).LengthTicks);
        Assert.Equal(bytes, ReplayCodec.Encode(decoded));
    }

    [Fact]
    public void AFileCutShortInsideTheKeyframesIsRejected()
    {
        byte[] bytes = ReplayCodec.Encode(Replay12);

        Assert.Throws<InvalidDataException>(() => ReplayCodec.Decode(bytes[..^20]));
    }

    [Fact]
    public void SeekingForwardOnAFreshReplayStartsFromTheNearestPersistedKeyframe()
    {
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(Replay25));
        long target = (2 * Interval) + 50;
        ReplayPlayback straight = new(replay, BotMatches.CreateMatch(Seed));
        straight.SeekTo(target);

        // Without the orders before the second Keyframe, only a seek that starts there stays in sync.
        Replay withoutEarlyOrders = new(
            replay.Header, [.. replay.Orders.Where(o => o.Tick >= 2 * Interval)], replay.HashIntervalTicks, replay.Hashes, replay.Keyframes);
        ReplayPlayback seeking = new(withoutEarlyOrders, BotMatches.CreateMatch(Seed));

        Assert.True(seeking.SeekTo(target));

        Assert.False(seeking.IsOutOfSync);
        Assert.Equal(target, seeking.Match.Tick);
        Assert.Equal(1, seeking.Match.ViewEpoch);
        Assert.Equal(straight.Match.ComputeStateHash(), seeking.Match.ComputeStateHash());
    }

    [Fact]
    public void APersistedKeyframeThatDisagreesWithTheRecordedHashGoesOutOfSyncAtItsTick()
    {
        Replay replay = Replay25;
        StateHashEntry[] hashes = [.. replay.Hashes.Select(h => h.Tick == Interval ? h with { Hash = h.Hash ^ 1 } : h)];
        Replay tampered = new(replay.Header, replay.Orders, replay.HashIntervalTicks, hashes, replay.Keyframes);
        ReplayPlayback playback = new(tampered, BotMatches.CreateMatch(Seed));

        Assert.False(playback.SeekTo(Interval + 10));

        Assert.True(playback.IsOutOfSync);
        Assert.Equal(Interval, playback.OutOfSyncTick);
    }

    [Fact]
    public void SeekingBeforeTheFirstPersistedKeyframePlaysFromTheStart()
    {
        Replay replay = Replay25;
        ReplayPlayback playback = new(replay, BotMatches.CreateMatch(Seed));

        Assert.True(playback.SeekTo(Interval - 1));

        Assert.Equal(0, playback.Match.ViewEpoch);
        Assert.Equal(Interval - 1, playback.Match.Tick);
    }

    [Fact]
    public void AStreamThatCannotSeekDecodesTheSameKeyframes()
    {
        byte[] bytes = ReplayCodec.Encode(Replay12);

        Replay decoded = ReplayCodec.Decode(new ForwardOnlyStream(bytes));

        Assert.Equal(bytes, ReplayCodec.Encode(decoded));
    }

    [Fact]
    public void AKeyframeOnATickWithNoRecordedHashIsRejected()
    {
        Replay replay = Replay12;
        Replay unhashed = new(
            replay.Header, replay.Orders, replay.HashIntervalTicks, [.. replay.Hashes.Where(h => h.Tick != Interval)], replay.Keyframes);

        Assert.Throws<InvalidDataException>(() => ReplayCodec.Decode(ReplayCodec.Encode(unhashed)));
    }

    [Fact]
    public void AKeyframeWhoseStateWontUnpackGoesOutOfSyncAtItsTickAndLeavesTheMatchAlone()
    {
        byte[] bytes = ReplayCodec.Encode(Replay25);

        // The last Keyframe's compressed state ends the file.
        bytes.AsSpan(bytes.Length - 64).Fill(0xFF);
        ReplayPlayback playback = new(ReplayCodec.Decode(bytes), BotMatches.CreateMatch(Seed));

        Assert.False(playback.SeekTo((2 * Interval) + 50));

        Assert.Equal(2 * Interval, playback.OutOfSyncTick);
        Assert.Equal(0, playback.Match.Tick);
    }

    /// <summary>A Bot duel recorded for <paramref name="seconds"/> with a Keyframe every <see cref="Interval"/>.</summary>
    private static Replay Record(int seconds)
    {
        MatchRunner runner = BotMatches.Create(Seed, keyframeIntervalTicks: Interval);
        runner.Run(seconds * TickRate.TicksPerSecond);
        runner.Recorder!.RecordFinalHash();
        return runner.Recorder.Finish(Header(runner.Match.Tick));
    }

    /// <summary>The bytes of a Replay read the way a network stream gives them: forward only, length unknown.</summary>
    private sealed class ForwardOnlyStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream _inner = new(bytes, writable: false);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        // Hands out at most 1000 bytes a call, as a network stream may.
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, Math.Min(count, 1000));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static ReplayHeader Header(long lengthTicks) =>
        new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], lengthTicks, false, null, MatchEndReason.None);
}
