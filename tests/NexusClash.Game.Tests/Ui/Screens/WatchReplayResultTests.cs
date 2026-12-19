using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Replays;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The results screen offers Watch Replay next to Back to Match setup once the match's Replay is
/// saved: at once for the Host, who recorded it, and for a LAN Guest once the Host's Replay arrives.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WatchReplayResultTests
{
    private const string Folder = "user://test_replays_result/";

    private Node3D? _host;

    [BeforeTest]
    public void SetUp()
    {
        foreach (ReplayEntry entry in new ReplayLibrary(Folder).List())
        {
            ReplayLibrary.Delete(entry.Path);
        }
    }

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        SceneRoutes.ResetMatchSettingsForTesting();
    }

    private NavSceneRoot StartMatch(int seed)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, MapSeed = seed });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.ReplayRecorder!.Library = new ReplayLibrary(Folder);
        return nav;
    }

    private static void DestroyHq(MatchController match, SideId side)
    {
        Building hq = match.GetHq(side)!;
        hq.TakeDamage(hq.CurrentHp);
    }

    [TestCase]
    public void TheHostCanWatchTheReplayOfTheMatchJustPlayed()
    {
        NavSceneRoot nav = StartMatch(4242);
        List<string> loads = new();
        SceneRoutes.SetLoaderForTesting(loads.Add);
        AssertThat(nav.MatchFlow!.VictoryScreen.WatchReplayButton.Visible).IsFalse();

        DestroyHq(nav.MatchController, SideId.Orange);

        AssertThat(nav.MatchFlow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
        AssertThat(nav.MatchFlow.VictoryScreen.WatchReplayButton.Visible).IsTrue();
        AssertThat(nav.MatchFlow.VictoryScreen.BackToMatchSetupButton.Visible).IsTrue();
        AssertThat(nav.MatchFlow.VictoryScreen.WatchReplayButton.GetIndex())
            .IsEqual(nav.MatchFlow.VictoryScreen.BackToMatchSetupButton.GetIndex() + 1);

        nav.MatchFlow.VictoryScreen.WatchReplayButton.InvokeClick();

        AssertThat(loads).ContainsExactly(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentReplay).IsNotNull();
        AssertThat(SceneRoutes.CurrentReplay!.Header.MatchSettings().MapSeed).IsEqual(4242);
        AssertThat(SceneRoutes.CurrentReplay.Header.Winner).IsEqual(SideId.Cyan);
    }

    [TestCase]
    public void WatchReplayShowsOnlyWhileAReplayIsOffered()
    {
        // A LAN Guest records nothing; its session offers the Host's Replay once it arrives.
        NavSceneRoot nav = StartMatch(77);
        DestroyHq(nav.MatchController, SideId.Cyan);
        AssertThat(nav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
        ReplayEntry saved = nav.ReplayRecorder!.Saved!;
        AssertThat(nav.MatchFlow.DefeatScreen.WatchReplayButton.Visible).IsTrue();

        nav.MatchFlow.OfferReplay(null);
        AssertThat(nav.MatchFlow.DefeatScreen.WatchReplayButton.Visible).IsFalse();

        nav.MatchFlow.OfferReplay(saved);
        AssertThat(nav.MatchFlow.DefeatScreen.WatchReplayButton.Visible).IsTrue();
    }
}
