using NexusClash.Simulation;
using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Records Bot matches as Replays and plays them back through the match scene, the way the game
/// does: <see cref="SceneRoutes.LoadReplay"/> and a fresh <see cref="NavSceneRoot"/>.
/// </summary>
public static class ReplayTestMatches
{
    /// <summary>A Bot-vs-Bot duel on plentiful Goods and rich Deposits, so the Bots give many orders early.</summary>
    public static MatchSettings BotDuel(int mapSeed) =>
        new MatchSettings(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich)
        {
            Seats = MatchSeats.BotVsBot,
            MapSeed = mapSeed,
        };

    /// <summary>Plays <paramref name="settings"/> for <paramref name="seconds"/> of match time, after what <paramref name="play"/> does in it, and returns its recording. What chance brings differs from run to run without an <paramref name="eventSeed"/>.</summary>
    public static async Task<Replay> RecordAsync(MatchSettings settings, int seconds, Action<MatchController>? play = null, int? eventSeed = null)
    {
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadMatchScene(settings);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ReplayRecordScene" });
        var nav = NavSceneRoot.Instantiate();
        nav.MatchController.RecordedEventSeed = eventSeed;
        runner.Scene().AddChild(nav);
        try
        {
            MatchController match = nav.MatchController;
            match.SimulationSpeed = 0f;
            AssertThat(nav.ReplayRecorder!.IsRecording).IsTrue();
            await runner.SimulateFrames(1);

            play?.Invoke(match);
            long totalTicks = seconds * TickRate.TicksPerSecond;
            while (match.CurrentTick < totalTicks && !match.HasMatchEnded)
            {
                match.RunTicks((int)Math.Min(300, totalTicks - match.CurrentTick));
            }

            if (nav.ReplayRecorder.Saved is not { } saved)
            {
                return nav.ReplayRecorder.Snapshot()!;
            }

            // The match ended, so it is in a file by now.
            Replay replay = ReplayLibrary.Load(saved.Path);
            ReplayLibrary.Delete(saved.Path);
            return replay;
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    /// <summary>
    /// Opens <paramref name="replay"/> in a fresh match scene and plays it to its end or until it goes
    /// out of sync, <paramref name="ticksPerFrame"/> ticks per frame; <paramref name="inspect"/> sees
    /// the scene before it is freed.
    /// </summary>
    public static async Task PlayAsync(Replay replay, int ticksPerFrame = 30, Action<NavSceneRoot>? inspect = null)
    {
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadReplay(replay);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ReplayPlaybackScene" });
        var nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);
        try
        {
            MatchController match = nav.MatchController;
            match.SimulationSpeed = 0f;
            await runner.SimulateFrames(1);
            while (!match.IsSimulationHalted && match.CurrentTick < replay.Header.LengthTicks)
            {
                match.RunTicks(ticksPerFrame);
            }

            await runner.SimulateFrames(1);
            inspect?.Invoke(nav);
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    /// <summary>What a played Replay came to, read before its scene is freed.</summary>
    public sealed record Outcome(int VerifiedHashes, long? OutOfSyncTick, long ReachedTick, bool Halted, bool StatusShown);

    public static async Task<Outcome> PlayToOutcomeAsync(Replay replay, int ticksPerFrame = 30)
    {
        Outcome? outcome = null;
        await PlayAsync(replay, ticksPerFrame, nav =>
        {
            ReplayPlayer player = nav.ReplayPlayer!;
            outcome = new Outcome(
                player.VerifiedHashCount,
                player.OutOfSyncTick,
                nav.MatchController.CurrentTick,
                nav.MatchController.IsSimulationHalted,
                nav.Hud!.PlaybackBar.ReplayStatus.Visible);
        });
        return outcome!;
    }
}
