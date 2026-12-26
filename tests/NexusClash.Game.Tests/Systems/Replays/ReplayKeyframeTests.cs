using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Cards.Props;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud.Playback;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Seeking a Replay (ADR 0009): the Replay file carries a Keyframe every 60 s of match time and
/// playback keeps another in memory every 30 s it plays; a seek restores the nearest earlier
/// keyframe and fast-forwards, and the re-simulated match reproduces every recorded state hash.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ReplayKeyframeTests
{
    private const int MatchSeconds = 150;
    private const int MapSeed = 1_292_026;
    private const long Second = TickRate.TicksPerSecond;

    private static Replay? _recorded;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    private static async Task<Replay> RecordedBotMatchAsync() =>
        _recorded ??= await ReplayTestMatches.RecordAsync(ReplayTestMatches.BotDuel(MapSeed), MatchSeconds);

    [TestCase(Timeout = 180000)]
    public async Task SeekingBackwardRestoresTheNearestEarlierKeyframeAndReproducesTheRecordedHashes()
    {
        Replay replay = await RecordedBotMatchAsync();
        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Match.CurrentTick).IsEqual(replay.Header.LengthTicks);

        AssertThat(scene.Player.SeekTo(70 * Second)).IsTrue();

        // Restored at once: the 60 s Keyframe from the file, whose state matches the hash recorded there.
        AssertThat(scene.Match.CurrentTick).IsEqual(60 * Second);
        AssertThat(scene.Match.ComputeStateHash()).IsEqual(RecordedHashAt(replay, 60 * Second));
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(70 * Second);

        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        AssertThat(scene.Match.CurrentTick).IsEqual(replay.Header.LengthTicks);
        AssertThat(scene.Player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
    }

    [TestCase(Timeout = 180000)]
    public async Task SeekingFarAheadFastForwardsFromTheLatestKeyframe()
    {
        Replay replay = await RecordedBotMatchAsync();
        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(100 * Second);
        await scene.SeekAsync(5 * Second);
        AssertThat(scene.Match.CurrentTick).IsEqual(5 * Second);

        // Keyframes stand at 0, 60 and 120 s from the file and at 90 s from playing on from 60 s:
        // the jump starts from 90 s, not from 5 s.
        AssertThat(scene.Player.SeekTo(115 * Second)).IsTrue();
        AssertThat(scene.Match.CurrentTick).IsEqual(90 * Second);
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(115 * Second);

        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        AssertThat(scene.Player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
    }

    [TestCase(Timeout = 180000)]
    public async Task RestoringAKeyframeBringsBackWhatWasDestroyedSinceAndUndoesTheEnd()
    {
        Replay replay = await RecordedBotMatchAsync();
        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(70 * Second);

        // Wreck the match: kill Units, destroy buildings and an HQ, which ends it. Staging lands a
        // volley in a tick or two, so it is done before the next recorded hash takes playback out of sync.
        MatchController match = scene.Match;
        Unit cyanUnit = match.GetUnits(SideId.Cyan)[0];
        Building? cyanBuilding = System.Linq.Enumerable.FirstOrDefault(match.GetBuildings(SideId.Cyan), building => building.Type != BuildingIds.Hq);
        MatchStaging.Destroy(cyanBuilding is null ? [cyanUnit] : [cyanUnit, cyanBuilding]);
        MatchStaging.Destroy(match.GetHq(SideId.Orange)!);
        AssertThat(match.HasMatchEnded).IsTrue();
        await scene.Runner.SimulateFrames(2);

        AssertThat(scene.Player.SeekTo(65 * Second)).IsTrue();
        AssertThat(match.CurrentTick).IsEqual(60 * Second);
        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(match.ComputeStateHash()).IsEqual(RecordedHashAt(replay, 60 * Second));

        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        AssertThat(scene.Player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
    }

    /// <summary>From its start to the Closing Bell, with everything the Bots built, traded and bought in it.</summary>
    [TestCase(Timeout = 180000)]
    public async Task AWholeMatchOfShortEconomyPlaysBackInSyncAndJumps()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(ReplayTestMatches.BotDuel(MapSeed), new DefinitionId("short_economy")) with
        {
            Economy = new EconomySettings { LengthSeconds = MatchSeconds, OpeningCredits = 2000 },
        };
        Replay replay = await ReplayTestMatches.RecordAsync(settings, MatchSeconds + 10);
        AssertThat(replay.Header.LengthTicks).IsEqual(MatchSeconds * Second);

        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Match.HasMatchEnded).IsTrue();
        AssertThat(scene.Player.SeekTo(70 * Second)).IsTrue();
        AssertThat(scene.Match.CurrentTick).IsEqual(60 * Second);
        AssertThat(scene.Match.HasMatchEnded).IsFalse();
        AssertThat(scene.Match.ComputeStateHash()).IsEqual(RecordedHashAt(replay, 60 * Second));

        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        AssertThat(scene.Match.HasMatchEnded).IsTrue();
        AssertThat(scene.Player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
    }

    /// <summary>What a Scheme shows is a lie to the players of the match; whoever watches the Replay sees that and who is behind it. The Scheme is bought, as a Replay holds only Orders.</summary>
    [TestCase(Timeout = 180000)]
    public async Task ASpectatorOfAReplaySeesASchemeAndWhoIsBehindItBeforeAndAfterAJump()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(ReplayTestMatches.BotDuel(MapSeed), new DefinitionId("short_economy")) with
        {
            Economy = new EconomySettings { LengthSeconds = 100, OpeningCredits = 5000 },
        };
        DefinitionId played = default;
        Replay replay = await ReplayTestMatches.RecordAsync(settings, 60, match => played = BuyAndPlayAScheme(match), eventSeed: 2);

        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(5 * Second);
        AssertSeen();
        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        await scene.SeekAsync(5 * Second);
        AssertSeen();

        void AssertSeen()
        {
            MatchView view = scene.Match.LastView!;
            AssertThat(scene.Match.ControlledSeat).IsNull();
            AssertThat(view.Cards.Any(card => card.Card == played)).IsTrue();
            AssertThat(view.Tells.Single(tell => tell.Scheme == played).Sender).IsEqual(SideId.Orange);
            CardProp prop = UiTestHelper.FindAllOfType<CardProps>(scene.Nav).Single().Props.Values.Single(each => each.Tell?.Scheme == played);
            AssertThat(prop.SenderText).IsEqual("Sent by Orange");
        }
    }

    [TestCase(Timeout = 180000)]
    public async Task LettingGoOfTheTimelineEarlierSeeksBackward()
    {
        Replay replay = await RecordedBotMatchAsync();
        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(80 * Second);
        PlaybackBarView bar = scene.Nav.Hud!.PlaybackBar;

        bar.OnTimelineDragStarted();
        bar.Timeline.Value = 65 * Second;
        bar.OnTimelineDragEnded(true);

        AssertThat(scene.Match.CurrentTick).IsEqual(60 * Second);
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(65 * Second);
        AssertThat(bar.TimeLabel.Text).IsEqual(PlaybackBarView.TimeText(65 * Second, replay.Header.LengthTicks));
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
    }

    /// <summary>Orange buys a Scheme that needs no building, and uses it on Cyan or on a Good. The Bots stand still, or Orange's would use it first and Cyan's might find the Tell.</summary>
    private static DefinitionId BuyAndPlayAScheme(MatchController match)
    {
        string[] forSides = ["planted_rumour", "leaked_books"];
        string[] forGoods = ["false_shortage", "phantom_ship"];
        match.SetBotEnabled(false);
        match.RunTicks(1);
        StallSlot slot = match.Simulation!.BackMarket!.Slots.FirstOrDefault(each => each.Scheme is DefinitionId id && forSides.Concat(forGoods).Contains(id.Value));
        AssertThat(slot.Scheme).OverrideFailureMessage("The stall has none of them with this Event seed: take another.").IsNotNull();
        DefinitionId scheme = slot.Scheme!.Value;
        match.Submit(MatchOrder.BuyScheme(SideId.Orange, slot.Offer), outcome => AssertThat(outcome.Rejection).IsEqual(OrderRejection.None));
        match.RunTicks(1);
        match.Submit(
            forSides.Contains(scheme.Value) ? MatchOrder.PlaySchemeOnSide(SideId.Orange, scheme, SideId.Cyan) : MatchOrder.PlaySchemeOnGood(SideId.Orange, scheme, 1),
            outcome => AssertThat(outcome.Rejection).IsEqual(OrderRejection.None));
        match.RunTicks(1);
        return scheme;
    }

    private static ulong RecordedHashAt(Replay replay, long tick)
    {
        foreach (StateHashEntry entry in replay.Hashes)
        {
            if (entry.Tick == tick)
            {
                return entry.Hash;
            }
        }

        throw new InvalidOperationException($"No hash recorded at tick {tick}.");
    }

    /// <summary>A Replay open in a fresh match scene, its clock stopped so only seeks move it.</summary>
    private sealed class PlaybackScene : IAsyncDisposable
    {
        private PlaybackScene(ISceneRunner runner, NavSceneRoot nav)
        {
            Runner = runner;
            Nav = nav;
        }

        public ISceneRunner Runner { get; }
        public NavSceneRoot Nav { get; }
        public MatchController Match => Nav.MatchController;
        public ReplayPlayer Player => Nav.ReplayPlayer!;

        public static async Task<PlaybackScene> OpenAsync(Replay replay)
        {
            SceneRoutes.SceneChanger = _ => { };
            SceneRoutes.LoadReplay(replay);
            ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ReplayKeyframeScene" });
            var nav = NavSceneRoot.Instantiate();
            runner.Scene().AddChild(nav);
            nav.MatchController.SimulationSpeed = 0f;
            await runner.SimulateFrames(1);
            return new PlaybackScene(runner, nav);
        }

        public async Task SeekAsync(long tick)
        {
            Player.SeekTo(tick);
            await WaitForSeekAsync();
        }

        public async Task WaitForSeekAsync()
        {
            for (int frame = 0; frame < 200 && Player.IsSeeking; frame++)
            {
                Player.AdvanceSeek();
            }

            await Runner.SimulateFrames(1);
            AssertThat(Player.IsSeeking).IsFalse();
        }

        public ValueTask DisposeAsync()
        {
            Runner.Scene().QueueFree();
            return ValueTask.CompletedTask;
        }
    }
}
