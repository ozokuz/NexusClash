using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.AirPost;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World.Cover;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In a world without air the player sees how long its people have left and where they can breathe. Nowhere else is there any trace of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class AirHudTests
{
    private static readonly DefinitionId _airPost = new("air_post");
    private static readonly DefinitionId _worker = new("human_worker");
    private static readonly DefinitionId _ice = new("ice");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheSelectedOneShowsItsTimeLeftAndGoesOnWhenTold()
    {
        Begin("mineral_planet");
        EntityId id = MatchStaging.SpawnUnit(_match, SideId.Cyan, _worker, Vector3.Zero);
        _match.RunTicks(1);
        _match.Simulation!.StageAir(id, 7f); // Not enough for the way to its HQ.
        _match.RunTicks(3);
        AssertThat(_match.TryGetUnit(id, out Unit? worker)).IsTrue();
        _nav.PlayerInput.Selection.SelectSingleUnit(worker!);
        _nav.Hud!._Process(0.0);
        AirBar bar = _nav.Hud.SelectionView!.AirBar;
        AssertThat(bar.LeftText).Contains("0:0");
        AssertThat(bar.TroubleText).IsNotEmpty();
        _nav.Hud.Notices.Refresh();
        AssertThat(_nav.Hud.Notices.Rows.Single(row => row.Notice!.IsUrgent).Notice!.Target is NoticeTarget.Place).IsTrue();

        bar.GoOnButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.Units.Single(unit => unit.Id == id).Detail!.Air!.GoesOn).IsTrue();
    }

    [TestCase]
    public void PlacingAnAirPostShowsTheAirItAddsAndItsLampTellsWhetherItGivesAny()
    {
        Begin("mineral_planet");
        LeeOverlay overlay = _nav.GetNode<LeeOverlay>("MatchSystems/AirOverlay");
        AssertThat(overlay.Ground.Cells.Count).IsEqual(0);
        BuildingPlacementController placement = _nav.PlacementController!;
        placement.SetProcess(false);
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        Vector3 spot = hq - (hq.Normalized() * 14f);
        placement.BeginPlacement(_airPost);
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        _match.RunTicks(1);
        AssertThat(overlay.Ground.Cells.Count).IsGreater(0);
        AssertThat(overlay.Gained.Cells.Count).IsGreater(0);
        placement.CancelPlacement();
        _match.RunTicks(1);
        AssertThat(overlay.Ground.Cells.Count).IsEqual(0);

        EntityId post = MatchStaging.AddFinished(_match, SideId.Cyan, _airPost, Vector3.Zero);
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(post, out Building? building)).IsTrue();
        AirPostVisuals visuals = building!.GetNode<AirPostVisuals>("AirPostVisuals");
        AssertThat(visuals.IsLit).IsFalse();
        MatchStaging.AddGoods(_match, post, StoreRole.InTray, [new GoodAmount(_ice, 5)]);
        _match.RunTicks(1);
        AssertThat(visuals.IsLit).IsTrue();
    }

    [TestCase]
    public void TheMainSwitchTurnsAllPowerOffAndOnAgain()
    {
        Begin("mineral_planet");
        _nav.Hud!.Power.Refresh();
        AssertThat(_nav.Hud.Power.SwitchButton.Visible).IsTrue();
        foreach (bool isOff in (bool[])[true, false])
        {
            _nav.Hud.Power.SwitchButton.InvokeClick();
            _match.RunTicks(1);
            _nav.Hud.Power.Refresh();
            AssertThat(_match.LastView!.SideOf(SideId.Cyan)!.Power!.IsSwitchedOff).IsEqual(isOff);
        }
    }

    [TestCase]
    public void AWorldWithAirShowsNoneOfIt()
    {
        Begin("forest_world");
        _nav.PlayerInput.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan)[0]);
        _nav.Hud!._Process(0.0);
        _nav.Hud.Power.Refresh();
        AssertThat(_nav.Hud.SelectionView!.AirBar.Visible).IsFalse();
        AssertThat(_nav.Hud.Power.SwitchButton.Visible).IsFalse();
        AssertThat(_match.Definitions!.HasBuilding(_airPost)).IsFalse();
        AssertThat(_match.AirCover).IsNull();
    }

    private void Begin(string world)
    {
        DefinitionId elarans = new("elarans");
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")) with { Environment = new DefinitionId(world), Factions = [elarans, elarans] };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 0, Clusters = [], StarterClustersPerSide = 0 } });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }
}
