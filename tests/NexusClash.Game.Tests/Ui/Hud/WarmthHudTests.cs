using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.AirPost;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Reasons;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World.Cover;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In a world where things freeze the player sees what is cold, how long a fire lasts and where it is warm. Nowhere else is there any trace of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WarmthHudTests
{
    private static readonly DefinitionId _hearth = new("hearth");
    private static readonly DefinitionId _sawmill = new("sawmill");
    private static readonly DefinitionId _coal = new("coal");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AHearthTellsItsFuelAndBurnsLowWhenToldTo()
    {
        Begin("long_frost");
        EntityId hearth = MatchStaging.AddFinished(_match, SideId.Cyan, _hearth, Vector3.Zero);
        WarmthBar bar = Select(hearth);
        AssertThat(bar.FuelText).Contains("out");
        MatchStaging.AddGoods(_match, hearth, StoreRole.InTray, [new GoodAmount(_coal, 4)]);
        _match.RunTicks(TickRate.TicksPerSecond + 1);
        bar = Select(hearth);
        AssertThat(bar.FuelText).Contains("1:00"); // One of the four burns already, and each lasts 20 s.

        bar.BurnButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.TryGetBuilding(hearth, out BuildingView low) && low.Conditions.HasFlag(BuildingConditionFlags.FireLow)).IsTrue();
        AssertThat(Fire().IsLit && Fire().IsLow).IsTrue();
        Select(hearth).BurnButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.TryGetBuilding(hearth, out BuildingView full) && full.Conditions.HasFlag(BuildingConditionFlags.FireLow)).IsFalse();
        AssertThat(Fire().IsLow).IsFalse();

        AirPostVisuals Fire() => _match.TryGetBuilding(hearth, out Building? building) ? building!.GetNode<AirPostVisuals>("FireVisuals") : throw new System.InvalidOperationException("There is no Hearth.");
    }

    /// <summary>It has no crew either, but nobody could work in it: one sign, for what has to be done first.</summary>
    [TestCase]
    public void ABuildingThatIsFrozenShutShowsThatAlone()
    {
        Begin("long_frost");
        EntityId sawmill = MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, Vector3.Zero);
        int seconds = _match.Simulation!.Environment.Warmth!.FreezeSeconds + 2;
        _match.RunTicks(seconds * TickRate.TicksPerSecond);
        AssertThat(_match.TryGetBuilding(sawmill, out Building? building)).IsTrue();
        AssertThat(building!.Snow!.IsFrozen && building.ConditionIcon!.Visible).IsTrue();
        AssertThat(building.NoCrewIcon!.Visible).IsFalse();
        AssertThat(StandstillSign.IsFor(_match.LastView!.Buildings.First(one => one.Id == sawmill))).IsFalse();
    }

    [TestCase]
    public void PlacingABuildingTellsWhetherTheGroundIsWarmAndShowsWhereItIs()
    {
        Begin("long_frost");
        EntityId hearth = MatchStaging.AddFinished(_match, SideId.Cyan, _hearth, Vector3.Zero);
        BuildingPlacementController placement = _nav.PlacementController!;
        placement.SetProcess(false);
        placement.BeginPlacement(_sawmill);
        Point();
        AssertThat(placement.WarmthText).StartsWith("Cold");
        int warm = WarmCells();
        MatchStaging.AddGoods(_match, hearth, StoreRole.InTray, [new GoodAmount(_coal, 4)]);
        Point();
        AssertThat(placement.WarmthText).StartsWith("Warm");
        AssertThat(WarmCells()).IsGreater(warm);

        void Point()
        {
            _match.RunTicks(TickRate.TicksPerSecond + 1);
            placement.UpdatePreviewAt(new Vector3(5f, 0f, 0f), Vector2.Zero);
        }

        int WarmCells() => _nav.GetNode<LeeOverlay>("MatchSystems/AirOverlay").Ground.Cells.Count;
    }

    [TestCase]
    public void AWorldWithoutFrostShowsNoneOfIt()
    {
        Begin("forest_world");
        AssertThat(_match.WarmGround).IsNull();
        AssertThat(Select(_match.PlayerHq!.Id).Visible).IsFalse();
        AssertThat(_match.Definitions!.HasBuilding(_hearth)).IsFalse();
    }

    private WarmthBar Select(EntityId id)
    {
        AssertThat(_match.TryGetBuilding(id, out Building? building)).IsTrue();
        _nav.PlayerInput.Selection.SelectSingleBuilding(building!);
        _nav.Hud!._Process(0.0);
        return _nav.Hud.SelectionView!.WarmthBar;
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
