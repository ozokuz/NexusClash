using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Replays;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Replays;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Replays (ADR 0009): a recorded Bot match plays back from its Map seed and recorded orders, with
/// its Bots idle, and reproduces every recorded state hash; a tampered Replay stops as out of sync;
/// a Replay from another Game version is refused. Playback opens in the Spectator view at full
/// reveal with the playback bar and its Replay controls, and seeks forward by fast-forwarding.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ReplayPlaybackTests
{
    private const int MatchSeconds = 90;
    private const int MapSeed = 1_292_026;

    // One recording serves every case; recording is the slow part.
    private static Replay? _recorded;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    private static async Task<Replay> RecordedBotMatchAsync() =>
        _recorded ??= await ReplayTestMatches.RecordAsync(ReplayTestMatches.BotDuel(MapSeed), MatchSeconds);

    [TestCase(Timeout = 120000)]
    public async Task RecordingABotMatchAndPlayingItBackReproducesEveryHash()
    {
        Replay replay = await RecordedBotMatchAsync();

        AssertThat(replay.Header.LengthTicks).IsEqual(MatchSeconds * TickRate.TicksPerSecond);
        AssertThat(replay.Header.MatchSettings().MapSeed).IsEqual(MapSeed);
        AssertThat(replay.Header.MatchSettings().Seats).IsEqual(MatchSeats.BotVsBot);
        AssertThat(replay.Hashes.Count).IsEqual(MatchSeconds);
        AssertThat(CountOrders(replay, SideId.Cyan)).IsGreater(5);
        AssertThat(CountOrders(replay, SideId.Orange)).IsGreater(5);
        foreach (AppliedOrder order in replay.Orders)
        {
            AssertThat(order.Phase).IsEqual(MatchOrderPhase.Bots);
        }

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay, ticksPerFrame: 45);

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(outcome.ReachedTick).IsEqual(replay.Header.LengthTicks);
        AssertThat(outcome.StatusShown).IsFalse();
    }

    [TestCase(Timeout = 120000)]
    public async Task ATamperedReplayStopsAsOutOfSyncAtTheFirstDifference()
    {
        Replay replay = await RecordedBotMatchAsync();
        List<AppliedOrder> orders = new(replay.Orders);
        // Every Bot match places buildings; moving one six cells over changes the match from there.
        int placed = orders.FindIndex(o => o.Order.Kind == MatchOrderKind.PlaceBuilding);
        AssertThat(placed).IsGreaterEqual(0);
        AppliedOrder original = orders[placed];
        BuildPlacement placement = original.Order.Placement;
        orders[placed] = original with { Order = original.Order with { Placement = placement with { GridX = placement.GridX + 6, GridZ = placement.GridZ + 6 } } };
        Replay tampered = new(replay.Header, orders, replay.HashIntervalTicks, replay.Hashes);

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(tampered);

        AssertThat(outcome.OutOfSyncTick).IsNotNull();
        // The first hash after the changed order differs; playback stops right there.
        long firstHashAfter = (original.Tick / replay.HashIntervalTicks + 1) * replay.HashIntervalTicks;
        AssertThat(outcome.OutOfSyncTick!.Value).IsEqual(firstHashAfter);
        AssertThat(outcome.ReachedTick).IsEqual(firstHashAfter);
        AssertThat(outcome.Halted).IsTrue();
        AssertThat(outcome.StatusShown).IsTrue();
        AssertThat(ReplayPlayer.OutOfSyncMessage).IsEqual("This Replay is out of sync");
    }

    [TestCase(Timeout = 120000)]
    public async Task PlaybackIsASpectatedFullRevealMatchWithIdleBotsAndTheReplayControls()
    {
        Replay replay = await RecordedBotMatchAsync();
        bool inspected = false;

        await ReplayTestMatches.PlayAsync(Shortened(replay, seconds: 5), inspect: nav =>
        {
            MatchController match = nav.MatchController;
            AssertThat(match.IsPlayingRecordedOrders).IsTrue();
            AssertThat(match.IsSpectating).IsTrue();
            AssertThat(match.FogOfWar!.SpectatorView!.IsFullReveal).IsTrue();
            foreach (SideId side in match.SideIds)
            {
                AssertThat(match.BotFor(side) == null || !match.BotFor(side)!.Enabled).IsTrue();
            }

            AssertThat(nav.ReplayRecorder!.IsRecording).IsFalse();
            AssertThat(match.CanChangePlaybackSpeed).IsTrue();
            AssertThat(nav.Hud!.PlaybackBar.IsShown).IsTrue();
            AssertThat(nav.Hud.PlaybackBar.ReplayControls.Visible).IsTrue();
            AssertThat(nav.Hud.PlaybackBar.TimeLabel.Text).IsEqual("0:05 / 0:05");
            inspected = true;
        });

        AssertThat(inspected).IsTrue();
    }

    [TestCase(Timeout = 120000)]
    public async Task SeekingForwardFastForwardsAndKeepsCheckingHashes()
    {
        Replay replay = await RecordedBotMatchAsync();
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadReplay(replay);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ReplaySeekScene" });
        var nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);
        MatchController match = nav.MatchController;
        ReplayPlayer player = nav.ReplayPlayer!;
        match.SimulationSpeed = 0f;
        await runner.SimulateFrames(1);

        long target = 40 * TickRate.TicksPerSecond;
        AssertThat(player.SeekTo(target)).IsTrue();
        for (int frame = 0; frame < 10 && player.IsSeeking; frame++)
        {
            player.AdvanceSeek();
        }

        AssertThat(player.IsSeeking).IsFalse();
        AssertThat(match.CurrentTick).IsEqual(target);
        AssertThat(player.VerifiedHashCount).IsEqual(40);
        AssertThat(player.SeekTo(target)).IsFalse();
        AssertThat(player.SeekTo(replay.Header.LengthTicks * 2)).IsTrue();
        for (int frame = 0; frame < 10 && player.IsSeeking; frame++)
        {
            player.AdvanceSeek();
        }

        await runner.SimulateFrames(1);

        AssertThat(match.CurrentTick).IsEqual(replay.Header.LengthTicks);
        AssertThat(player.IsOutOfSync).IsFalse();
    }

    [TestCase]
    public void AReplayFromAnotherGameVersionIsRefused()
    {
        Replay ours = new(Header(), [], 30, []);
        Replay theirs = ours.WithHeader(ours.Header with { GameVersion = "0.0.1-old", SimulationVersion = 1 });

        AssertThat(ours.Header.IsPlayable).IsTrue();
        AssertThat(ReplayPlayer.WhyUnplayable(ours)).IsEmpty();
        AssertThat(theirs.Header.IsPlayable).IsFalse();
        AssertThat(ReplayPlayer.WhyUnplayable(theirs)).Contains("0.0.1-old");

        List<string> loaded = new();
        SceneRoutes.SceneChanger = loaded.Add;
        AssertThat(ReplayPlayer.Watch(null, theirs)).Contains("0.0.1-old");
        AssertThat(loaded).IsEmpty();
        AssertThat(SceneRoutes.CurrentReplay).IsNull();
        AssertThat(ReplayPlayer.Watch(null, ours)).IsEmpty();
        AssertThat(loaded).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentReplay == ours).IsTrue();
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(MatchSettings.Default);

        ReplayPlayer player = new();
        MatchController match = new();
        try
        {
            AssertThrown(() => player.Load(theirs, match)).IsInstanceOf<InvalidOperationException>();
            AssertThat(player.IsPlaying).IsFalse();
            AssertThat(match.IsPlayingRecordedOrders).IsFalse();
        }
        finally
        {
            player.Free();
            match.Free();
        }
    }

    private static int CountOrders(Replay replay, SideId side)
    {
        int count = 0;
        foreach (AppliedOrder order in replay.Orders)
        {
            if (order.Order.Side == side)
            {
                count++;
            }
        }

        return count;
    }

    private static ReplayHeader Header() =>
        GameReplays.NewHeader(ReplayTestMatches.BotDuel(MapSeed), [], DateTime.UtcNow, 0, false, null, MatchEndReason.None);

    /// <summary><paramref name="replay"/> cut to its first <paramref name="seconds"/>.</summary>
    private static Replay Shortened(Replay replay, int seconds)
    {
        long length = seconds * TickRate.TicksPerSecond;
        return new Replay(
            replay.Header with { LengthTicks = length },
            new List<AppliedOrder>(replay.Orders).FindAll(o => o.Tick < length),
            replay.HashIntervalTicks,
            new List<StateHashEntry>(replay.Hashes).FindAll(h => h.Tick <= length));
    }
}
