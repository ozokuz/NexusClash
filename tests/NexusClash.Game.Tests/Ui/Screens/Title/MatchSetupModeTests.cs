using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Net;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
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
        using OfferedModes onlyOne = new(MatchSettings.ShortCombat);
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
    public void TheHostPutsModifiersOnTheWorldAndTheMatchHasThem()
    {
        using OfferedModes all = new();
        MatchSetupPanel setup = OpenMatchSetup();
        setup.ModeRow.Pick(MatchConfig.OfferedModes.ToList().FindIndex(mode => mode.Id == "long_combined"));
        setup.EnvironmentRow.Pick(MatchConfig.AvailableEnvironments.ToList().FindIndex(world => world.Id == "forest_world"));
        AssertThat(setup.SecondModifierRow.Visible).IsFalse();
        PickModifier(setup.ModifierRow, "Storm: Mineral Planet");
        PickModifier(setup.SecondModifierRow, "No Man's World");

        CloseTitle();
        GameSettings.From(null)!.Reload();
        setup = OpenMatchSetup();
        AssertThat(setup.ModifierRow.SelectedText).IsEqual("Storm: Mineral Planet");
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        setup.Settings.ApplyTo(config, rules);
        MatchDefinitions played = config.BuildMatchDefinitions();
        EnvironmentRecord world = played.EnvironmentOrDefault(config.Environment).PlayedIn(config.PlayedMode);
        AssertThat(world.Storm!.Hazards.Select(hazard => hazard.Id.Value)).ContainsExactly("flare", "dust");
        AssertThat(config.PlayedEnvironment.Storm!.ToRecord()).IsEqual(world.Storm);
        AssertThat(played.ModeOrDefault(config.Mode).Events!.Peoples).IsNull();

        // In a mode without Weather and neighbours neither would do anything.
        setup.ModeRow.Pick(0);
        AssertThat(setup.Settings.PlayedModifiers.Count).IsEqual(0);
    }

    private static void PickModifier(MatchDropdownRow row, string name)
    {
        string[] names = [.. Enumerable.Range(0, row.Dropdown.ItemCount).Select(index => row.Dropdown.GetItemText(index))];
        AssertThat(names).Contains(name);
        row.Pick(Array.IndexOf(names, name));
    }

    [TestCase]
    public void AModeShowsOnlyTheSettingsThatMeanSomethingInItAndTheMatchFollowsThem()
    {
        DefinitionId shortEconomy = new("short_economy");
        MatchSetupPanel setup = OpenMatchSetup();
        AssertThat(setup.StartingResourcesRow.Visible).IsTrue();
        AssertThat(setup.EconomyRows.Visible).IsFalse();
        setup.StartingResourcesRow.Pick((int)StartingResourcesLevel.Plentiful);

        setup.ModeRow.Pick(MatchConfig.OfferedModes.ToList().FindIndex(mode => mode.Id == shortEconomy.Value));
        AssertThat(setup.StartingResourcesRow.Visible).IsFalse();
        AssertThat(setup.EconomyRows.LengthRow.SelectedText).Contains("standard");
        setup.EconomyRows.LengthRow.Pick(0);
        setup.EconomyRows.CreditsRow.Pick(0);
        setup.EconomyRows.ClaimsRow.Toggle.InvokeClick();
        setup.EconomyRows.TradersRow.Toggle.InvokeClick();
        setup.EconomyRows.SchemesRow.Toggle.InvokeClick();
        setup.EconomyRows.PatentsRow.Toggle.InvokeClick();
        setup.EconomyRows.ShocksRow.Toggle.InvokeClick();
        AssertThat(setup.GladesRow.Visible).IsTrue();
        setup.GladeDangersRow.Pick((int)GladeDangers.OnlyQuiet);
        setup.GladesRow.Pick(0);
        setup.EconomyRows.EventsRow.Button.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(setup.IsConfirmOpen).IsTrue();
        AssertThat(setup.MapEventsDialog.Deck.Select(card => card.NameLabel.Text)).Contains("The Long Barge");
        setup.MapEventsDialog.KindButtons[1].InvokeClick();
        AssertThat(setup.MapEventsDialog.Deck.Select(card => card.NameLabel.Text)).NotContains("The Long Barge").IsNotEmpty();
        setup.MapEventsDialog.PaceRow.Pick(1);
        setup.MapEventsDialog.PrizesRow.Pick(2);
        setup.MapEventsDialog.WarningRow.Pick(1);
        setup.DismissConfirm();
        AssertThat(setup.MapEventsDialog.IsOpen).IsFalse();
        EconomyRecord usual = MatchConfig.FindMode(shortEconomy)!.ToRecord().Economy!;

        CloseTitle();
        GameSettings.From(null)!.Reload();
        MatchSettings saved = OpenMatchSetup().Settings;
        using PacketWriter writer = new();
        LanMessages.WriteMatchSettings(writer, saved);
        using PacketReader reader = new(writer.ToArray());
        MatchSettings received = LanMessages.ReadMatchSettings(reader);
        AssertThat(received).IsEqual(saved);

        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        received.ApplyTo(config, rules);
        MatchModeRecord mode = config.BuildMatchDefinitions().ModeOrDefault(shortEconomy);
        AssertThat(mode.Events!.Times).IsEqual(mode.Events.RareTimes);
        AssertThat(mode.Events.IsCallOnly).IsTrue();
        AssertThat(MatchConfig.FindMode(shortEconomy)!.ToRecord().Glades).IsNotNull();
        AssertThat(mode.Glades).IsNull();
        AssertThat(received.Economy.Events.Prizes).IsEqual(EventPrizes.Large);
        EconomyRecord played = mode.Economy!;
        AssertThat(played.Buyouts!.ClosingBellSeconds).IsLess(usual.Buyouts!.ClosingBellSeconds);
        AssertThat(played.OpeningCredits).IsLess(usual.OpeningCredits);
        AssertThat(played.Land).IsNull();
        AssertThat(played.Traders).IsNull();
        AssertThat(played.Schemes).IsNull();
        AssertThat(played.Patents).IsNull();
        AssertThat(played.Shocks).IsNull();
        AssertThat(config.StartingResourcesMultiplier).IsEqual(1f);
        AssertThat((received with { Mode = MatchSettings.ShortCombat }).PlayedEconomy).IsEqual(new EconomySettings());
        AssertThat((received with { Mode = _longCombined }).PlayedEconomy).IsEqual(new EconomySettings { Events = received.Economy.Events });
    }

    [TestCase]
    public void ASoloMatchOfShortEconomyGoesToItsClosingBellAndBackToMatchSetup()
    {
        GameSettings.From(null)!.SetMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")) with
        {
            Economy = new EconomySettings { LengthSeconds = 20 },
        });
        SceneRoutes.SceneChanger = _ => { };
        MatchSetupPanel setup = OpenMatchSetup();
        MatchSettings chosen = setup.Settings;
        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        CloseTitle();

        SceneRoutes.UseMatchSettings(chosen);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        SceneRoutes.SceneChanger = _ => { };
        nav.MatchController.RunTicks((20 * TickRate.TicksPerSecond) - 1);
        AssertThat(nav.MatchController.HasMatchEnded).IsFalse();
        nav.MatchController.RunTicks(1);
        AssertThat(nav.MatchFlow!.CurrentScreen is MatchFlowScreen.Victory or MatchFlowScreen.Defeat).IsTrue();
        AssertThat(nav.Audio!.GetPlayCount(AudioCue.Bell)).IsGreater(0);
        nav.MatchFlow.VictoryBackToMatchSetupButton!.InvokeClick();
        AssertThat(SceneRoutes.TakeOpenMatchSetupRequest()).IsTrue();
        CloseTitle();

        setup = OpenMatchSetup();
        AssertThat(setup.Settings.Mode).IsEqual(chosen.Mode);
        AssertThat(setup.Settings.Economy).IsEqual(chosen.Economy);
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
