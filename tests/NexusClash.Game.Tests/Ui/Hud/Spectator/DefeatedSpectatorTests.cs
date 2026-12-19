using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Robots;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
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
        TestSceneRoutes.Reset();
    }

    private NavSceneRoot StartMatch(MatchFormat format)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Format = format, Seats = MatchSeats.DefaultFor(format) });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        SceneRoutes.SceneChanger = _ => { };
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

        // What is shown is the Team's view: no enemy out of the Team's sight in the view or on the minimap.
        match.RunTicks(1);
        MatchView view = match.LastView!;
        AssertThat(view.Viewer).IsEqual(Viewer.Of(SideId.Cyan));
        nav.Hud.Minimap.RefreshNow(match);
        int enemies = 0;
        foreach (SideId enemy in match.EnemiesOf(SideId.Cyan))
        {
            // The Host draws only what the view shows, so an enemy out of sight has no node at all.
            foreach (RobotState robot in TestRobots.Of(match, enemy))
            {
                enemies++;
                AssertThat(view.Sees(robot.Id)).IsFalse();
                AssertThat(match.TryGetRobot(robot.Id, out _)).IsFalse();
            }

            foreach (Building building in match.GetBuildings(enemy))
            {
                AssertThat(view.Sees(building.Id)).IsFalse();
                AssertThat(nav.Hud.Minimap.IsEntityVisibleOnMinimap(building)).IsFalse();
            }
        }

        AssertThat(enemies).IsGreater(0);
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
