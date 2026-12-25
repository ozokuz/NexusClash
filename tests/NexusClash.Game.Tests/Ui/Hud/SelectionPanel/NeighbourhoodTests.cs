using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Short Economy the player sees what neighbours do to each other before building, trades over the fence and makes a building Bigger, all with clicks.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class NeighbourhoodTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private Vector3 _middle;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { MapSeed = 4242, Mode = new DefinitionId("short_economy") });
        _nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchStaging.SetGoods(_match, side, ShippedGoods.Of(wood: 60, ore: 60));
        }

        _middle = NeighbourhoodStaging.StageStations(_match, _match.PlayerHq!.GlobalPosition)!.Value;
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ThePreviewNamesGoodNeighboursAndPossibleTradesOverEachOfThem()
    {
        BuildingPlacementController placement = _nav.PlacementController;
        placement.BeginPlacement(BuildingIds.MetalFactory);
        placement.UpdatePreviewAt(_middle, Vector2.Zero);
        _nav.Hud!.RefreshBuildMenuVisuals();

        AssertThat(placement.NeighbourLabels.Select(label => label.Text).ToArray())
            .IsEqual(new[] { "Good neighbour: saves you Wood", "Orange could sell you Ore over the fence" });
        AssertThat(_nav.Hud.PlacementHint.ActionText).Contains("1 batch in 5 saves Wood");

        placement.CancelPlacement();
        AssertThat(placement.NeighbourLabels.Any()).IsFalse();
    }

    [TestCase]
    public void ARivalsOfferIsAnnouncedAgreedToAndEndedWithOneClickEach()
    {
        Building factory = AddFactory();
        NeighbourhoodBar bar = Select(factory);
        AssertThat(bar.TradeButtons.Single().Text).StartsWith("Offer to buy Ore from Orange");

        FenceView possible = _match.LastView!.Fences.Single();
        _match.Submit(SideId.Orange, MatchOrder.AgreeFence(SideId.Orange, possible.Maker, possible.User, possible.Good), _ => { });
        _match.RunTicks(1);
        AssertThat(_nav.Hud!.Notice.Message).StartsWith("Over the fence at your Metal Factory: buy Ore from Orange");
        Select(factory);
        AssertThat(bar.TradeButtons.Select(button => button.Text.Split(' ')[0]).ToArray()).IsEqual(new[] { "Agree", "Decline" });

        bar.TradeButtons[0].InvokeClick();
        _match.RunTicks(1);
        Select(factory);
        AssertThat(bar.TradeButtons.Single().Text).StartsWith("Stop: buy Ore from Orange");

        bar.TradeButtons[0].InvokeClick();
        _match.RunTicks(1);
        Select(factory);
        AssertThat(bar.TradeButtons.Single().Text).StartsWith("Offer to buy Ore");
    }

    [TestCase]
    public void ABuildingBehindScaffoldingSaysHowLongItIsClosed()
    {
        Building factory = AddFactory();
        NeighbourhoodBar bar = Select(factory);
        AssertThat(bar.BiggerCostText).Contains("Credits");

        bar.BiggerButton.InvokeClick();
        _match.RunTicks(2);
        Select(factory);

        AssertThat(bar.BiggerButton.Visible).IsFalse();
        AssertThat(_nav.Hud!.SelectionView.DetailsLabel.Text).Contains("Closed: being made Bigger");
        AssertThat(factory.BiggerVisuals!.ShowsScaffold).IsTrue();
    }

    private Building AddFactory()
    {
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, BuildingIds.MetalFactory, _middle);
        _match.RunTicks(1);
        _match.TryGetBuilding(id, out Building? factory);
        return factory!;
    }

    private NeighbourhoodBar Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.NeighbourhoodBar;
    }
}
