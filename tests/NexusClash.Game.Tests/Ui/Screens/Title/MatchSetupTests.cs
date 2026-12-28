using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// Create Match opens Match setup over the title arena: a Solo match against the Bot
/// with five Match settings that persist between sessions, Start and Cancel.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupTests
{
    private const string TestSettingsPath = "user://test_settings_match_setup_92.cfg";

    private Node3D? _host;
    private IDisposable? _isolatedSettings;

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
    }

    [AfterTest]
    public void TearDown()
    {
        TestSceneRoutes.Reset();
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;

        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private TitleScreenController OpenTitle()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        return scene.TitleController;
    }

    private static string[] ItemNames(MatchDropdownRow row) =>
        Enumerable.Range(0, row.Dropdown.ItemCount).Select(i => row.Dropdown.GetItemText(i)).ToArray();

    private static string TooltipBodyFor(MatchDropdownRow row, int index)
    {
        row.Select(index);
        return TooltipBody(row.Dropdown);
    }

    private static string TooltipBody(Control control)
    {
        UiTooltipTrigger? trigger = control.GetChildren().OfType<UiTooltipTrigger>().FirstOrDefault();
        return trigger?.GetContent()?.Body ?? string.Empty;
    }

    [TestCase]
    public void CreateMatchOpensSoloMatchSetupWithPlayersAndMiddleDefaults()
    {
        TitleScreenController title = OpenTitle();
        AssertThat(title.CreateMatchButton.Text).IsEqual("Create Match");

        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;

        AssertThat(setup.IsOpen).IsTrue();
        AssertThat(title.GetTitleActionButtons().All(b => !b.Interactable)).IsTrue();

        AssertThat(setup.CyanSeatLabel.Text).IsEqual("Host (you)");
        AssertThat(setup.CyanSeatLabel.ThemeTypeVariation.ToString()).IsEqual(UiTextStyle.Heading2Player.Variation);
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Bot");
        AssertThat(setup.OrangeSeatLabel.ThemeTypeVariation.ToString()).IsEqual(UiTextStyle.Heading2Enemy.Variation);
        AssertThat(setup.OpponentStatusChip.Visible).IsFalse();
        AssertThat(title.Card.Visible).IsFalse();

        // The default settings use the Standard Map preset; no Match preset is built in.
        AssertThat(setup.Settings with { MapSeed = 0 })
            .IsEqual(MatchSettings.Default with { MapPresetName = "Standard", MatchPresetName = PresetLibrary.CustomName });
        AssertThat(setup.FormatRow.SelectedText).IsEqual("1v1");
        AssertThat(setup.SeatRow(SideId.Cyan).SelectedText).IsEqual("Host");
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot");
        AssertThat(setup.StartingResourcesRow.SelectedIndex).IsEqual(1);
        AssertThat(setup.DepositYieldRow.SelectedIndex).IsEqual(1);
    }

    [TestCase]
    public void OptionsShowLevelNamesAndExactEffectTooltips()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;

        // Every Match setting is a dropdown or a slider, Format and Seats included (story 24).
        AssertThat(ItemNames(setup.FormatRow).SequenceEqual(new[] { "1v1", "2v2", "FFA (3)", "FFA (4)" })).IsTrue();
        AssertThat(ItemNames(setup.SeatRow(SideId.Cyan)).SequenceEqual(new[] { "Host", "Bot", "Guest" })).IsTrue();
        AssertThat(ItemNames(setup.SeatRow(SideId.Orange)).SequenceEqual(new[] { "Bot", "Guest", "Host" })).IsTrue();
        AssertThat(setup.SeatRow(SideId.Orange).Dropdown.Disabled).IsFalse();

        AssertThat(ItemNames(setup.StartingResourcesRow).SequenceEqual(new[] { "Meager", "Standard", "Plentiful" })).IsTrue();
        AssertThat(ItemNames(setup.DepositYieldRow).SequenceEqual(new[] { "Poor", "Standard", "Rich" })).IsTrue();

        string meager = TooltipBodyFor(setup.StartingResourcesRow, 0);
        AssertThat(meager).Contains("×0.5");
        AssertThat(meager).Contains("rounded down");
        AssertThat(meager).Contains("20 Wood");
        AssertThat(meager).Contains("4 Workers");
        AssertThat(TooltipBodyFor(setup.StartingResourcesRow, 2)).Contains("80 Wood");

        AssertThat(TooltipBodyFor(setup.DepositYieldRow, 0)).Contains("60% of normal");
        AssertThat(TooltipBodyFor(setup.DepositYieldRow, 2)).Contains("150% of normal");
        AssertThat(TooltipBodyFor(setup.SeatRow(SideId.Orange), 0)).Contains("The Bot plays Orange");
        AssertThat(TooltipBodyFor(setup.SeatRow(SideId.Orange), 0)).NotContains("AI");
        AssertThat(TooltipBodyFor(setup.SeatRow(SideId.Orange), 1)).Contains("Guest");
    }

    [TestCase]
    public void ChosenSettingsSurviveRestartAndStartLoadsTheMatchWithThem()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;

        setup.StartingResourcesRow.Pick(2);
        setup.DepositYieldRow.Pick(0);

        MatchSettings chosen = new(
            StartingResourcesLevel.Plentiful,
            DepositYieldLevel.Poor)
        {
            MapPresetName = "Standard",
            MatchPresetName = PresetLibrary.CustomName
        };
        AssertThat(setup.Settings with { MapSeed = 0 }).IsEqual(chosen);

        // "Restart the game": reload settings from disk and open a fresh title scene.
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        GameSettings.From(null)!.Reload();
        title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        setup = title.MatchSetup;
        AssertThat(setup.Settings with { MapSeed = 0 }).IsEqual(chosen);
        AssertThat(setup.StartingResourcesRow.SelectedIndex).IsEqual(2);

        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(setup.Settings);
    }

    [TestCase]
    public void AGuestInTheOrangeSeatHostsOverLanAndABotThereStartsSolo()
    {
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.LanPort = port;
        LanSession session = LanSession.From(setup)!;

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        AssertThat(setup.IsLan).IsTrue();
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Guest");
        // The Guest's Seat stays empty until a Guest connects, so the match can't start yet.
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(session.Phase).IsEqual(LanSessionPhase.HostingWaiting);
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Open");

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Bot);
        AssertThat(setup.IsLan).IsFalse();
        AssertThat(setup.SeatRow(SideId.Orange).SelectedText).IsEqual("Bot");
        AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Bot");

        setup.Preview.WaitForMap();
        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.StartButton.InvokeClick();
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings!.Seats).IsEqual(MatchSeats.HostVsBot);
    }

    [TestCase]
    public void WithABotInEverySeatTheHostSpectatesABotVsBotStart()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;

        setup.ChooseSeat(SideId.Cyan, SeatOccupant.Bot);
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.BotVsBot);
        AssertThat(setup.CyanSeatLabel.Text).IsEqual("Bot");
        AssertThat(setup.OrangeSeatLabel.Text).IsEqual("Bot");

        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.StartButton.InvokeClick();
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings.Seats).IsEqual(MatchSeats.BotVsBot);
        AssertThat(SceneRoutes.CurrentMatchSettings.Seats.HasGuest).IsFalse();
    }

    [TestCase]
    public void TheHostCanSpectateAGuestsMatchAndPickingHostElsewhereMovesTheHost()
    {
        using OpenCountry country = new();
        ushort port = LanTestHelper.FreePort();
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        setup.LanPort = port;

        setup.ChooseSeat(SideId.Cyan, SeatOccupant.Bot);
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
        setup.Preview.WaitForMap();
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Guest));
        AssertThat(setup.MapStatusLabel.Visible).IsFalse();

        setup.ChooseSeat(SideId.Orange, SeatOccupant.Host);
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Host));
        setup.ChooseSeat(SideId.Cyan, SeatOccupant.Host);
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.HostVsBot);
        AssertThat(setup.StartButton.Interactable).IsTrue();
    }

    [TestCase]
    public void EveryVisitToMatchSetupDrawsAFreshMapSeedThatStartUses()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        int firstSeed = title.MatchSetup.Settings.MapSeed;
        title.MatchSetup.CancelButton.InvokeClick();

        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;
        AssertThat(setup.Settings.MapSeed).IsNotEqual(firstSeed);

        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings.MapSeed).IsEqual(setup.Settings.MapSeed);
    }

    [TestCase]
    public void CancelReturnsToTitleMenuWithoutConfirmation()
    {
        TitleScreenController title = OpenTitle();
        title.CreateMatchButton.InvokeClick();
        MatchSetupPanel setup = title.MatchSetup;

        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.CancelButton.InvokeClick();

        AssertThat(setup.IsOpen).IsFalse();
        AssertThat(loaded).IsNull();
        AssertThat(title.GetTitleActionButtons().All(b => b.Interactable)).IsTrue();
    }
}
