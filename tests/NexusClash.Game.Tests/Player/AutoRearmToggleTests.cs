using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>
/// The Auto-rearm toggle (#136): the hotkey and the selection panel button act on the selected Combat
/// robots, and the Info card shows each robot's setting.
/// </summary>
[TestSuite]
public sealed class AutoRearmToggleTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TheToggleHasAHotkeyInTheControlsOverlay()
    {
        AssertThat(ControlBindings.KeyLabel(ControlBindings.ToggleAutoRearm)).IsEqual("T");
        bool listed = false;
        foreach (ControlsSection section in ControlBindings.Sections)
        {
            foreach (ControlsEntry entry in section.Entries)
            {
                listed |= entry.Description.Contains("Auto-rearm") && entry.Keys.Contains("T");
            }
        }

        AssertThat(listed).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheHotkeyTurnsAMixedSelectionOnThenAllOff()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            Vector3 spawnBase = match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f);
            Robot combatA = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, spawnBase);
            Robot combatB = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, spawnBase + new Vector3(2f, 0f, 0f));
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, spawnBase + new Vector3(-2f, 0f, 0f));
            RobotCommandService.IssueSetAutoRearmOrder(new[] { combatA }, true, match);

            input.Selection.ReplaceWithRobots(new[] { combatA, combatB, worker });
            AssertThat(input.HandleHotkey(ControlBindings.ToggleAutoRearm, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(combatA.Combat!.AutoRearm).IsTrue();
            AssertThat(combatB.Combat!.AutoRearm).IsTrue();

            AssertThat(input.HandleHotkey(ControlBindings.ToggleAutoRearm, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(combatA.Combat.AutoRearm).IsFalse();
            AssertThat(combatB.Combat.AutoRearm).IsFalse();

            input.Selection.SelectSingleRobot(worker);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleAutoRearm, false, match)).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheSelectionPanelButtonTogglesAndTheInfoCardShowsEachRobotsSetting()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            ArenaHudController hud = nav.Hud!;
            SelectionPanelView panel = hud.SelectionView;
            Vector3 spawnBase = match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f);
            Robot combatA = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, spawnBase);
            Robot combatB = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, spawnBase + new Vector3(2f, 0f, 0f));
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, spawnBase + new Vector3(-2f, 0f, 0f));

            // One Combat robot: the button and the details line show its setting.
            input.Selection.SelectSingleRobot(combatA);
            AssertThat(panel.AutoRearmButton.Visible).IsTrue();
            AssertThat(panel.AutoRearmButton.Text).IsEqual("Auto-rearm: Off");
            AssertThat(panel.DetailsLabel.Text).Contains("Auto-rearm off");

            panel.AutoRearmButton.InvokeClick();
            match.RunTicks(1);
            panel.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
            AssertThat(combatA.Combat!.AutoRearm).IsTrue();
            AssertThat(panel.AutoRearmButton.Text).IsEqual("Auto-rearm: On");
            AssertThat(panel.DetailsLabel.Text).Contains("Auto-rearm on");

            // Several Robots: each Combat robot's tile shows its own setting.
            input.Selection.ReplaceWithRobots(new[] { combatA, combatB, worker });
            AssertThat(panel.AutoRearmButton.Visible).IsTrue();
            AssertThat(panel.AutoRearmButton.Text).IsEqual("Auto-rearm: Some");
            AssertThat(TileFor(panel, combatA).AutoRearmIndicator.Visible).IsTrue();
            AssertThat(TileFor(panel, combatB).AutoRearmIndicator.Visible).IsFalse();
            AssertThat(TileFor(panel, worker).AutoRearmIndicator.Visible).IsFalse();

            // Workers alone have no Auto-rearm.
            input.Selection.SelectSingleRobot(worker);
            AssertThat(panel.AutoRearmButton.Visible).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static RobotTile TileFor(SelectionPanelView panel, Robot robot)
    {
        for (int i = 0; i < panel.Tiles.TileCount; i++)
        {
            RobotTile tile = panel.Tiles.Tile(i);
            if (tile.RobotId == SelectionManager.IdOf(robot))
            {
                return tile;
            }
        }

        throw new System.InvalidOperationException($"No tile for {robot.Name}");
    }
}
