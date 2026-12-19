using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Spectator;

/// <summary>
/// A Defeated human switches to the Spectator view: while an ally still plays they see only their
/// Team's Fog of war, otherwise every view is open.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class DefeatedSpectatorTests
{
    private Node3D? _host;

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

    private NavSceneRoot StartMatch(MatchFormat format)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Format = format, Seats = MatchSeats.DefaultFor(format) });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        SceneRoutes.SetLoaderForTesting(_ => { });
        return nav;
    }

    [TestCase]
    public void SurrenderingWhileAnAllyPlaysOnShowsOnlyTheTeamsFog()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.TwoVsTwo);
        MatchController match = nav.MatchController;
        FogOfWarSystem fog = nav.FogOfWar;
        AssertThat(nav.Hud!.SpectatorPanel.IsShown).IsFalse();

        nav.MatchFlow!.SurrenderMatch();

        AssertThat(match.IsDefeated(SideId.Cyan)).IsTrue();
        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(nav.MatchFlow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
        AssertThat(match.IsSpectating).IsTrue();
        AssertThat(match.ControlledSide).IsNull();
        var team = FogView.Of(SideId.Cyan, SideId.Orange);
        AssertThat(fog.SpectatorView).IsEqual(team);
        AssertThat(fog.SpectatorViewChoices).ContainsExactly(team);
        AssertThat(nav.Hud.SpectatorPanel.IsShown).IsTrue();
        AssertThat(nav.Hud.SpectatorPanel.FogChoiceNames).ContainsExactly("Cyan + Orange");

        fog.ShowSpectatorView(FogView.FullReveal);
        AssertThat(fog.SpectatorView).IsEqual(team);
    }

    [TestCase]
    public void SurrenderingInFreeForAllOpensEveryView()
    {
        NavSceneRoot nav = StartMatch(MatchFormat.FreeForAllThree);
        MatchController match = nav.MatchController;
        FogOfWarSystem fog = nav.FogOfWar;

        nav.MatchFlow!.SurrenderMatch();

        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(match.IsSpectating).IsTrue();
        AssertThat(fog.SpectatorView).IsEqual(FogView.FullReveal);
        AssertThat(fog.SpectatorViewChoices).ContainsExactly(
            FogView.FullReveal, FogView.Of(SideId.Cyan), FogView.Of(SideId.Orange), FogView.Of(SideId.Lime));
        AssertThat(nav.Hud!.SpectatorPanel.IsShown).IsTrue();
    }
}
