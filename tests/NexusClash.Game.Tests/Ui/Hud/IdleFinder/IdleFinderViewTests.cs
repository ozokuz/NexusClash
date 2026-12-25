using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Units;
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

/// <summary>The HUD's Idle finder counts Idle Workers and Idle Combat units; clicking a count selects them.</summary>
[TestSuite]
public sealed class IdleFinderViewTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void IdleCountsShowIdleUnitsAndClickSelectsThem()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            HumanPlayerInput input = nav.Arena!.PlayerInput;
            IdleFinderView view = nav.Hud!.IdleFinder;

            List<Unit> starting = new(match.GetUnits(SideId.Cyan));
            UnitCommandService.IssueMoveOrder(starting, new Vector3(30f, 0f, 30f));
            match.RunTicks(1);
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, hqPos + new Vector3(12f, 0f, 12f));
            Unit combatA = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hqPos + new Vector3(14f, 0f, 12f));
            Unit combatB = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hqPos + new Vector3(16f, 0f, 12f));

            view.Refresh();
            AssertThat(view.IsShown).IsTrue();
            AssertThat(view.IdleCount(UnitIds.Worker)).IsEqual(1);
            AssertThat(view.IdleCount(UnitIds.CombatRobot)).IsEqual(2);
            AssertThat(view.CountText(UnitIds.CombatRobot)).IsEqual("2");

            view.Button(UnitIds.CombatRobot).InvokeClick();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(2);
            AssertThat(input.Selection.SelectedUnits.Contains(combatA)).IsTrue();
            AssertThat(input.Selection.SelectedUnits.Contains(combatB)).IsTrue();

            view.Button(UnitIds.Worker).InvokeClick();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(1);
            AssertThat(input.Selection.SelectedUnits[0]).IsEqual(worker);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DamagedUnitHealingAtHqIsNotCounted()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            IdleFinderView view = nav.Hud!.IdleFinder;
            List<Unit> starting = new(match.GetUnits(SideId.Cyan));
            UnitCommandService.IssueMoveOrder(starting, new Vector3(30f, 0f, 30f));
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Unit combat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hqPos + new Vector3(6f, 0f, 0f));

            MatchStaging.Damage(combat, 10);
            view.Refresh();
            AssertThat(view.IdleCount(UnitIds.CombatRobot)).IsEqual(0);
            AssertThat(view.Button(UnitIds.CombatRobot).Disabled).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
