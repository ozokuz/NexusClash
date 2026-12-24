using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// Map presets and Match presets in Match setup (#109): picking, "Custom (unsaved)", Save as…,
/// Rename… and Delete with its warning, the Map preset asked for before a Match preset, and the
/// Guest's read-only preset names.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupPresetsTests
{
    private const string TestSettingsPath = "user://test_settings_match_setup_presets_109.cfg";
    private const int TimeoutMs = 4000;

    private static readonly MapSettings _islandMap = TestMapSettings.Standard(MapShape.Round, 112, 112) with { Clusters = TestMapSettings.Clusters(wood: 10) };

    private Node3D? _host;
    private TitleScreenController? _title;
    private IDisposable? _isolatedSettings;
    private LanSession? _standIn;
    private Node3D? _standInRoot;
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
        LanTestHelper.FreeStandInSession(_standIn, _standInRoot);
        _standIn = null;
        _standInRoot = null;
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private static GameSettings Settings => GameSettings.From(null)!;

    private MatchSetupPanel OpenSetup()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        _title = scene.TitleController;
        SceneRoutes.SceneChanger = _loads.Add;
        _title.CreateMatchButton.InvokeClick();
        return _title.MatchSetup;
    }

    private static void EnterName(MatchSetupPanel setup, string name)
    {
        AssertThat(setup.IsNameDialogOpen).IsTrue();
        setup.NameDialog.NameEdit.Text = name;
        setup.NameDialog.SubmitButton.InvokeClick();
    }

    private static void SaveIslandAndRush()
    {
        Settings.SetPresets(Settings.Presets
            .SaveMap("Island", _islandMap)
            .SaveMatch("Rush", new MatchSettings(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich)
            {
                MapPresetName = "Island"
            }));
    }

    [TestCase]
    public void PickingAMapPresetAppliesItAndChangingAnySettingShowsCustomUnsaved()
    {
        MatchSetupPanel setup = OpenSetup();
        AssertThat(setup.MapPresetRow.ItemNames.ToArray()).IsEqual(new[] { "Standard", "Open field", "Highlands", "Maze" });
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Standard");
        // No Match preset is built in, so the Match preset row starts on Custom (unsaved) alone.
        AssertThat(setup.MatchPresetRow.ItemNames.ToArray()).IsEqual(new[] { PresetLibrary.CustomName });
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.MatchPresetRow.RenameButton.Interactable).IsFalse();
        AssertThat(setup.MatchPresetRow.DeleteButton.Interactable).IsFalse();
        AssertThat(setup.MapPresetRow.RenameButton.Interactable).IsFalse();
        AssertThat(setup.MapPresetRow.DeleteButton.Interactable).IsFalse();

        setup.MapPresetRow.Pick("Highlands");
        MapSettings highlands = PresetLibrary.BuiltIn.FindMap("Highlands")!.Map;
        AssertThat(setup.Settings.Map).IsEqual(highlands);
        AssertThat(setup.Settings.MapPresetName).IsEqual("Highlands");
        AssertThat(setup.MapControls.ElevationLevelsRow.SelectedIndex).IsEqual(highlands.ElevationLevels);
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.Settings.MatchPresetName).IsEqual(PresetLibrary.CustomName);

        setup.MapControls.WidthRow.Slider.Value = highlands.Width + 16;
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.Settings.MapPresetName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.MapPresetRow.ItemNames.Last()).IsEqual(PresetLibrary.CustomName);

        setup.MapPresetRow.Pick("Standard");
        AssertThat(setup.Settings.Map).IsEqual(MatchSettings.Default.Map);
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Standard");
        setup.DepositYieldRow.Pick((int)DepositYieldLevel.Rich);
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Standard");
    }

    [TestCase]
    public void SaveAsMakesACustomCopyThatIsKeptAfterARestart()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.MapPresetRow.Pick("Maze");
        setup.MapPresetRow.SaveAsButton.InvokeClick();

        // A built-in's name, or nothing at all, can't be used.
        EnterName(setup, "Maze");
        AssertThat(setup.IsNameDialogOpen).IsTrue();
        AssertThat(setup.NameDialog.ProblemLabel.Visible).IsTrue();
        EnterName(setup, "   ");
        AssertThat(setup.IsNameDialogOpen).IsTrue();

        EnterName(setup, "My maze");
        AssertThat(setup.IsNameDialogOpen).IsFalse();
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("My maze");
        AssertThat(setup.MapPresetRow.RenameButton.Interactable).IsTrue();
        AssertThat(setup.MapPresetRow.DeleteButton.Interactable).IsTrue();
        AssertThat(PresetLibrary.BuiltIn.FindMap("Maze")!.Map).IsEqual(setup.Settings.Map);

        Settings.Reload();
        setup.CancelButton.InvokeClick();
        _title!.CreateMatchButton.InvokeClick();
        AssertThat(setup.MapPresetRow.ItemNames.ToArray()).Contains("My maze");
        AssertThat(Settings.Presets.FindMap("My maze")!.Map).IsEqual(PresetLibrary.BuiltIn.FindMap("Maze")!.Map);
    }

    [TestCase]
    public void SavingAMatchPresetWithCustomMapSettingsFirstAsksForAMapPreset()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.MapControls.WidthRow.Slider.Value = 128;
        setup.StartingResourcesRow.Pick((int)StartingResourcesLevel.Plentiful);
        setup.HiddenMapRow.Toggle.InvokeClick();

        setup.MatchPresetRow.SaveAsButton.InvokeClick();
        AssertThat(setup.NameDialog.Heading.Text).Contains("Map preset");
        EnterName(setup, "Wide");
        AssertThat(setup.IsNameDialogOpen).IsTrue();
        AssertThat(setup.NameDialog.Heading.Text).Contains("Match preset");
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Wide");
        EnterName(setup, "Big hidden");

        AssertThat(setup.IsNameDialogOpen).IsFalse();
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual("Big hidden");
        MatchPreset saved = Settings.Presets.FindMatch("Big hidden")!;
        AssertThat(saved.MapPresetName).IsEqual("Wide");
        AssertThat(saved.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
        AssertThat(saved.HiddenMap).IsTrue();

        setup.HiddenMapRow.Toggle.InvokeClick();
        setup.MapPresetRow.Pick("Standard");
        AssertThat(setup.Settings.HiddenMap).IsFalse();
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        setup.MatchPresetRow.Pick("Big hidden");
        AssertThat(setup.Settings.Map.Width).IsEqual(128);
        AssertThat(setup.Settings.HiddenMap).IsTrue();
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Wide");

        // Cancelling the Map preset step saves nothing.
        setup.MapControls.WidthRow.Slider.Value = 144;
        setup.MatchPresetRow.SaveAsButton.InvokeClick();
        setup.NameDialog.CancelButton.InvokeClick();
        AssertThat(setup.IsNameDialogOpen).IsFalse();
        AssertThat(Settings.Presets.MapPresets.Count).IsEqual(5);
    }

    [TestCase]
    public void RenamingAMapPresetKeepsItSelectedAndUpdatesItsMatchPresets()
    {
        SaveIslandAndRush();
        MatchSetupPanel setup = OpenSetup();
        setup.MatchPresetRow.Pick("Rush");
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Island");

        setup.MapPresetRow.RenameButton.InvokeClick();
        AssertThat(setup.NameDialog.NameEdit.Text).IsEqual("Island");
        EnterName(setup, "Atoll");

        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Atoll");
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual("Rush");
        AssertThat(Settings.Presets.FindMatch("Rush")!.MapPresetName).IsEqual("Atoll");

        setup.MatchPresetRow.RenameButton.InvokeClick();
        EnterName(setup, "Blitz");
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual("Blitz");
        AssertThat(Settings.Presets.FindMatch("Rush")).IsNull();
    }

    [TestCase]
    public void DeletingAMapPresetThatMatchPresetsUseWarnsAndFallsThemBackToStandard()
    {
        SaveIslandAndRush();
        MatchSetupPanel setup = OpenSetup();
        setup.MapPresetRow.Pick("Island");

        setup.MapPresetRow.DeleteButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsTrue();
        AssertThat(setup.Confirm.Detail.Text).Contains("Rush");
        AssertThat(setup.Confirm.Detail.Text).Contains("Standard");
        setup.Confirm.CancelButton.InvokeClick();
        AssertThat(Settings.Presets.FindMap("Island")).IsNotNull();

        setup.MapPresetRow.DeleteButton.InvokeClick();
        setup.Confirm.ActionButton.InvokeClick();
        AssertThat(setup.IsConfirmOpen).IsFalse();
        AssertThat(Settings.Presets.FindMap("Island")).IsNull();
        AssertThat(Settings.Presets.FindMatch("Rush")!.MapPresetName).IsEqual("Standard");
        // The Map settings stay as they were, now unsaved.
        AssertThat(setup.Settings.Map).IsEqual(_islandMap);
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);

        setup.MatchPresetRow.Pick("Rush");
        AssertThat(setup.Settings.Map).IsEqual(MatchSettings.Default.Map);
        setup.MatchPresetRow.DeleteButton.InvokeClick();
        setup.Confirm.ActionButton.InvokeClick();
        AssertThat(Settings.Presets.FindMatch("Rush")).IsNull();
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
    }

    [TestCase]
    public void TheHostPublishesThePresetNamesShownInMatchSetup()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.MapPresetRow.Pick("Open field");
        AssertThat(setup.Settings.MapPresetName).IsEqual("Open field");
        AssertThat(setup.Settings.MatchPresetName).IsEqual(PresetLibrary.CustomName);

        setup.Preview.WaitForMap();
        setup.StartButton.InvokeClick();
        AssertThat(SceneRoutes.CurrentMatchSettings.MapPresetName).IsEqual("Open field");
        AssertThat(SceneRoutes.CurrentMatchSettings.MatchPresetName).IsEqual(PresetLibrary.CustomName);
    }

    [TestCase]
    public void TheGuestSeesOnlyTheHostsPresetNamesReadOnly()
    {
        SaveIslandAndRush();
        _standIn = LanTestHelper.CreateStandInSession(out Node3D created);
        _standInRoot = created;
        ushort port = LanTestHelper.HostOnFreePort(_standIn);
        MatchSettings hostChoice = new(StartingResourcesLevel.Meager, DepositYieldLevel.Standard)
        {
            Seats = MatchSeats.HostVsGuest,
            Map = PresetLibrary.BuiltIn.FindMap("Highlands")!.Map,
            MapPresetName = "Highlands",
            MatchPresetName = PresetLibrary.CustomName,
        };
        _standIn.UpdateMatchSettings(hostChoice);

        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D titleHost);
        _host = titleHost;
        _title = scene.TitleController;
        _title.JoinMatchButton.InvokeClick();
        _title.JoinMatch.AddressInput.Text = $"127.0.0.1:{port}";
        _title.JoinMatch.ConnectButton.InvokeClick();
        AssertThat(LanTestHelper.PumpUntil(() => _title.IsMatchSetupOpen, TimeoutMs, LanSession.From(null)!, _standIn)).IsTrue();

        MatchSetupPanel setup = _title.MatchSetup;
        AssertThat(setup.IsGuestView).IsTrue();
        // Only the Host's choice is listed, never the Guest's own presets.
        AssertThat(setup.MapPresetRow.ItemNames.Count).IsEqual(1);
        AssertThat(setup.MatchPresetRow.ItemNames.Count).IsEqual(1);
        AssertThat(setup.MapPresetRow.ItemNames).NotContains("Island");
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Highlands");
        AssertThat(setup.MatchPresetRow.SelectedName).IsEqual(PresetLibrary.CustomName);
        AssertThat(setup.MapPresetRow.DropdownRow.Dropdown.Disabled).IsTrue();
        AssertThat(setup.MatchPresetRow.DropdownRow.Dropdown.Disabled).IsTrue();
        AssertThat(setup.MapPresetRow.SaveAsButton.IsVisibleInTree()).IsFalse();
        AssertThat(setup.MatchPresetRow.DeleteButton.IsVisibleInTree()).IsFalse();

        // A pick on the read-only row changes nothing; a Host change shows live with a highlight.
        setup.MapPresetRow.DropdownRow.Pick(0);
        AssertThat(setup.Settings).IsEqual(hostChoice);
        MatchSettings changed = hostChoice with { Map = MatchSettings.Default.Map, MapPresetName = "Standard", MatchPresetName = "Rush" };
        _standIn.UpdateMatchSettings(changed);
        AssertThat(LanTestHelper.PumpUntil(() => setup.Settings == changed, TimeoutMs, LanSession.From(null)!, _standIn)).IsTrue();
        AssertThat(setup.MapPresetRow.SelectedName).IsEqual("Standard");
        AssertThat(setup.MapPresetRow.DropdownRow.IsHighlighted).IsTrue();
        AssertThat(setup.MatchPresetRow.DropdownRow.IsHighlighted).IsTrue();
    }
}
