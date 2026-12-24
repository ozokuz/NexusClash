using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>
/// The multi-Robot Info card: one tile per selected Robot, grouped by type, with live HP /
/// Magazine / Cargo mini bars; tile clicks and Shift-clicks change the selection; large
/// selections are capped with a "+N" overflow.
/// </summary>
[TestSuite]
public sealed class RobotTileGridTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void MixedSelectionShowsOneTilePerRobotGroupedByTypeWithLiveBars()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Robot combat = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, pos);
            Robot workerA = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, pos + new Vector3(2f, 0f, 0f));
            Robot workerB = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, pos + new Vector3(4f, 0f, 0f));

            input.Selection.ReplaceWithRobots(new List<Robot> { combat, workerA, workerB });
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

            RobotTileGrid grid = view.Tiles;
            AssertThat(grid.Visible).IsTrue();
            AssertThat(grid.TileCount).IsEqual(3);
            AssertThat(grid.IsMoreShown).IsFalse();

            // Grouped by type: Workers first, then Combat robots.
            AssertThat(grid.Tile(0).RobotId).IsEqual(SelectionManager.IdOf(workerA));
            AssertThat(grid.Tile(1).RobotId).IsEqual(SelectionManager.IdOf(workerB));
            AssertThat(grid.Tile(2).RobotId).IsEqual(SelectionManager.IdOf(combat));
            AssertThat(grid.Tile(0).IsCargoShown).IsTrue();
            AssertThat(grid.Tile(0).IsMagazineShown).IsFalse();
            AssertThat(grid.Tile(2).IsMagazineShown).IsTrue();
            AssertThat(grid.Tile(2).IsCargoShown).IsFalse();
            AssertThat(grid.Tile(2).HpFraction).IsEqualApprox(1f, 0.001f);
            AssertThat(grid.Tile(0).CargoFraction).IsEqualApprox(0f, 0.001f);

            // Live: damage and spent ammo show on the next refresh.
            MatchStaging.Damage(combat, combat.MaxHp / 2);
            MatchStaging.SetAmmo(combat, 0);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
            AssertThat(grid.Tile(2).HpFraction).IsEqualApprox(combat.CurrentHp / (float)combat.MaxHp, 0.001f);
            AssertThat(grid.Tile(2).HpFraction).IsLess(0.75f);
            AssertThat(grid.Tile(2).MagazineFraction).IsEqualApprox(0f, 0.001f);

            // A single Robot shows the single-Robot card, not the tiles.
            input.Selection.SelectSingleRobot(combat);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
            AssertThat(grid.Visible).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClickingATileSelectsOnlyThatRobotAndShiftClickRemovesIt()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, pos);
            Robot combatA = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, pos + new Vector3(2f, 0f, 0f));
            Robot combatB = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, pos + new Vector3(4f, 0f, 0f));
            SideState side = match.GetSide(SideId.Cyan);

            input.Selection.ReplaceWithRobots(new List<Robot> { worker, combatA, combatB });
            view.Refresh(input.Selection, side, match);

            view.Tiles.Tile(1).Click(shiftHeld: true);
            AssertThat(input.Selection.SelectedRobots.Count).IsEqual(2);
            AssertThat(new List<Robot>(input.Selection.SelectedRobots).Contains(combatA)).IsFalse();
            AssertThat(view.Tiles.TileCount).IsEqual(2);

            view.Tiles.Tile(1).Click(shiftHeld: false);
            AssertThat(input.Selection.SelectedRobots.Count).IsEqual(1);
            AssertThat(input.Selection.SelectedRobots[0]).IsSame(combatB);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LargeSelectionsAreCappedWithAPlusNOverflow()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            List<Robot> robots = new();
            for (int i = 0; i < 30; i++)
            {
                DefinitionId type = i % 3 == 0 ? RobotIds.Worker : RobotIds.CombatRobot;
                robots.Add(match.SpawnRobot(SideId.Cyan, type, pos + new Vector3(i % 6 * 1.5f, 0f, i / 6 * 1.5f)));
            }

            input.Selection.ReplaceWithRobots(robots);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

            AssertThat(view.TitleLabel.Text).IsEqual("30 Robots");
            AssertThat(view.Tiles.TileCount).IsEqual(RobotTileGrid.MaxTiles);
            AssertThat(RobotTileGrid.MaxTiles).IsEqual(24);
            AssertThat(view.Tiles.IsMoreShown).IsTrue();
            AssertThat(view.Tiles.MoreText).IsEqual("+6");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static (MatchController Match, HumanPlayerInput Input, SelectionPanelView View) Setup(NavSceneRoot nav)
    {
        MatchController match = nav.Arena!.MatchController;
        ArenaHudController hud = nav.Hud!;
        return (match, nav.Arena.PlayerInput, hud.SelectionView);
    }
}
