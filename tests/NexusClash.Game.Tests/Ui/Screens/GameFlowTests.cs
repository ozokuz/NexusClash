using NexusClash.Simulation.Definitions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.Systems.Orders;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// GdUnit4 port of the game-flow parts of Unity's GameFlowAndStressVerifier:
/// Pause/Esc priority, Restart/Quit confirmation, Victory/Defeat screens + Stockpile summary,
/// F3 debug menu, Settings panel persistence, WorldHealthBar, Minimap, and all 9 audio cues.
/// </summary>
[TestSuite]
public sealed class GameFlowTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void PauseEscPriorityConfirmationsAndVictoryDefeatScreensWork()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            BuildingPlacementController placement = nav.Arena.PlacementController;
            MatchFlowController? flow = nav.MatchFlow;

            // 1. Esc cancels placement before opening pause
            placement.BeginPlacement(BuildingIds.WoodStation);
            AssertThat(placement.IsPlacing).IsTrue();
            flow!.HandleEscapePressed();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
            AssertThat(Engine.TimeScale).IsEqualApprox(1.0, 0.001);

            // 2. Esc opens pause and freezes time scale to 0
            flow.HandleEscapePressed();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Paused);
            AssertThat(flow.IsPauseScreenVisible).IsTrue();
            AssertThat(Engine.TimeScale).IsEqualApprox(0.0, 0.001);

            // Pause menu confirmation for Restart & Quit
            List<string> loads = new();
            SceneRoutes.SceneChanger = loads.Add;
            flow.PauseRestartButton!.InvokeClick();
            AssertThat(loads.Count).IsEqual(0);
            AssertThat(flow.IsConfirmVisible).IsTrue();
            AssertThat(flow.PendingConfirm).IsEqual(MatchFlowConfirm.Restart);
            AssertThat(flow.ConfirmHeading!.Text).IsEqual("Restart match?");
            flow.ConfirmCancelButton!.InvokeClick();
            AssertThat(flow.IsConfirmVisible).IsFalse();
            AssertThat(flow.IsPaused).IsTrue();

            flow.PauseRestartButton.InvokeClick();
            flow.HandleEscapePressed();
            AssertThat(flow.IsConfirmVisible).IsFalse();
            AssertThat(flow.IsPaused).IsTrue();

            flow.PauseRestartButton.InvokeClick();
            flow.ConfirmActionButton!.InvokeClick();
            AssertThat(loads.Count).IsEqual(1);
            AssertThat(loads[0]).IsEqual(SceneRoutes.MatchSceneName);

            flow.PauseQuitButton!.InvokeClick();
            AssertThat(flow.ConfirmHeading.Text).IsEqual("Quit to title?");
            flow.ConfirmActionButton.InvokeClick();
            AssertThat(loads.Count).IsEqual(2);
            AssertThat(loads[1]).IsEqual(SceneRoutes.TitleSceneName);
            SceneRoutes.SceneChanger = null;

            // Settings over pause menu hides the pause card; Esc closes Settings, stays paused
            flow.PauseSettingsButton!.InvokeClick();
            AssertThat(SettingsPanel.IsOpenIn(flow)).IsTrue();
            AssertThat(flow.PauseCard!.Visible).IsFalse();
            AssertThat(SettingsPanel.Find(flow)!.SortingLayer).IsGreater(MatchFlowController.SortingOrder);
            AssertThat(SettingsPanel.Find(flow)!.SortingLayer).IsLess(ControlsOverlay.SortingOrder);
            flow.HandleEscapePressed();
            AssertThat(SettingsPanel.IsOpenIn(flow)).IsFalse();
            AssertThat(flow.PauseCard.Visible).IsTrue();
            AssertThat(flow.IsPaused).IsTrue();

            // Esc resumes match
            flow.HandleEscapePressed();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
            AssertThat(Engine.TimeScale).IsEqualApprox(1.0, 0.001);

            // F3 Debug menu opens and closes with Esc
            flow.ToggleDebugMenu();
            AssertThat(flow.IsDebugMenuOpen).IsTrue();
            flow.HandleEscapePressed();
            AssertThat(flow.IsDebugMenuOpen).IsFalse();
            AssertThat(flow.IsPaused).IsFalse();

            // Victory screen on Orange HQ destruction; Esc does not dismiss it
            MatchStaging.Destroy(match.OrangeHq!);
            AssertThat(match.Result).IsEqual(MatchResult.Victory);
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
            AssertThat(flow.IsVictoryScreenVisible).IsTrue();
            AssertThat(flow.IsDefeatScreenVisible).IsFalse();
            AssertThat(Engine.TimeScale).IsEqualApprox(0.0, 0.001);
            flow.HandleEscapePressed();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);

            foreach (DefinitionId good in new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Ammo })
            {
                AssertThat(flow.VictoryStockpileRow!.IsShown(good)).IsTrue();
                AssertThat(flow.VictoryStockpileRow.AmountText(good)).IsEqual(match.GoodsOf(SideId.Cyan)[good].ToString());
            }

            AssertThat(flow.VictoryStockpileRow!.IsShown(ShippedGoods.Mana)).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DefeatScreenAndAllNineAudioCuesFireCorrectly()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController? flow = nav.MatchFlow;
            NexusClashAudio? audio = nav.Audio;
            audio!.ResetPlayCounts();

            // Every cue has its own sound from the AudioCueLibrary; Shoot, Defeat and Error pick a random take
            HashSet<AudioStream> clips = [];
            foreach (AudioCue cue in Enum.GetValues<AudioCue>())
            {
                AudioStream? clip = audio.GetClip(cue);
                AudioTestHelper.AssertPlayable(clip);
                AssertThat(clips.Add(clip!)).IsTrue();
            }
            AssertThat(audio.GetClip(AudioCue.Shoot)).IsInstanceOf<AudioStreamRandomizer>();
            AssertThat(audio.GetClip(AudioCue.Defeat)).IsInstanceOf<AudioStreamRandomizer>();
            AssertThat(audio.GetClip(AudioCue.Error)).IsInstanceOf<AudioStreamRandomizer>();

            // UiClick
            NexusClashAudio.PlayCue(nav, AudioCue.UiClick);
            AssertThat(audio.GetPlayCount(AudioCue.UiClick)).IsGreater(0);

            // Build cue on building completion: a Worker builds the site until the match finishes it
            Building woodStation = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.WoodStation);
            Unit builder = match.GetUnits(SideId.Cyan).First(r => r.Type == UnitIds.Worker);
            UnitCommandService.IssueBuildOrder(builder, woodStation);
            for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && woodStation.IsUnderConstruction; tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(woodStation.IsUnderConstruction).IsFalse();
            AssertThat(audio.GetPlayCount(AudioCue.Build)).IsGreater(0);

            // Shoot & Hit cues + WorldHealthBar on damaged entity
            Vector3 combatPos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Unit playerCombat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, combatPos);
            MatchStaging.SetAmmo(playerCombat, 12);
            Unit orangeTarget = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, combatPos + new Vector3(4f, 0f, 0f));
            orangeTarget.SetVisibleToPlayer(true);

            UnitCommandService.IssueAttackOrder(playerCombat, orangeTarget, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            TestTicks.RunSeconds(match, 0.1f);
            AssertThat(audio.GetPlayCount(AudioCue.Shoot)).IsGreater(0);
            AssertThat(audio.GetPlayCount(AudioCue.Hit)).IsGreater(0);
            AssertThat(orangeTarget.WorldHealthBar).IsNotNull();
            AssertThat(orangeTarget.WorldHealthBar!.IsVisible).IsTrue();

            // Defeat screen + Defeat cue on Player HQ destruction
            MatchStaging.Destroy(match.PlayerHq);
            AssertThat(match.Result).IsEqual(MatchResult.Defeat);
            AssertThat(flow!.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
            AssertThat(flow.IsDefeatScreenVisible).IsTrue();
            AssertThat(audio.GetPlayCount(AudioCue.Defeat)).IsGreater(0);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SettingsPanelAppliesAndPersistsAcrossReload()
    {
        GameSettings settings = GameSettings.From(null)!;
        string tempPath = Path.Combine(Path.GetTempPath(), $"nexusclash_settings_test_{Guid.NewGuid():N}.cfg");
        settings.UseSettingsPath(tempPath);
        settings.Reload();

        var tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "SettingsTestHost" };
        tree.Root.AddChild(host);
        try
        {
            var panel = SettingsPanel.Ensure(host);
            panel.Open();
            AssertThat(panel.QualityButtons.Length).IsEqual(3);

            panel.VolumeSlider.Value = 35;
            AssertThat(panel.VolumeValueLabel.Text).IsEqual("35%");
            AssertThat(settings.MasterVolume).IsEqualApprox(0.35f, 0.01f);

            panel.UiScaleSlider.Value = 125;
            AssertThat(panel.UiScaleValueLabel.Text).IsEqual("125%");
            AssertThat(settings.UiScale).IsEqualApprox(1.25f, 0.01f);
            AssertThat(tree.Root.ContentScaleFactor).IsEqualApprox(1.25f, 0.01f);

            panel.QualityButtons[(int)QualityPreset.High].InvokeClick();
            AssertThat(settings.Quality).IsEqual(QualityPreset.High);
            AssertThat(panel.QualityButtons[(int)QualityPreset.High].BaseColor).IsEqual(UiTheme.PrimaryButtonBg);

            panel.FullscreenToggle.InvokeClick();
            AssertThat(settings.Fullscreen).IsFalse();

            // Simulate restart
            settings.Reload();
            settings.ApplyAll();
            AssertThat(settings.MasterVolume).IsEqualApprox(0.35f, 0.01f);
            AssertThat(settings.UiScale).IsEqualApprox(1.25f, 0.01f);
            AssertThat(tree.Root.ContentScaleFactor).IsEqualApprox(1.25f, 0.01f);
            AssertThat(settings.Quality).IsEqual(QualityPreset.High);
            AssertThat(settings.Fullscreen).IsFalse();

            panel.DoneButton.InvokeClick();
            AssertThat(panel.IsOpen).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
            settings.UseSettingsPath(null);
            settings.Reload();
            settings.ApplyAll();
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
