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
using NexusClash.Simulation.Roads;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Long Combined the player sets how many Workers haul for a Depot and who gets Goods first, and sees who serves what.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HaulingBarTests
{
    private static readonly DefinitionId _sawmill = new("sawmill");
    private static readonly DefinitionId _depot = new("depot");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ThePlayerSetsTheHaulersOfTheHqAndSeesWhatTheyCarry()
    {
        EntityId mill = MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, _match.BesideHq(9f));
        MatchStaging.AddGoods(_match, mill, StoreRole.OutTray, [new GoodAmount(new DefinitionId("planks"), 8)]);
        // Clankers carry only where a road leads.
        RoadStaging.Lay(_match, RoadKind.Dirt, _match.PlayerHq!.GlobalPosition, _match.BesideHq(9f));
        HaulingBar bar = _panel.HaulingBar;

        Select(_match.PlayerHq!);
        int before = _match.PlayerHq!.ShownDetail!.Haulers!.Wanted;
        bar.MoreButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.PlayerHq!.ShownDetail!.Haulers!.Wanted).IsEqual(before + 1);

        bool isCarrying = false;
        for (int second = 0; second < 30 && !isCarrying; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
            isCarrying = _match.GetUnits(SideId.Cyan).Any(unit => unit.CarriedLoad?.Good == new DefinitionId("planks"));
        }

        AssertThat(isCarrying).IsTrue();
    }

    [TestCase]
    public void TheFirstCallFlagMovesAndAHookHangsOverABuildingInNoCircle()
    {
        float reach = _match.StoreRules!.DepotReach;
        Building near = BuildingOf(MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, _match.BesideHq(9f)));
        Building far = BuildingOf(MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, _match.BesideHq(reach + 4f)));
        _match.RunTicks(TickRate.TicksPerSecond / 2);
        AssertThat(near.HaulingIcons!.IsHookShown).IsFalse();

        // While it stands still, the sign for that says it all. The hook warns while it still works from what it has.
        AssertThat(far.HaulingIcons!.IsHookShown).IsFalse();
        MatchStaging.AddGoods(_match, far.Id, StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 12)]);

        // Clankers' machines need power, which the HQ's own doesn't carry this far.
        DefinitionId generator = new("generator");
        Vector3 aside = new(0f, 0f, far.GlobalPosition.Z < 0f ? 1f : -1f);
        MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("pylon"), far.GlobalPosition + (aside * 5f));
        MatchStaging.AddGoods(
            _match, MatchStaging.AddFinished(_match, SideId.Cyan, generator, far.GlobalPosition + (aside * 8f)), StoreRole.InTray, _match.Definitions!.RecipesOf(generator)[0].Inputs.Times(3));
        _match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [.. _match.GetUnits(SideId.Cyan).Take(2).Select(unit => unit.Id)], far.Id));
        for (int second = 0; second < 40 && far.ShownDetail?.Standstill != null; second++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(far.HaulingIcons!.IsHookShown).IsTrue();

        foreach (Building each in new[] { near, far })
        {
            Select(each);
            _panel.HaulingBar.FirstCallButton.InvokeClick();
            _match.RunTicks(1);
        }

        AssertThat(_panel.HaulingBar.StatusText).IsEqual(HaulingText.InNoCircle);
        AssertThat(near.HaulingIcons.IsFlagShown).IsFalse();
        AssertThat(far.HaulingIcons.IsFlagShown).IsTrue();
    }

    [TestCase]
    public void PlacingADepotDrawsALineToEachBuildingItWouldServe()
    {
        Building far = BuildingOf(MatchStaging.AddFinished(_match, SideId.Cyan, _sawmill, _match.BesideHq(_match.StoreRules!.DepotReach + 6f)));
        BuildingPlacementController placement = _nav.PlacementController;
        Vector3 spot = LandStaging.FindSpot(_match, SideId.Cyan, _depot, far.GlobalPosition + new Vector3(0f, 0f, 5f))!.Value.PlacementPosition;

        placement.BeginPlacement(_depot);
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        AssertThat(placement.DepotCircle!.Visible).IsTrue();
        AssertThat(placement.DepotCircle.LineEnds.ToArray()).IsEqual(new[] { far.GlobalPosition });
        AssertThat(placement.HaulingText).IsEqual(HaulingText.Serves(1));

        placement.CancelPlacement();
        AssertThat(placement.DepotCircle).IsNull();
        AssertThat(placement.HaulingText).IsEmpty();

        // A Waystation supplies less far, and only while something it is filled from is close to it.
        _match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("waystations"));
        _match.RunTicks(1);
        placement.BeginPlacement(new DefinitionId("waystation"));
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        AssertThat(placement.DepotCircle!.LineEnds.ToArray()).IsEqual(new[] { far.GlobalPosition });
        AssertThat(placement.HaulingText).IsEqual(HaulingText.TooFarForShelf);
    }

    private Building BuildingOf(EntityId id) => _match.GetBuildings(SideId.Cyan).First(building => building.Id == id);

    private void Select(Building building)
    {
        _input.Selection.SelectSingleBuilding(building);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }
}
