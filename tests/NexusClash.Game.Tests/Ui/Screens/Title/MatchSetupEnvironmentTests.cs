using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Deposits.Growth;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>The Host picks an Environment in Match setup, whose Map controls, preview and match then follow it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSetupEnvironmentTests
{
    private Node3D? _host;
    private IDisposable? _isolatedSettings;

    [BeforeTest]
    public void SetUp() => _isolatedSettings = UiTestHelper.UseIsolatedSettings("user://test_settings_match_setup_environment_138.cfg");

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        LanSession.From(null)?.ShutdownSession(silent: true);
        CloseScene();
        _isolatedSettings?.Dispose();
    }

    private void CloseScene()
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
    public void TheMapControlsFollowThePickedEnvironmentAndGoBackToThePreset()
    {
        using TestWorld world = new();
        MatchSetupPanel setup = OpenMatchSetup();
        MapSettingsControls map = setup.MapControls;
        setup.MapPresetRow.Pick("Highlands");
        MapSettings highlands = setup.Settings.Map;

        setup.EnvironmentRow.Pick(world.Index);

        AssertThat(setup.Settings.Environment).IsEqual(TestWorld.Id);
        AssertThat(setup.Settings.MapPresetName).IsEqual("Highlands");
        AssertThat(map.ClustersRow(ShippedGoods.Ore).GetParent().GetChildren().Select(row => row.Name.ToString()).ToArray())
            .IsEqual(new[] { "OreClustersRow", "CrystalClustersRow", "WoodClustersRow" });
        AssertThat(map.ElevationLevelsRow.Dropdown.ItemCount).IsEqual(2);
        AssertThat(map.ElevationLevelsRow.SelectedText).IsEqual("1 level");
        AssertThat(map.HighGroundRow.Visible).IsFalse();

        setup.EnvironmentRow.Pick(0);

        AssertThat(setup.Settings.Map).IsEqual(highlands);
        AssertThat(map.ElevationLevelsRow.SelectedText).IsEqual("2 levels");
    }

    [TestCase]
    public void TheCardSaysOfEveryWorldWhatIsDifferentThereInThePickedMode()
    {
        MatchSetupPanel setup = OpenMatchSetup();
        for (int mode = 0; mode < setup.ModeRow.Dropdown.ItemCount; mode++)
        {
            setup.ModeRow.Pick(mode);
            for (int world = 0; world < MatchConfig.AvailableEnvironments.Count; world++)
            {
                setup.EnvironmentRow.Pick(world);

                AssertThat(setup.WorldCard.RuleLabel.Text).IsEqual(MatchConfig.AvailableEnvironments[world].RuleIn(setup.Settings.Mode));
                AssertThat(setup.WorldCard.RuleLabel.Visible && setup.WorldCard.GoodForLabel.Visible && setup.WorldCard.HardForLabel.Visible).IsTrue();
                AssertThat(setup.WorldCard.PictureRect.Texture).IsNotNull();
            }
        }
    }

    [TestCase]
    public void AMatchStartsInThePickedEnvironmentWithItsMapAndLook()
    {
        using TestWorld world = new();
        MatchSetupPanel setup = OpenMatchSetup();
        setup.EnvironmentRow.Pick(world.Index);
        setup.MapControls.ObstacleDensityRow.Slider.Value = 40;
        setup.Preview.WaitForMap();
        string previewed = setup.Preview.Map!.Fingerprint;
        SceneRoutes.SceneChanger = _ => { };
        setup.StartButton.InvokeClick();
        MatchSettings started = SceneRoutes.CurrentMatchSettings;
        CloseScene();
        SceneRoutes.UseMatchSettings(started);

        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        ArenaBuildResult arena = nav.Arena!;

        AssertThat(nav.MatchController.Simulation!.Environment.Id).IsEqual(TestWorld.Id);
        AssertThat(arena.Map.Fingerprint).IsEqual(previewed);
        AssertThat(arena.Map.Clusters.Count(cluster => cluster.Good == ShippedGoods.Wood)).IsEqual(setup.Settings.Map.ClustersOf(ShippedGoods.Wood));
        AssertThat(arena.Environment.WorldEnvironment.Environment.FogEnabled).IsTrue();
        AssertThat(arena.Environment.DirectionalLight.LightColor).IsEqual(Colors.Red);
        AssertThat(arena.Ground.GetNode<MeshInstance3D>("GroundMesh").MaterialOverride).IsSame(world.Definition.Look!.Ground);
        AssertThat(arena.StaticTerrainRoot.GetNode<MeshInstance3D>("Obstacle1/Visual").MaterialOverride).IsSame(world.Definition.Look.Obstacles);
        Deposit wood = nav.MatchController.Deposits.First(deposit => deposit.Good == ShippedGoods.Wood);
        AssertThat(ReferenceEquals(wood.Shape, DepositLook.Of(world.Definition.RawResources[2].DepositScene!).ShapeOf(0, TreeStep.Grown))).IsTrue();

        CloseScene();
        GameSettings.From(null)!.Reload();
        AssertThat(OpenMatchSetup().EnvironmentRow.SelectedText).IsEqual("Test World");
    }
}
