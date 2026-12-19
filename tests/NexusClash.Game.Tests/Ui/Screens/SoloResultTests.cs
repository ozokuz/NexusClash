using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The Solo result screen offers Restart (same Match settings), Back to Match setup (title scene
/// with Match setup open on the last settings) and Quit to title; the pause menu's Restart also
/// keeps the current Match settings.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SoloResultTests
{
    private const string TestSettingsPath = "user://test_settings_solo_result_95.cfg";

    private static readonly MatchSettings _played = new(
        StartingResourcesLevel.Plentiful,
        DepositYieldLevel.Rich);

    private Node3D? _host;
    private IDisposable? _isolatedSettings;
    private readonly List<string> _loads = new();

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
        _loads.Clear();
    }

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        SceneRoutes.ResetMatchSettingsForTesting();

        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    /// <summary>Starts a Solo match built with <paramref name="settings"/>, as Match setup's Start would.</summary>
    private NavSceneRoot StartMatch(MatchSettings settings)
    {
        SceneRoutes.UseMatchSettings(settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        SceneRoutes.SetLoaderForTesting(_loads.Add);
        return nav;
    }

    /// <summary>Follows a captured scene load: frees the current scene and builds the next with the routed settings.</summary>
    private void FreeCurrentScene()
    {
        _host?.Free();
        _host = null;
    }

    private static int StartingWood(NavSceneRoot nav) =>
        nav.Arena!.MatchController.GetStockpile(SideId.Cyan).Get(GoodType.Wood);

    [TestCase]
    public void VictoryAndDefeatShowRestartBackToMatchSetupAndQuitToTitle()
    {
        NavSceneRoot nav = StartMatch(_played);
        MatchFlowController flow = nav.MatchFlow!;

        nav.Arena!.MatchController.OrangeHq!.TakeDamage(nav.Arena.MatchController.OrangeHq.CurrentHp);
        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);

        foreach ((UiButton? button, string text) in new (UiButton?, string)[]
        {
            (flow.VictoryRestartButton, "Restart"),
            (flow.VictoryBackToMatchSetupButton, "Back to Match setup"),
            (flow.VictoryQuitToTitleButton, "Quit to title"),
            (flow.DefeatRestartButton, "Restart"),
            (flow.DefeatBackToMatchSetupButton, "Back to Match setup"),
            (flow.DefeatQuitToTitleButton, "Quit to title"),
        })
        {
            AssertThat(button!.Visible).IsTrue();
            AssertThat(button.Text).IsEqual(text);
        }
    }

    [TestCase]
    public void ResultRestartReplaysTheMatchWithTheSameSettings()
    {
        NavSceneRoot nav = StartMatch(_played);
        AssertThat(StartingWood(nav)).IsEqual(80);
        MatchFlowController flow = nav.MatchFlow!;

        flow.PauseMatch();
        flow.PauseSurrenderButton!.InvokeClick();
        flow.ConfirmActionButton!.InvokeClick();
        AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);

        flow.DefeatRestartButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(new[] { SceneRoutes.MatchSceneName });
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(_played);

        FreeCurrentScene();
        NavSceneRoot replay = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        AssertThat(StartingWood(replay)).IsEqual(80);
    }

    [TestCase]
    public void PauseRestartReplaysTheMatchWithTheSameSettings()
    {
        NavSceneRoot nav = StartMatch(_played);
        MatchFlowController flow = nav.MatchFlow!;

        flow.PauseMatch();
        flow.PauseRestartButton!.InvokeClick();
        flow.ConfirmActionButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(new[] { SceneRoutes.MatchSceneName });
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(_played);

        FreeCurrentScene();
        NavSceneRoot replay = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        AssertThat(StartingWood(replay)).IsEqual(80);
    }

    [TestCase]
    public void BackToMatchSetupOpensTitleWithMatchSetupOnTheLastSettings()
    {
        NavSceneRoot nav = StartMatch(_played);
        MatchFlowController flow = nav.MatchFlow!;
        nav.Arena!.MatchController.OrangeHq!.TakeDamage(nav.Arena.MatchController.OrangeHq.CurrentHp);

        flow.VictoryBackToMatchSetupButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(new[] { SceneRoutes.TitleSceneName });

        FreeCurrentScene();
        TitleSceneRoot title = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        MatchSetupPanel setup = title.TitleController.MatchSetup;
        AssertThat(title.TitleController.IsMatchSetupOpen).IsTrue();
        // Match setup names the presets the settings match.
        AssertThat(setup.Settings with { MapSeed = _played.MapSeed })
            .IsEqual(_played with { MapPresetName = "Standard", MatchPresetName = PresetLibrary.CustomName });
        AssertThat(setup.StartingResourcesRow.SelectedIndex).IsEqual((int)StartingResourcesLevel.Plentiful);
        AssertThat(setup.DepositYieldRow.SelectedIndex).IsEqual((int)DepositYieldLevel.Rich);

        // Cancel returns to the title menu, and a later title load opens on the menu again.
        setup.CancelButton.InvokeClick();
        AssertThat(title.TitleController.IsMatchSetupOpen).IsFalse();
        FreeCurrentScene();
        TitleSceneRoot again = UiTestHelper.CreateTitleScene(out Node3D createdAgain);
        _host = createdAgain;
        AssertThat(again.TitleController.IsMatchSetupOpen).IsFalse();
    }

    [TestCase]
    public void QuitToTitleFromResultOpensTheTitleMenu()
    {
        NavSceneRoot nav = StartMatch(_played);
        MatchFlowController flow = nav.MatchFlow!;
        nav.Arena!.MatchController.OrangeHq!.TakeDamage(nav.Arena.MatchController.OrangeHq.CurrentHp);

        flow.VictoryQuitToTitleButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(new[] { SceneRoutes.TitleSceneName });

        FreeCurrentScene();
        TitleSceneRoot title = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        AssertThat(title.TitleController.IsMatchSetupOpen).IsFalse();
    }
}
