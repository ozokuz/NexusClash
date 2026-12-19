using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud.Playback;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Seeking a Replay backward (ADR 0009): playback keeps an in-memory keyframe of the whole
/// simulation every 30 s of match time; a backward seek restores the nearest earlier keyframe and
/// fast-forwards, and the re-simulated match reproduces every recorded state hash.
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
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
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

        AssertThat(scene.Player.SeekTo(40 * Second)).IsTrue();

        // Restored at once: the 30 s keyframe, whose state matches the hash recorded there.
        AssertThat(scene.Match.CurrentTick).IsEqual(30 * Second);
        AssertThat(scene.Match.ComputeStateHash()).IsEqual(RecordedHashAt(replay, 30 * Second));
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(40 * Second);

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

        // Keyframes stand at 0, 30, 60 and 90 s: the jump starts from 90 s, not from 5 s.
        AssertThat(scene.Player.SeekTo(120 * Second)).IsTrue();
        AssertThat(scene.Match.CurrentTick).IsEqual(90 * Second);
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(120 * Second);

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

        // Wreck the match: kill Robots, destroy buildings and an HQ, which ends it.
        MatchController match = scene.Match;
        foreach (SideId side in match.SideIds)
        {
            foreach (Robot robot in new List<Robot>(match.GetRobots(side)))
            {
                robot.TakeDamage(robot.CurrentHp);
            }

            foreach (Building building in new List<Building>(match.GetBuildings(side)))
            {
                if (building.Type != BuildingType.HQ)
                {
                    building.TakeDamage(building.CurrentHp);
                }
            }
        }
        match.GetHq(SideId.Orange)!.TakeDamage(match.GetHq(SideId.Orange)!.CurrentHp);
        AssertThat(match.HasMatchEnded).IsTrue();
        await scene.Runner.SimulateFrames(2);

        AssertThat(scene.Player.SeekTo(35 * Second)).IsTrue();
        AssertThat(match.CurrentTick).IsEqual(30 * Second);
        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(match.ComputeStateHash()).IsEqual(RecordedHashAt(replay, 30 * Second));

        await scene.SeekAsync(replay.Header.LengthTicks);
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
        AssertThat(scene.Player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
    }

    [TestCase(Timeout = 180000)]
    public async Task LettingGoOfTheTimelineEarlierSeeksBackward()
    {
        Replay replay = await RecordedBotMatchAsync();
        await using PlaybackScene scene = await PlaybackScene.OpenAsync(replay);
        await scene.SeekAsync(80 * Second);
        PlaybackBarView bar = scene.Nav.Hud!.PlaybackBar;

        bar.OnTimelineDragStarted();
        bar.Timeline.Value = 45 * Second;
        bar.OnTimelineDragEnded(true);

        AssertThat(scene.Match.CurrentTick).IsEqual(30 * Second);
        await scene.WaitForSeekAsync();
        AssertThat(scene.Match.CurrentTick).IsEqual(45 * Second);
        AssertThat(bar.TimeLabel.Text).IsEqual(PlaybackBarView.TimeText(45 * Second, replay.Header.LengthTicks));
        AssertThat(scene.Player.IsOutOfSync).IsFalse();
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
            SceneRoutes.SetLoaderForTesting(_ => { });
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
                await Runner.SimulateFrames(1);
            }

            AssertThat(Player.IsSeeking).IsFalse();
        }

        public ValueTask DisposeAsync()
        {
            Runner.Scene().QueueFree();
            return ValueTask.CompletedTask;
        }
    }
}
