using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World.Power;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Power;

/// <summary>In Long Combined a player sees wires, dark buildings and what a Pylon reaches, puts a building on a circuit and starts a cold Generator. Other modes show none of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PowerViewsTests
{
    private static readonly DefinitionId _sawmill = new("sawmill");
    private static readonly DefinitionId _pylon = new("pylon");
    private static readonly DefinitionId _generator = new("generator");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void APylonLightsTheFactoryThatItsPreviewShowed()
    {
        Begin("long_combined");
        Building mill = Add(_sawmill, 18f, 0f);
        MatchStaging.AddGoods(_match, mill.Id, StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 12)]);
        Add(_pylon, 9f, 0f);
        _match.RunTicks(2);
        AssertThat(mill.PowerVisuals!.IsShaded).IsTrue();
        PowerViews views = PowerViews.FindFor(_match)!;
        int wires = views.Wires.Wires.Count;

        BuildingPlacementController placement = _nav.PlacementController;
        Vector3 spot = LandStaging.FindSpot(_match, SideId.Cyan, _pylon, Beside(14f, 0f))!.Value.PlacementPosition;
        placement.BeginPlacement(_pylon);
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        AssertThat(placement.PowerReach!.Feeds.LineEnds.ToArray()).IsEqual(new[] { mill.GlobalPosition });
        AssertThat(placement.PowerReach.Joins.LineEnds.Count).IsEqual(1);
        placement.CancelPlacement();
        AssertThat(placement.PowerHint).IsEmpty();

        MatchStaging.AddFinished(_match, SideId.Cyan, _pylon, spot);
        _match.RunTicks(2);
        AssertThat(mill.PowerVisuals.IsShaded).IsFalse();
        AssertThat(mill.PowerVisuals.Look).IsEqual(PowerLook.On);
        AssertThat(views.Wires.Wires.Count).IsEqual(wires + 2);
        AssertThat(views.Wires.Wires.All(wire => wire.IsLive)).IsTrue();
    }

    [TestCase]
    public void ThePanelPutsABuildingOnAnotherCircuit()
    {
        Begin("long_combined");
        Building mill = Add(_sawmill, 9f, 0f);
        _match.RunTicks(1);
        PowerBar bar = Select(mill);
        AssertThat(bar.OffersCircuits).IsTrue();

        bar.ButtonOf(PowerCircuit.Vital).InvokeClick();
        _match.RunTicks(1);
        AssertThat(mill.Shown!.Power!.Detail!.Circuit).IsEqual(PowerCircuit.Vital);
        AssertThat(_nav.Hud!.Power.Visible).IsTrue();
    }

    [TestCase]
    public void WorkersRightClickAGeneratorWhoseFireWentOut()
    {
        Begin("long_combined");
        Building generator = Add(_generator, 9f, 0f);
        MatchStaging.AddGoods(_match, generator.Id, StoreRole.InTray, _match.Definitions!.RecipesOf(_generator)[0].Inputs.Times(3));
        _match.RunTicks(2);
        AssertThat(generator.PowerVisuals!.IsSmoking).IsTrue();
        foreach (int pause in new[] { 1, 0 })
        {
            _match.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseAutomaticFactory, generator, pause));
            _match.RunTicks(1);
        }

        AssertThat(generator.PowerVisuals.IsSmoking).IsFalse();
        HumanPlayerInput input = _nav.PlayerInput;
        input.Selection.ReplaceWithUnits([.. _match.GetUnits(SideId.Cyan).Where(unit => _match.Definitions!.GetUnit(unit.Type).CanBuild).Take(2)]);
        input.HandleRightClickTarget(generator, generator.GlobalPosition, shiftHeld: false);
        _match.RunTicks(2);
        ColdStartView start = generator.Shown!.Power!.Detail!.ColdStart!;
        AssertThat(start.Workers + start.Coming).IsEqual(2);
    }

    [TestCase]
    public void AModeWithoutPowerShowsNoneOfIt()
    {
        Begin("short_combat");
        Building factory = Add(new DefinitionId("metal_factory"), 9f, 0f);
        _match.RunTicks(2);
        AssertThat(factory.PowerVisuals).IsNull();
        AssertThat(PowerViews.FindFor(_match)!.Wires.Wires.Count).IsEqual(0);
        AssertThat(_nav.Hud!.Power.Visible).IsFalse();
        AssertThat(Select(factory).Visible).IsFalse();
    }

    private void Begin(string mode)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId(mode)));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    private Vector3 Beside(float x, float z)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? x : -x, 0f, hq.Z < 0f ? z : -z);
    }

    private Building Add(DefinitionId type, float x, float z)
    {
        EntityId added = MatchStaging.AddFinished(_match, SideId.Cyan, type, Beside(x, z));
        return _match.GetBuildings(SideId.Cyan).First(building => building.Id == added);
    }

    private PowerBar Select(Building building)
    {
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.PowerBar;
    }
}
