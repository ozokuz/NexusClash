using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// Every screen takes its colours, fonts and StyleBoxes from the UI theme: with the title
/// screen, the HUD and every overlay built and shown, no Control carries a styling override.
/// </summary>
[TestSuite]
public sealed class ThemeStylingTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TitleScreenAndItsOverlaysCarryNoCodeSetStyling()
    {
        // Saved Seats with a Guest would start hosting and leave the LanSession listening.
        using System.IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_theme_styling.cfg");
        TitleSceneRoot title = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            TitleScreenController controller = title.TitleController;
            controller.OpenChangelog();
            controller.OpenReplays();
            controller.OpenJoinMatch();
            controller.JoinMatch.SetStatus("Could not connect", isError: true);
            controller.OpenMatchSetup();
            SettingsPanel.Ensure(host).Open();
            ControlsOverlay.Ensure(host).Open();
            FieldGuide.Ensure(host).Open();

            var tree = (SceneTree)Engine.GetMainLoop();
            List<string> overrides = ThemeOverrideScanner.FindStylingOverrides(tree.Root);
            AssertThat(overrides).IsEmpty();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchHudAndOverlaysCarryNoCodeSetStyling()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController hud = nav.Hud!;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);

            match.AddGoods(side.Side, ShippedGoods.Wood, 500);
            match.AddGoods(side.Side, ShippedGoods.Ore, 500);
            Building factory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(factory);
            input.Selection.SelectSingleBuilding(factory);
            hud.SelectionView!.Refresh(input.Selection, side, match);
            hud.SelectionView.FactoryPanel!.QueueButton(RobotIds.CombatRobot).Button.InvokeClick();
            hud.SelectionView.Refresh(input.Selection, side, match);

            Robot worker = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f));
            input.Selection.SelectSingleRobot(worker);
            hud.SelectionView.Refresh(input.Selection, side, match);

            MatchFlowController flow = nav.MatchFlow!;
            flow.ToggleDebugMenu();
            flow.HandleEscapePressed();
            flow.HandleEscapePressed();
            flow.PauseRestartButton!.InvokeClick();

            var tree = (SceneTree)Engine.GetMainLoop();
            List<string> overrides = ThemeOverrideScanner.FindStylingOverrides(tree.Root);
            AssertThat(overrides).IsEmpty();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
