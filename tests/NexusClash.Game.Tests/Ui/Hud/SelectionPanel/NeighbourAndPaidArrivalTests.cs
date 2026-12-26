using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>The player sees what touching buildings give each other, before and after building, and switches paid arrivals on and off.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class NeighbourAndPaidArrivalTests
{
    private IDisposable _rules = null!;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        _rules = KeepersRules.Install();
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _match.SetBotEnabled(false);
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _rules.Dispose();
    }

    [TestCase]
    public void ThePreviewSaysWhatTheFinishedBuildingAndItsNeighbourThenHave()
    {
        BuildingPlacementController placement = _nav.PlacementController;
        placement.BeginPlacement(BuildingIds.Turret);
        Vector3 spot = KeepersRules.FindTouchingSpot(_match, placement, SideId.Cyan);
        AssertThat(placement.NeighbourLabels.Select(label => label.Text).ToArray())
            .IsEqual(new[] { "Fits: -16% damage taken" });
        _nav.Hud!.RefreshBuildMenuVisuals();
        AssertThat(_nav.Hud.PlacementHint.ActionText).IsEqual("Left-click to place · 1 neighbour (1 fits): +16% work speed");
        AssertThat(placement.NeighbourLabels.All(label => label.ShowsFit)).IsTrue();

        placement.CancelPlacement();
        AssertThat(placement.NeighbourLabels.Any()).IsFalse();

        AssertThat(_match.TryPlaceBuilding(SideId.Cyan, BuildingIds.Turret, spot, out Building? turret, out _)).IsTrue();
        MatchStaging.FinishConstruction(turret!);
        _match.RunTicks(1);
        Select(turret!);
        AssertThat(_panel.DetailsLabel.Text).Contains("1 neighbour (1 fits): +16% work speed");
        Select(_match.PlayerHq!);
        AssertThat(_panel.DetailsLabel.Text).Contains("1 neighbour (1 fits): -16% damage taken");
    }

    [TestCase]
    public void TheButtonStopsPayingForArrivalsAndStartsAgain()
    {
        PaidArrivalBar bar = _panel.PaidArrivalBar;
        _match.RunTicks(1);
        Select(_match.PlayerHq!);
        AssertThat(bar.IsShown).IsTrue();
        AssertThat(bar.Button.Text).IsEqual("Stop paying 4 Honey");
        AssertThat(bar.StatusText).IsEqual("Not paid yet");
        AssertThat(bar.Tooltip().Body).IsEqual("While this is on, it takes 4 Honey once for each new arrival, which cuts the time left by 50%.");

        bar.Button.InvokeClick();
        _match.SetGoods(SideId.Cyan, [new GoodAmount(KeepersRules.Honey, 10)]);
        _match.RunTicks(2);
        Select(_match.PlayerHq!);
        AssertThat(bar.Button.Text).IsEqual("Pay 4 Honey");
        AssertThat(bar.StatusText).IsEqual("Not paying");

        bar.Button.InvokeClick();
        _match.RunTicks(2);
        Select(_match.PlayerHq!);
        AssertThat(bar.StatusText).IsEqual("Paid: comes sooner");

        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan)[0]);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(bar.IsShown).IsFalse();
    }

    private void Select(Building building)
    {
        _input.Selection.SelectSingleBuilding(building);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }
}
