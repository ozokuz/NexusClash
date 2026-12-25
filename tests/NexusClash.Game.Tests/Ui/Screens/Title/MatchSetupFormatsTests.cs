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
/// The Format row of Match setup offers 1v1, 2v2, FFA with three Sides and FFA with four. Each
/// Format has one Seat per Side, shown in the player list and the Seat rows; offline the Seats
/// after Orange are Bots.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupFormatsTests
{
    private const string TestSettingsPath = "user://test_settings_match_setup_formats_122.cfg";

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
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        LanSession.From(null)?.ShutdownSession(silent: true);
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;

        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private MatchSetupPanel OpenMatchSetup()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        scene.TitleController.CreateMatchButton.InvokeClick();
        return scene.TitleController.MatchSetup;
    }

    private static string[] ItemNames(MatchDropdownRow row) =>
        Enumerable.Range(0, row.Dropdown.ItemCount).Select(i => row.Dropdown.GetItemText(i)).ToArray();

    [TestCase]
    public void TheFormatRowOffersOneVsOneTwoVsTwoAndBothFreeForAlls()
    {
        MatchSetupPanel setup = OpenMatchSetup();

        AssertThat(ItemNames(setup.FormatRow)).ContainsExactly("1v1", "2v2", "FFA (3)", "FFA (4)");
        AssertThat(setup.SeatRow(SideId.Lime).Visible).IsFalse();
        AssertThat(setup.SeatRow(SideId.Magenta).Visible).IsFalse();
        AssertThat(setup.SeatLabel(SideId.Lime).IsVisibleInTree()).IsFalse();
    }

    [TestCase]
    public void ChoosingTwoVsTwoGivesFourSeatsWithBotsBesideTheHostAndStartsThatMatch()
    {
        MatchSetupPanel setup = OpenMatchSetup();

        setup.ChooseFormat(MatchFormat.TwoVsTwo);

        AssertThat(setup.Settings.Format).IsEqual(MatchFormat.TwoVsTwo);
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.DefaultFor(MatchFormat.TwoVsTwo));
        foreach (SideId side in new[] { SideId.Lime, SideId.Magenta })
        {
            AssertThat(setup.SeatRow(side).Visible).IsTrue();
            AssertThat(setup.SeatRow(side).SelectedText).IsEqual("Bot");
            AssertThat(setup.SeatLabel(side).IsVisibleInTree()).IsTrue();
            AssertThat(setup.SeatLabel(side).Text).IsEqual("Bot");
        }

        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.StartButton.InvokeClick();
        AssertThat(loaded).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings.Format).IsEqual(MatchFormat.TwoVsTwo);
        AssertThat(SceneRoutes.CurrentMatchSettings.Seats.Count).IsEqual(4);
    }

    [TestCase]
    public void FreeForAllWithThreeSidesShowsThreeSeatsAndBackToOneVsOneShowsTwo()
    {
        MatchSetupPanel setup = OpenMatchSetup();

        setup.ChooseFormat(MatchFormat.FreeForAllThree);
        AssertThat(setup.Settings.Seats.Count).IsEqual(3);
        AssertThat(setup.SeatRow(SideId.Lime).Visible).IsTrue();
        AssertThat(setup.SeatRow(SideId.Magenta).Visible).IsFalse();

        setup.ChooseFormat(MatchFormat.OneVsOne);
        AssertThat(setup.Settings.Seats).IsEqual(MatchSeats.HostVsBot);
        AssertThat(setup.SeatRow(SideId.Lime).Visible).IsFalse();
    }

    [TestCase]
    public void AGuestSeatInTwoVsTwoStartsHosting()
    {
        ushort port = LanTestHelper.FreePort();
        MatchSetupPanel setup = OpenMatchSetup();

        setup.LanPort = port;
        setup.ChooseFormat(MatchFormat.TwoVsTwo);
        setup.ChooseSeat(SideId.Lime, SeatOccupant.Guest);

        AssertThat(setup.Settings.Seats[SideId.Lime]).IsEqual(SeatOccupant.Guest);
        AssertThat(setup.IsLan).IsTrue();
        AssertThat(LanSession.From(setup)!.IsLanHost).IsTrue();
    }

    [TestCase]
    public void MapPresetsTooSmallForFourHqsAreDisabledForTwoVsTwoAndFourSideFreeForAllWithTheReason()
    {
        GameSettings settings = GameSettings.From(null)!;
        settings.SetPresets(settings.Presets.SaveMap("Tiny", MatchSettings.Default.Map with { Width = 80, Depth = 80 }));
        MatchSetupPanel setup = OpenMatchSetup();
        const string reason = "Too small for four HQs: a Square Map needs Width and Depth of at least 96 m.";

        AssertThat(setup.MapPresetRow.DisabledReason("Tiny")).IsEqual(string.Empty);
        setup.ChooseFormat(MatchFormat.FreeForAllThree);
        AssertThat(setup.MapPresetRow.DisabledReason("Tiny")).IsEqual(string.Empty);

        foreach (MatchFormat format in new[] { MatchFormat.TwoVsTwo, MatchFormat.FreeForAllFour })
        {
            setup.ChooseFormat(format);
            AssertThat(setup.MapPresetRow.DisabledReason("Tiny")).IsEqual(reason);
            AssertThat(setup.MapPresetRow.DisabledReason("Standard")).IsEqual(string.Empty);
            setup.MapPresetRow.Pick("Tiny");
            AssertThat(setup.Settings.MapPresetName).IsEqual("Standard");
        }

        setup.ChooseFormat(MatchFormat.OneVsOne);
        setup.MapPresetRow.Pick("Tiny");
        AssertThat(setup.Settings.MapPresetName).IsEqual("Tiny");

        // Settings chosen before the Format stay as they are: Match setup says why and Start stays off.
        setup.ChooseFormat(MatchFormat.TwoVsTwo);
        setup.Preview.WaitForMap();
        AssertThat(setup.Settings.MapPresetName).IsEqual("Tiny");
        AssertThat(setup.MapStatusLabel.Visible).IsTrue();
        AssertThat(setup.MapStatusLabel.Text).Contains(reason);
        AssertThat(setup.StartButton.Interactable).IsFalse();
    }
}
