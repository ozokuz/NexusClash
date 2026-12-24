using System.Collections.Generic;
using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>
/// GdUnit4 port of Unity's HotkeysVerifier: Controls sections/keys, Z/X/P factory hotkeys,
/// Q/Shift+Q Combat robot selection, R rearm hotkey, Controls overlay F1/Esc/? behavior,
/// and hotkeys ignored while paused or overlay open.
/// </summary>
[TestSuite]
public sealed class HotkeysTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ControlBindingsSectionsContainExpectedOrderAndKeys()
    {
        HashSet<string> keys = new();
        List<string> titles = new();
        foreach (ControlsSection section in ControlBindings.Sections)
        {
            titles.Add(section.Title);
            foreach (ControlsEntry entry in section.Entries)
            {
                foreach (string k in entry.Keys)
                {
                    keys.Add(k);
                }

                AssertThat(string.IsNullOrEmpty(entry.Description)).IsFalse();
            }
        }

        AssertThat(string.Join("|", titles)).IsEqual("Camera|Orders|Worker Orders|Command Groups|Building|Robot Factory|Other");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.QueueWorker)).IsEqual("Z");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.QueueCombatRobot)).IsEqual("X");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause)).IsEqual("P");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.SelectCombatRobots)).IsEqual("Q");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.RearmCombatRobots)).IsEqual("R");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.ToggleControls)).IsEqual("F1");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.FindIdleRobots)).IsEqual("I");

        foreach (string expected in new[] { "W", "A", "S", "D", "Wheel", "Space", "LMB", "RMB", "Shift", "Ctrl", "B", "1 – 8", "0 – 9", "Esc", "Q", "R", "Z", "X", "P", "I", "F1" })
        {
            AssertThat(keys.Contains(expected)).IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void InMatchHotkeysAndControlsOverlayBehaveCorrectly()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController? flow = nav.MatchFlow;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            ArenaHudController? hud = nav.Hud;
            SelectionManager selection = input.Selection;
            SideState player = match.GetSide(SideId.Cyan);
            match.SetGoods(player.Side, new GoodAmounts(500, 500, 500, 500, 500));

            // Robot Factory Z / X / P hotkeys
            Building factoryBuilding = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(factoryBuilding);
            RobotFactory? factory = factoryBuilding.RobotFactory;

            selection.SelectSingleBuilding(factoryBuilding);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory!.WaitingCount + (factory.HasActiveBuild ? 1 : 0)).IsEqual(1);
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatRobot, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory.WaitingCount + (factory.HasActiveBuild ? 1 : 0)).IsEqual(2);

            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory.IsPaused).IsTrue();
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory.IsPaused).IsFalse();

            // Ignored while paused
            flow!.PauseMatch();
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsFalse();
            match.RunTicks(1);
            AssertThat(input.HandleHotkey(ControlBindings.ToggleProductionPause, false, match)).IsFalse();
            flow.ResumeMatch();

            // Ignored while Controls overlay is open
            var overlay = ControlsOverlay.Ensure(host);
            overlay.Open();
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatRobot, false, match)).IsFalse();
            overlay.Close();

            // Q / Shift+Q Combat robot selection
            Vector3 spawnBase = match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f);
            Robot combatA = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, spawnBase);
            Robot combatB = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, spawnBase + new Vector3(2f, 0f, 0f));
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, spawnBase + new Vector3(-2f, 0f, 0f));
            match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, spawnBase + new Vector3(0f, 0f, 3f));

            selection.SelectSingleRobot(worker);
            AssertThat(input.HandleHotkey(ControlBindings.SelectCombatRobots, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots.Contains(combatA)).IsTrue();
            AssertThat(selection.SelectedRobots.Contains(combatB)).IsTrue();
            AssertThat(selection.SelectedRobots.Contains(worker)).IsFalse();

            selection.SelectSingleRobot(worker);
            AssertThat(input.HandleHotkey(ControlBindings.SelectCombatRobots, true, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedRobots.Contains(worker)).IsTrue();
            AssertThat(selection.SelectedRobots.Contains(combatA)).IsTrue();

            // R rearm hotkey with no Munitions Factory shows notice
            selection.ReplaceWithRobots(new[] { combatA, combatB });
            hud!.Notice.Hide();
            input.HandleHotkey(ControlBindings.RearmCombatRobots, false, match);
            match.RunTicks(1);
            AssertThat(hud.Notice.IsVisible).IsTrue();
            AssertThat(hud.Notice.Message).IsEqual("No reachable Munitions Factory");

            // ? button opens Controls overlay, freezes time; Esc closes without opening pause
            hud.ControlsButton.InvokeClick();
            match.RunTicks(1);
            AssertThat(overlay.IsOpen).IsTrue();
            AssertThat(MatchFlowController.IsOverlayActiveIn(flow)).IsTrue();
            AssertThat(Engine.TimeScale).IsEqualApprox(0.0, 0.001);

            flow.HandleEscapePressed();
            AssertThat(overlay.IsOpen).IsFalse();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
            AssertThat(Engine.TimeScale).IsEqualApprox(1.0, 0.001);

            // F1 toggles overlay
            AssertThat(overlay.HandleToggleKey()).IsTrue();
            AssertThat(overlay.IsOpen).IsTrue();
            AssertThat(overlay.HandleToggleKey()).IsTrue();
            AssertThat(overlay.IsOpen).IsFalse();

            // Opened over pause menu: Esc closes only Controls, stays paused
            flow.PauseMatch();
            overlay.Open();
            AssertThat(overlay.SortingLayer).IsGreater(MatchFlowController.SortingOrder);
            flow.HandleEscapePressed();
            AssertThat(overlay.IsOpen).IsFalse();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Paused);
            AssertThat(Engine.TimeScale).IsEqualApprox(0.0, 0.001);
            flow.ResumeMatch();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
