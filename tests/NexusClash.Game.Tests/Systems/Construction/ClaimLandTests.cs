using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Stakes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>What the player clicks to claim land and to sell what stands on it, in a match with Claims.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ClaimLandTests
{
    private static readonly DefinitionId _warehouse = new("warehouse");

    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ABuildingIsStakedWithOneClickAndPlacedOnTheStakeWithAnother()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        MatchStaging.SetGoods(match, match.LocalSide, default);
        BuildingPlacementController placement = nav.PlacementController;
        ClaimStakeViews drawn = UiTestHelper.FindAllOfType<ClaimStakeViews>(nav).Single();
        Vector3 spot = LandStaging.FindSpot(match, match.LocalSide, _warehouse, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))!.Value.PlacementPosition;

        placement.BeginPlacement(_warehouse);
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        AssertThat(placement.SetsStake).IsTrue();
        AssertThat(placement.TryConfirmPlacementAt(spot, Vector2.Zero)).IsTrue();
        RunUntil(match, () => drawn.Stakes.Count == 1);
        AssertThat(placement.IsPlacing).IsFalse();

        MatchStaging.SetGoods(match, match.LocalSide, match.Config.GetBuildingCost(_warehouse));
        placement.BeginPlacement(_warehouse);
        placement.UpdatePreviewAt(spot, Vector2.Zero);
        AssertThat(placement.SetsStake).IsFalse();
        AssertThat(placement.TryConfirmPlacementAt(spot, Vector2.Zero)).IsTrue();
        match.RunTicks(1);
        AssertThat(match.GetBuildings(match.LocalSide).Count(building => building.Type == _warehouse)).IsEqual(1);
        AssertThat(drawn.Stakes.Count).IsEqual(0);
    }

    [TestCase]
    public void ASoldBuildingIsDrawnAsItsNewOwners()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        MatchStaging.SetGoods(match, match.LocalSide, match.Config.GetBuildingCost(_warehouse));
        Building sold = LandStaging.Stake(match, match.LocalSide, _warehouse, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))!;
        MatchStaging.FinishConstruction(sold);
        match.RunTicks(1);
        LandBar bar = UiTestHelper.FindAllOfType<LandBar>(nav).Single();

        nav.PlayerInput.Selection.SelectSingleBuilding(sold);
        AssertThat(bar.IsShown).IsTrue();
        while (bar.Price > 200)
        {
            bar.OnLowerPressed();
        }

        bar.OfferButton.InvokeClick();
        match.RunTicks(1);
        AssertThat(UiTestHelper.FindAllOfType<ClaimStakeViews>(nav).Single().Prices.ContainsKey(sold.Id)).IsTrue();
        OrderRejection? refusal = null;
        match.Submit(SideId.Orange, MatchOrder.BuyBuilding(SideId.Orange, sold.Id, bar.Price), outcome => refusal = outcome.Rejection);
        match.RunTicks(1);
        AssertThat(refusal).IsEqual(OrderRejection.None);

        AssertThat(match.TryGetBuilding(sold.Id, out Building? bought)).IsTrue();
        AssertThat(bought!.Side).IsEqual(SideId.Orange);
        AssertThat(match.GetBuildings(SideId.Orange).Contains(bought)).IsTrue();
        AssertThat(match.GetBuildings(match.LocalSide).Any(building => building.Type == _warehouse)).IsFalse();
    }

    private NavSceneRoot Start()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("short_economy")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        return nav;
    }

    private static void RunUntil(MatchController match, System.Func<bool> isDone)
    {
        for (int tick = 0; tick < 1200 && !isDone(); tick++)
        {
            match.RunTicks(1);
        }

        AssertThat(isDone()).IsTrue();
    }
}
