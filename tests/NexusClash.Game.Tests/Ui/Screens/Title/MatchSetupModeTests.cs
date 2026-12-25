using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>The Match mode row of Match setup lists the modes that are offered, and says what the only one is.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupModeTests
{
    private static readonly DefinitionId _longCombined = new("long_combined");

    private Node3D? _host;
    private IDisposable? _isolatedSettings;

    [BeforeTest]
    public void SetUp() => _isolatedSettings = UiTestHelper.UseIsolatedSettings("user://test_settings_match_setup_mode_137.cfg");

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        LanSession.From(null)?.ShutdownSession(silent: true);
        CloseTitle();
        _isolatedSettings?.Dispose();
    }

    private void CloseTitle()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
    }

    private MatchSetupPanel OpenMatchSetup()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        scene.TitleController.CreateMatchButton.InvokeClick();
        return scene.TitleController.MatchSetup;
    }

    [TestCase]
    public void TheOnlyOfferedModeShowsDisabledWithItsDescription()
    {
        MatchSetupPanel setup = OpenMatchSetup();

        AssertThat(setup.ModeRow.IsVisibleInTree()).IsTrue();
        AssertThat(setup.ModeRow.Dropdown.Disabled).IsTrue();
        AssertThat(setup.ModeRow.Dropdown.ItemCount).IsEqual(1);
        AssertThat(setup.ModeRow.SelectedText).IsEqual("Short Combat");
        AssertThat(setup.ModeRow.Dropdown.GetChildren().OfType<UiTooltipTrigger>().Single().GetContent()!.Body)
            .IsEqual(MatchConfig.FindMode(MatchSettings.ShortCombat)!.Description);
    }

    [TestCase]
    public void AModeThatIsNotOfferedIsLeftWhenMatchSetupOpensAgain()
    {
        MatchSetupPanel setup = OpenMatchSetup();

        setup.Open(MatchSettings.Default with { Mode = _longCombined });

        AssertThat(setup.Settings.Mode).IsEqual(MatchSettings.ShortCombat);
    }

    [TestCase]
    public void TheMapControlsAndThePreviewFollowThePickedModeAndGoBackToThePreset()
    {
        using OfferedModes all = new();
        DefinitionId clay = new("clay");
        MatchSetupPanel setup = OpenMatchSetup();
        MapSettings usual = setup.Settings.Map;

        setup.ModeRow.Pick(2);
        setup.Preview.WaitForMap();

        AssertThat(setup.Preview.Map!.Clusters.Count(cluster => cluster.Good == clay)).IsEqual(setup.Settings.Map.ClustersOf(clay));
        AssertThat(setup.MapControls.ClustersRow(clay).IsVisibleInTree()).IsTrue();

        setup.EnvironmentRow.Pick(1);
        setup.Preview.WaitForMap();
        AssertThat(setup.Preview.Map!.Clusters.Any(cluster => cluster.Good == clay)).IsFalse();
        AssertThat(setup.Preview.Map.Clusters.Select(cluster => cluster.Good)).Contains(new DefinitionId("salt"));

        setup.EnvironmentRow.Pick(0);
        setup.ModeRow.Pick(0);
        AssertThat(setup.Settings.Map).IsEqual(usual);
    }

    [TestCase]
    public void TheHostPicksTheCharacterOfABotWhereBotsHaveOneAndFindsItNextTime()
    {
        using OfferedModes all = new();
        DefinitionId shortEconomy = new("short_economy");
        DefinitionId shark = new("shark");
        MatchSetupPanel setup = OpenMatchSetup();
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot");

        setup.ModeRow.Pick(MatchConfig.OfferedModes.ToList().FindIndex(mode => mode.Id == shortEconomy.Value));
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot: random");
        setup.ChooseBot(SideId.Orange, shark);
        AssertThat(setup.SeatLabel(SideId.Orange).Text).IsEqual("Bot: Shark");
        AssertThat(setup.Settings.CharacterOf(SideId.Orange)).IsEqual(shark);

        CloseTitle();
        GameSettings.From(null)!.Reload();
        setup = OpenMatchSetup();
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot: Shark");
        setup.ModeRow.Pick(0);
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot");
    }

    [TestCase]
    public void TheHostPicksAnOfferedModeStartsItAndFindsItNextTime()
    {
        using OfferedModes all = new();
        MatchSetupPanel setup = OpenMatchSetup();

        setup.ModeRow.Pick(2);
        AssertThat(setup.Settings.Mode).IsEqual(_longCombined);
        SceneRoutes.SceneChanger = _ => { };
        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        AssertThat(SceneRoutes.CurrentMatchSettings.Mode).IsEqual(_longCombined);

        CloseTitle();
        GameSettings.From(null)!.Reload();
        AssertThat(OpenMatchSetup().ModeRow.SelectedText).IsEqual("Long Combined");
    }
}
