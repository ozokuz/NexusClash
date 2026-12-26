using System.Collections.Generic;
using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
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
/// Q/Shift+Q Combat unit selection, R rearm hotkey, Controls overlay F1/Esc/? behavior,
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

        AssertThat(string.Join("|", titles)).IsEqual("Camera|Orders|Worker Orders|Hero|Command Groups|Building|Production building|Market|Research|Other");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.QueueWorker)).IsEqual("Z");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.QueueCombatUnit)).IsEqual("X");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause)).IsEqual("P");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.SelectCombatUnits)).IsEqual("Q");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.RearmCombatUnits)).IsEqual("R");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.ToggleControls)).IsEqual("F1");
        AssertThat(ControlBindings.KeyLabel(ControlBindings.FindIdleUnits)).IsEqual("I");

        foreach (string expected in new[] { "W", "A", "S", "D", "Wheel", "Space", "LMB", "RMB", "Shift", "Ctrl", "B", "1 – 9", "0 – 9", "Esc", "Q", "R", "Z", "X", "P", "I", "F1", "H", "C", "0", "-" })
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
            match.SetGoods(player.Side, ShippedGoods.Of(500, 500, 500, 500, 500));

            // Production building Z / X / P hotkeys
            Building factoryBuilding = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(factoryBuilding);
            ProductionBuilding? factory = factoryBuilding.ProductionBuilding;

            selection.SelectSingleBuilding(factoryBuilding);
            AssertThat(input.HandleHotkey(ControlBindings.QueueWorker, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory!.WaitingCount + (factory.HasActiveBuild ? 1 : 0)).IsEqual(1);
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatUnit, false, match)).IsTrue();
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
            AssertThat(input.HandleHotkey(ControlBindings.QueueCombatUnit, false, match)).IsFalse();
            overlay.Close();

            // Q / Shift+Q Combat unit selection
            Vector3 spawnBase = match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f);
            Unit combatA = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, spawnBase);
            Unit combatB = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, spawnBase + new Vector3(2f, 0f, 0f));
            Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, spawnBase + new Vector3(-2f, 0f, 0f));
            match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, spawnBase + new Vector3(0f, 0f, 3f));

            selection.SelectSingleUnit(worker);
            AssertThat(input.HandleHotkey(ControlBindings.SelectCombatUnits, false, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedUnits.Contains(combatA)).IsTrue();
            AssertThat(selection.SelectedUnits.Contains(combatB)).IsTrue();
            AssertThat(selection.SelectedUnits.Contains(worker)).IsFalse();

            selection.SelectSingleUnit(worker);
            AssertThat(input.HandleHotkey(ControlBindings.SelectCombatUnits, true, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(selection.SelectedUnits.Contains(worker)).IsTrue();
            AssertThat(selection.SelectedUnits.Contains(combatA)).IsTrue();

            // R rearm hotkey with no Munitions Factory shows notice
            selection.ReplaceWithUnits(new[] { combatA, combatB });
            hud!.Notice.Hide();
            input.HandleHotkey(ControlBindings.RearmCombatUnits, false, match);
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
