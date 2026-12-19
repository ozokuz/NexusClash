using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// When no human holds a Seat, the match can be paused and run at 0.5× to 8× by running several
/// simulation ticks per frame. A match with a human in any Seat always runs at 1×. A speed change
/// takes effect from the next frame, never inside a tick or a frame's run of ticks.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PlaybackSpeedTests
{
    private Node3D? host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
        if (host != null && GodotObject.IsInstanceValid(host))
        {
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
        host = null;
    }

    private MatchController LoadMatch(MatchSeats seats)
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { Seats = seats });

        host = new Node3D { Name = "PlaybackSpeedHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(host);
        NavSceneRoot nav = NavSceneRoot.Instantiate();
        host.AddChild(nav);
        nav.MatchController.InitializeMatch();
        return nav.MatchController;
    }

    /// <summary>Feeds the match one frame lasting exactly one tick of real time; returns the ticks it ran.</summary>
    private static long RunOneTickOfFrameTime(MatchController match)
    {
        long before = match.CurrentTick;
        match._Process(SimulationClock.TickSeconds);
        return match.CurrentTick - before;
    }

    [TestCase]
    public void TheSpeedStepsAreHalfToEightTimes()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);

        AssertThat(match.PlaybackSpeeds).ContainsExactly(0.5f, 1f, 2f, 4f, 8f);
        AssertThat(match.PlaybackSpeed).IsEqual(1f);
        AssertThat(match.IsPlaybackPaused).IsFalse();
    }

    [TestCase]
    public void WithNoHumanInAnySeatTheSpeedRunsSeveralTicksPerFrame()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        AssertThat(match.CanChangePlaybackSpeed).IsTrue();

        AssertThat(match.SetPlaybackSpeed(8f)).IsTrue();
        AssertThat(RunOneTickOfFrameTime(match)).IsEqual(8);

        AssertThat(match.SetPlaybackSpeed(2f)).IsTrue();
        AssertThat(RunOneTickOfFrameTime(match)).IsEqual(2);

        AssertThat(match.SetPlaybackSpeed(0.5f)).IsTrue();
        AssertThat(RunOneTickOfFrameTime(match) + RunOneTickOfFrameTime(match)).IsEqual(1);
    }

    [TestCase]
    public void PausingStopsTicksAndResumingKeepsTheChosenSpeed()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        match.SetPlaybackSpeed(4f);

        AssertThat(match.SetPlaybackPaused(true)).IsTrue();
        AssertThat(RunOneTickOfFrameTime(match)).IsEqual(0);
        AssertThat(match.PlaybackSpeed).IsEqual(4f);

        match.SetPlaybackPaused(false);
        AssertThat(RunOneTickOfFrameTime(match)).IsEqual(4);
    }

    [TestCase]
    public void ASpeedChangeTakesEffectFromTheNextFrameWithoutRunningOrDroppingATick()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        match._Process(SimulationClock.TickSeconds * 0.5);
        long tick = match.CurrentTick;

        match.SetPlaybackSpeed(8f);
        AssertThat(match.CurrentTick).IsEqual(tick);

        // Half a tick was already banked at 1×; the next tick of frame time adds eight more.
        match._Process(SimulationClock.TickSeconds);
        AssertThat(match.CurrentTick - tick).IsEqual(8);
    }

    [TestCase]
    public void WithAHumanInASeatTheMatchAlwaysRunsAtNormalSpeed()
    {
        MatchController match = LoadMatch(MatchSeats.HostVsBot);

        AssertThat(match.CanChangePlaybackSpeed).IsFalse();
        AssertThat(match.SetPlaybackSpeed(8f)).IsFalse();
        AssertThat(match.SetPlaybackPaused(true)).IsFalse();
        AssertThat(match.PlaybackSpeed).IsEqual(1f);
        AssertThat(RunOneTickOfFrameTime(match)).IsEqual(1);
    }

    [TestCase]
    public void OnlyTheSpeedStepsCanBeChosen()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);

        AssertThat(match.SetPlaybackSpeed(3f)).IsFalse();
        AssertThat(match.SetPlaybackSpeed(0f)).IsFalse();
        AssertThat(match.PlaybackSpeed).IsEqual(1f);
    }
}
