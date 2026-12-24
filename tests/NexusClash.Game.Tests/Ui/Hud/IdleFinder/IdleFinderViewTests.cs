using System.Collections.Generic;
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
using NexusClash.Ui.Hud.IdleFinder;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.IdleFinder;

/// <summary>The HUD's Idle finder counts Idle Workers and Idle Combat robots; clicking a count selects them.</summary>
[TestSuite]
public sealed class IdleFinderViewTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void IdleCountsShowIdleRobotsAndClickSelectsThem()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            HumanPlayerInput input = nav.Arena!.PlayerInput;
            IdleFinderView view = nav.Hud!.IdleFinder;

            List<Robot> starting = new(match.GetRobots(SideId.Cyan));
            RobotCommandService.IssueMoveOrder(starting, new Vector3(30f, 0f, 30f));
            match.RunTicks(1);
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, hqPos + new Vector3(12f, 0f, 12f));
            Robot combatA = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, hqPos + new Vector3(14f, 0f, 12f));
            Robot combatB = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, hqPos + new Vector3(16f, 0f, 12f));

            view.Refresh();
            AssertThat(view.IsShown).IsTrue();
            AssertThat(view.IdleCount(RobotIds.Worker)).IsEqual(1);
            AssertThat(view.IdleCount(RobotIds.CombatRobot)).IsEqual(2);
            AssertThat(view.CountText(RobotIds.CombatRobot)).IsEqual("2");

            view.Button(RobotIds.CombatRobot).InvokeClick();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedRobots.Count).IsEqual(2);
            AssertThat(input.Selection.SelectedRobots.Contains(combatA)).IsTrue();
            AssertThat(input.Selection.SelectedRobots.Contains(combatB)).IsTrue();

            view.Button(RobotIds.Worker).InvokeClick();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedRobots.Count).IsEqual(1);
            AssertThat(input.Selection.SelectedRobots[0]).IsEqual(worker);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DamagedRobotHealingAtHqIsNotCounted()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            IdleFinderView view = nav.Hud!.IdleFinder;
            List<Robot> starting = new(match.GetRobots(SideId.Cyan));
            RobotCommandService.IssueMoveOrder(starting, new Vector3(30f, 0f, 30f));
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Robot combat = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, hqPos + new Vector3(6f, 0f, 0f));

            MatchStaging.Damage(combat, 10);
            view.Refresh();
            AssertThat(view.IdleCount(RobotIds.CombatRobot)).IsEqual(0);
            AssertThat(view.Button(RobotIds.CombatRobot).Disabled).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
