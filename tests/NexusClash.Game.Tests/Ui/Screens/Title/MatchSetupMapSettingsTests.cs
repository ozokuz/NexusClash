using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// Match setup's Map settings (#108): every setting is a dropdown or a slider showing its value,
/// and what the Host picks there is the Map the match is played on.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupMapSettingsTests
{
    private const string TestSettingsPath = "user://test_settings_match_setup_108.cfg";

    private Node3D? _host;
    private TitleScreenController? _title;
    private Node3D? _matchHost;
    private IDisposable? _isolatedSettings;
    private OpenCountry? _country;

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
        _country = new OpenCountry();
    }

    [AfterTest]
    public void TearDown()
    {
        if (_matchHost != null && GodotObject.IsInstanceValid(_matchHost))
        {
            _matchHost.GetParent()?.RemoveChild(_matchHost);
            _matchHost.Free();
        }
        _matchHost = null;

        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        _country?.Dispose();
        _isolatedSettings?.Dispose();
        _isolatedSettings = null;
    }

    private MatchSetupPanel OpenSetup()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D created);
        _host = created;
        _title = scene.TitleController;
        _title.CreateMatchButton.InvokeClick();
        return _title.MatchSetup;
    }

    private string? StartAndCaptureLoad(MatchSetupPanel setup)
    {
        string? loaded = null;
        SceneRoutes.SceneChanger = s => loaded = s;
        setup.StartButton.InvokeClick();
        return loaded;
    }

    /// <summary>Types <paramref name="text"/> into the seed field as the player would, replacing what was there.</summary>
    private static void TypeSeed(MatchSetupPanel setup, string text)
    {
        LineEdit edit = setup.SeedField.SeedEdit;
        edit.Text = text;
        edit.EmitSignal(LineEdit.SignalName.TextChanged, text);
    }

    private MatchController LoadStartedMatch()
    {
        _matchHost = new Node3D { Name = "MapSettingsMatchHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_matchHost);
        var nav = NavSceneRoot.Instantiate();
        _matchHost.AddChild(nav);
        return nav.MatchController;
    }

    [TestCase]
    public void EveryMapSettingIsSetFromMatchSetupAndReachesTheGeneratedMatch()
    {
        MatchSetupPanel setup = OpenSetup();
        MapSettingsControls map = setup.MapControls;

        map.ShapeRow.Pick((int)MapShape.Rectangle);
        map.WidthRow.Slider.Value = 112;
        map.DepthRow.Slider.Value = 88;
        map.ElevationLevelsRow.Pick(2);
        map.ElevationCoverageRow.Slider.Value = 30;
        map.ObstacleDensityRow.Slider.Value = 40;
        map.ObstacleBiasRow.Slider.Value = 60;
        map.ClustersRow(ShippedGoods.Wood).Slider.Value = 10;
        map.ClustersRow(ShippedGoods.Ore).Slider.Value = 8;
        map.ClustersRow(ShippedGoods.Crystal).Slider.Value = 4;
        map.StarterClustersRow.Slider.Value = 1;
        map.ClusterSpreadRow.Slider.Value = 70;
        map.HighGroundRow.Pick(1);
        setup.StartingResourcesRow.Pick((int)StartingResourcesLevel.Plentiful);
        setup.DepositYieldRow.Pick((int)DepositYieldLevel.Poor);

        MapSettings expected = TestMapSettings.Standard(MapShape.Rectangle, 112, 88)
        with
        {
            ElevationLevels = 2,
            ElevationCoverage = 30,
            ObstacleDensity = 40,
            ObstacleBias = 60,
            Clusters = TestMapSettings.Clusters(wood: 10, ore: 8, crystal: 4),
            StarterClustersPerSide = 1,
            ClusterSpread = 0.7f,
            PreferHighGround = true
        };
        AssertThat(setup.Settings.Map).IsEqual(expected);
        AssertThat(setup.Settings.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
        AssertThat(setup.Settings.DepositYield).IsEqual(DepositYieldLevel.Poor);

        // Sliders snap to whole steps and show their value in the row's name.
        AssertThat(map.WidthRow.NameLabel.Text).IsEqual("Width 112 m");
        AssertThat(map.ClustersRow(ShippedGoods.Wood).NameLabel.Text).IsEqual("Wood Clusters 10");
        AssertThat(map.ClusterSpreadRow.NameLabel.Text).IsEqual("Cluster spread 70%");
        map.WidthRow.Slider.Value = 113.4;
        AssertThat(setup.Settings.Map.Width % 1).IsEqual(0);
        AssertThat(map.WidthRow.NameLabel.Text).IsEqual($"Width {setup.Settings.Map.Width} m");
        map.WidthRow.Slider.Value = 112;

        setup.Preview.WaitForMap();
        AssertThat(setup.Preview.Map).IsNotNull();
        AssertThat(StartAndCaptureLoad(setup)).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings).IsEqual(setup.Settings);

        MatchController match = LoadStartedMatch();
        AssertThat(match.Map).IsNotNull();
        AssertThat(match.Map!.Settings).IsEqual(expected);
        AssertThat(match.Map.Fingerprint).IsEqual(setup.Preview.Map!.Fingerprint);
    }

    [TestCase]
    public void MatchSetupShowsOneClusterControlForEachRawResourceTheRulesList()
    {
        MapSettingsControls map = OpenSetup().MapControls;
        var shipped = MapGenerationRules.FromConfig(MatchConfig.LoadDefault());
        MapSettings? chosen = null;
        map.Changed += settings => chosen = settings;

        map.ApplyLimits(shipped with
        {
            RawResources =
            [
                new RawResourceRules { Good = ShippedGoods.Metal, Deposits = new DepositCountRange(1, 2), ClusterRadius = 4f, PrefersHighGround = true },
                .. shipped.RawResources.Where(raw => raw.Good != ShippedGoods.Wood),
            ],
        }, good => good == ShippedGoods.Metal ? 9 : 24);
        map.ClustersRow(ShippedGoods.Metal).Slider.Value = 7;

        AssertThat(map.ClustersRow(ShippedGoods.Metal).NameLabel.Text).IsEqual("Metal Clusters 7");
        AssertThat(map.ClustersRow(ShippedGoods.Metal).Slider.MaxValue).IsEqual(9d);
        AssertThat(map.ClustersRow(ShippedGoods.Metal).GetParent().GetChildren().Select(row => row.Name.ToString()).ToArray())
            .IsEqual(new[] { "MetalClustersRow", "OreClustersRow", "CrystalClustersRow" });
        AssertThat(map.HighGroundRow.NameLabel.Text).IsEqual("Metal and Crystal on");
        AssertThat(chosen!.ClustersOf(ShippedGoods.Metal)).IsEqual(7);
        AssertThat(chosen.ClustersOf(ShippedGoods.Ore)).IsEqual(12);
    }

    [TestCase]
    public void AWorldWithAFillOffersItsDensityInPlaceOfTheClustersItReplacesAndSaysWhenLessFits()
    {
        MatchSetupPanel setup = OpenSetup();
        AssertThat(setup.MapControls.FillDensityRow.IsVisibleInTree()).IsFalse();
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);

        _country!.Dispose();
        setup = OpenSetup();
        MapSettingsControls map = setup.MapControls;
        AssertThat(map.FillDensityRow.IsVisibleInTree()).IsTrue();
        AssertThat(map.ClustersRow(ShippedGoods.Ore).GetParent().GetChildren().Select(row => row.Name.ToString()).ToArray())
            .IsEqual(new[] { "OreClustersRow", "CrystalClustersRow" });

        map.WidthRow.Slider.Value = 64;
        setup.Preview.WaitForMap();
        GeneratedFill dense = setup.Preview.Map!.Fill!;
        AssertThat(dense.CoveredPerMille).IsLess(dense.WantedPercent * 9);
        AssertThat(setup.MapStatusLabel.IsVisibleInTree()).IsTrue();
        AssertThat(setup.MapStatusLabel.Text).Contains($"instead of {dense.WantedPercent}%");
        AssertThat(setup.StartButton.Interactable).IsTrue();

        map.WidthRow.Slider.Value = 128;
        map.FillDensityRow.Pick((int)FillDensity.Light);
        setup.Preview.WaitForMap();
        AssertThat(setup.MapStatusLabel.Visible).IsFalse();
        AssertThat(StartAndCaptureLoad(setup)).IsEqual(SceneRoutes.MatchSceneName);
        MatchController match = LoadStartedMatch();
        AssertThat(match.Map!.Fill!.Density).IsEqual(FillDensity.Light);
        AssertThat(match.Map.Fingerprint).IsEqual(setup.Preview.Map!.Fingerprint);
        AssertThat(match.Deposits.Count(deposit => deposit.IsPartOfFill)).IsEqual(match.Map.Fill.Pieces.Count);
    }

    [TestCase]
    public void TypingASeedAndStartingGivesThatExactMap()
    {
        MatchSetupPanel setup = OpenSetup();
        TypeSeed(setup, "424242");

        AssertThat(setup.Settings.MapSeed).IsEqual(424242);
        setup.Preview.WaitForMap();
        MapGenerationResult expected = MapGenerator.Generate(
            setup.Settings.Map, 424242, MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules())));
        AssertThat(setup.Preview.Map!.Fingerprint).IsEqual(expected.Map!.Fingerprint);

        AssertThat(StartAndCaptureLoad(setup)).IsEqual(SceneRoutes.MatchSceneName);
        AssertThat(SceneRoutes.CurrentMatchSettings.MapSeed).IsEqual(424242);
        AssertThat(LoadStartedMatch().Map!.Fingerprint).IsEqual(expected.Map.Fingerprint);

        // It is the Map of the preview, not another one just like it: to generate one takes seconds.
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        setup.Settings.ApplyTo(config, rules);
        AssertThat(ReferenceEquals(LastMap.Generate(config.MapSettings, config.MapSeed, MapGenerationRules.FromConfig(config)).Map, setup.Preview.Map)).IsTrue();
    }

    [TestCase]
    public void ASeedThatIsNotAWholeNumberDisablesStartAndSaysWhy()
    {
        MatchSetupPanel setup = OpenSetup();
        TypeSeed(setup, "12ab");

        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(setup.MapStatusLabel.Visible).IsTrue();
        AssertThat(setup.MapStatusLabel.Text).Contains("whole number");
        AssertThat(StartAndCaptureLoad(setup)).IsNull();

        TypeSeed(setup, "77");
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertThat(setup.MapStatusLabel.Visible).IsFalse();
    }

    [TestCase]
    public void RerollDrawsANewSeedAndMapAndCopyPutsTheSeedOnTheClipboard()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.Preview.WaitForMap();
        int firstSeed = setup.Settings.MapSeed;
        string firstMap = setup.Preview.Map!.Fingerprint;
        AssertThat(setup.SeedField.SeedEdit.Text).IsEqual(firstSeed.ToString(System.Globalization.CultureInfo.InvariantCulture));

        setup.SeedField.RerollButton.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.Settings.MapSeed).IsNotEqual(firstSeed);
        AssertThat(setup.SeedField.SeedEdit.Text).IsEqual(setup.Settings.MapSeed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AssertThat(setup.Preview.Map!.Fingerprint).IsNotEqual(firstMap);

        setup.SeedField.CopyButton.InvokeClick();
        AssertThat(setup.SeedField.LastCopiedSeed).IsEqual(setup.SeedField.SeedEdit.Text);
    }

    [TestCase]
    public void HiddenMapHidesThePreviewButNotTheSeedAndIsRemembered()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.Preview.WaitForMap();
        AssertThat(setup.Preview.IsShowingMap).IsTrue();

        setup.HiddenMapRow.Toggle.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.Settings.HiddenMap).IsTrue();
        AssertThat(setup.Preview.IsShowingMap).IsFalse();
        AssertThat(setup.Preview.TerrainImage).IsNull();
        AssertThat(setup.SeedField.IsVisibleInTree()).IsTrue();
        AssertThat(setup.SeedField.SeedEdit.Text).IsEqual(setup.Settings.MapSeed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        AssertThat(setup.StartButton.Interactable).IsTrue();

        // Match setup opens again with Hidden map still on, and a fresh seed.
        int seed = setup.Settings.MapSeed;
        setup.CancelButton.InvokeClick();
        _title!.CreateMatchButton.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.Settings.HiddenMap).IsTrue();
        AssertThat(setup.Settings.MapSeed).IsNotEqual(seed);
        AssertThat(setup.Preview.IsShowingMap).IsFalse();

        setup.HiddenMapRow.Toggle.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.Preview.IsShowingMap).IsTrue();
    }

    [TestCase]
    public void PreviewDrawsTheMapOutlineLikeTheMinimap()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.MapControls.ShapeRow.Pick((int)MapShape.Round);
        setup.Preview.WaitForMap();

        Image image = setup.Preview.TerrainImage!;
        AssertThat(image).IsNotNull();
        Color outside = setup.Preview.GetThemeColor("outside", "Minimap");
        Color corner = image.GetPixel(0, 0);
        Color centre = image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
        AssertThat(SameByteColor(corner, outside)).IsTrue();
        AssertThat(SameByteColor(centre, outside)).IsFalse();
        AssertThat(setup.Preview.Map!.Settings.Shape).IsEqual(MapShape.Round);
    }

    [TestCase]
    public void SettingsWithNoValidMapDisableStartAndShowTheReason()
    {
        // A Standard Hourglass 48 m wide never fits its Clusters; at 96 m wide it does. A fixed
        // seed keeps the test independent of the seed Match setup draws.
        MatchSetupPanel setup = OpenSetup();
        TypeSeed(setup, "18");
        setup.MapControls.ShapeRow.Pick((int)MapShape.Hourglass);
        setup.MapControls.WidthRow.Slider.Value = 48;

        // Start pressed before the Map is checked does nothing; the check then refuses the broken Map.
        AssertThat(StartAndCaptureLoad(setup)).IsNull();
        setup.Preview.WaitForMap();
        AssertThat(StartAndCaptureLoad(setup)).IsNull();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(setup.MapStatusLabel.Visible).IsTrue();
        AssertThat(setup.MapStatusLabel.Text).Contains("No valid Map");
        AssertThat(setup.Preview.IsShowingMap).IsFalse();

        // Hidden map still reports why the settings can't be played.
        setup.HiddenMapRow.Toggle.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.MapStatusLabel.Visible).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsFalse();

        // The settings are never changed behind the Host's back; fixing them enables Start.
        AssertThat(setup.Settings.Map.Width).IsEqual(48);
        setup.MapControls.WidthRow.Slider.Value = 96;
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertThat(setup.MapStatusLabel.Visible).IsFalse();
        AssertThat(StartAndCaptureLoad(setup)).IsEqual(SceneRoutes.MatchSceneName);
    }

    [TestCase]
    public void StartWaitsUntilTheCurrentSeedAndSettingsAreCheckedAndNeverUsesAnOlderMap()
    {
        MatchSetupPanel setup = OpenSetup();

        // Nothing is checked yet: Start is unavailable, does nothing, and no failure shows.
        AssertThat(setup.Preview.IsGenerating).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(StartAndCaptureLoad(setup)).IsNull();
        AssertThat(setup.MapStatusLabel.Visible).IsFalse();
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();

        // Each change puts Start on hold again until its own Map is checked, even while the Map
        // for earlier settings or seeds is still on its way.
        setup.MapControls.ShapeRow.Pick((int)MapShape.Hourglass);
        AssertThat(setup.StartButton.Interactable).IsFalse();
        setup.MapControls.WidthRow.Slider.Value = 48;
        AssertStartOnlyForTheCurrentMap(setup);
        setup.SeedField.RerollButton.InvokeClick();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(StartAndCaptureLoad(setup)).IsNull();
        setup.MapControls.WidthRow.Slider.Value = 112;
        TypeSeed(setup, "4242");
        AssertThat(setup.StartButton.Interactable).IsFalse();

        // Older results land one by one; Start comes back only for the Map now asked for.
        ulong deadline = Time.GetTicksMsec() + 20000;
        while (setup.Preview.IsGenerating && Time.GetTicksMsec() < deadline)
        {
            setup.Preview._Process(0);
            AssertStartOnlyForTheCurrentMap(setup);
            OS.DelayMsec(2);
        }

        AssertThat(setup.Preview.IsGenerating).IsFalse();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertStartOnlyForTheCurrentMap(setup);
        AssertThat(setup.Preview.Map!.Seed).IsEqual(4242);
        AssertThat(StartAndCaptureLoad(setup)).IsEqual(SceneRoutes.MatchSceneName);
    }

    [TestCase]
    public void UnderHiddenMapStartStillWaitsForTheCheck()
    {
        MatchSetupPanel setup = OpenSetup();
        setup.HiddenMapRow.Toggle.InvokeClick();
        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();

        setup.SeedField.RerollButton.InvokeClick();
        AssertThat(setup.Preview.IsMapHidden).IsTrue();
        AssertThat(setup.StartButton.Interactable).IsFalse();
        AssertThat(StartAndCaptureLoad(setup)).IsNull();

        setup.Preview.WaitForMap();
        AssertThat(setup.StartButton.Interactable).IsTrue();
        AssertStartOnlyForTheCurrentMap(setup);
    }

    /// <summary>Start may only be available for a valid Map generated from exactly the current seed and Map settings.</summary>
    private static void AssertStartOnlyForTheCurrentMap(MatchSetupPanel setup)
    {
        if (!setup.StartButton.Interactable)
        {
            return;
        }

        GeneratedMap? map = setup.Preview.Map;
        AssertThat(map).OverrideFailureMessage("Start is available with no checked Map").IsNotNull();
        AssertThat(map!.Settings).IsEqual(setup.Settings.Map);
        AssertThat(map.Seed).IsEqual(setup.Settings.MapSeed);
    }

    private static bool SameByteColor(Color a, Color b)
    {
        const float tolerance = 1.01f / 255f;
        return Mathf.Abs(a.R - b.R) <= tolerance && Mathf.Abs(a.G - b.G) <= tolerance
            && Mathf.Abs(a.B - b.B) <= tolerance && Mathf.Abs(a.A - b.A) <= tolerance;
    }
}
