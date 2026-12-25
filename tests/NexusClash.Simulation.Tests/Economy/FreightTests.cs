using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What Goods cost on their way to a store, and the way between the HQs that stays open. The Warehouse is 4 by 4 cells, the wood Station 3 by 3.</summary>
public sealed class FreightTests
{
    private const int Cargo = 5;

    /// <summary>The Station's west edge is on x = 8, 10 cells from the edge of a Warehouse at x = -4.</summary>
    private static readonly Vector3 _station = new(9.5f, 0f, 0.5f);

    [Fact]
    public void EveryLoadPaysForTheWayToTheNearestStore()
    {
        Match match = TestLand.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-4f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _station);

        // Ten cells at 20 hundredths for each ten.
        Assert.Equal(new Credits(Cargo * 20), CostOfALoad(match, station));

        // A site is no store yet, and somebody else's never is.
        EntityId near = match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(1f, 0f, 0f), underConstruction: true);
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(9f, 0f, 6f));
        Assert.Equal(new Credits(Cargo * 20), CostOfALoad(match, station));
        match.FinishConstruction(near);
        Assert.Equal(new Credits(Cargo * 10), CostOfALoad(match, station));
    }

    [Fact]
    public void ABuildingInTheWayMakesFreightDearerWithoutASearchForEachLoad()
    {
        Match match = TestLand.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-4f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _station);
        Credits free = CostOfALoad(match, station);

        // A wall between them, 12 cells long.
        for (int z = -4; z <= 4; z += 4)
        {
            match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(3f, 0f, z));
        }

        Credits round = CostOfALoad(match, station);
        int searches = match.WaySearches;
        Assert.True(round > free);
        Assert.Equal(round, CostOfALoad(match, station));
        Assert.Equal(round, CostOfALoad(match, station));
        Assert.Equal(searches, match.WaySearches);
    }

    [Fact]
    public void FreightIsPaidEvenBelowZeroAndTheGoodsAreThereAtOnce()
    {
        Match match = TestLand.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        match.BooksOf(SideId.Cyan)!.Owe(match.BooksOf(SideId.Cyan)!.Credits);
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-4f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _station);

        CostOfALoad(match, station);

        Assert.Equal(new Credits(Cargo * -20), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: Cargo), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void NobodyMayCloseTheLastWayBetweenTheHqs()
    {
        // Five Warehouses across a field 24 cells wide leave one gap of 4.
        Match match = TestLand.OnFlatGround(size: 24);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-9f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(9f, 0f, 0f));
        for (int z = -10; z <= 2; z += 4)
        {
            match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, z));
        }

        BuildPlacement gap = match.BuildGrid.Near(match.Definitions.GetBuilding(TestLand.Warehouse), new Vector3(0f, 0f, 10f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));
        Assert.Equal(PlacementRejection.None, match.CheckStake(SideId.Cyan, TestLand.Warehouse, gap).Rejection);

        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, 6f));

        Assert.Equal(PlacementRejection.ClosesLastWay, match.CheckStake(SideId.Cyan, TestLand.Warehouse, gap).Rejection);
        Assert.Equal(OrderRejection.ClosesLastWay, TestMatches.Place(match, SideId.Cyan, TestLand.Warehouse, gap).Rejection);
        Assert.Equal(PlacementRejection.None, match.CheckStake(SideId.Cyan, TestMatches.Station, match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.Station), new Vector3(0f, 0f, 9.5f))).Rejection);
    }

    /// <summary>The Host may switch Claims off, but the Freight stays.</summary>
    [Fact]
    public void TheLastWayStaysOpenWithoutClaimsToo()
    {
        MatchDefinitions from = TestLand.Definitions();
        Match match = TestLand.OnFlatGround(size: 24, definitions: from.With(modes: [.. from.Modes.Select(mode => mode.Economy == null ? mode : mode with { Economy = mode.Economy with { Land = null } })]));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-9f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(9f, 0f, 0f));
        for (int z = -10; z <= 6; z += 4)
        {
            match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, z));
        }

        BuildPlacement gap = match.BuildGrid.Near(match.Definitions.GetBuilding(TestLand.Warehouse), new Vector3(0f, 0f, 10f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 60));

        Assert.Equal(OrderRejection.ClosesLastWay, TestMatches.Place(match, SideId.Cyan, TestLand.Warehouse, gap).Rejection);
        Assert.Equal(PlacementRejection.ClosesLastWay, PlacementPreview.Check(
            Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestLand.Warehouse, gap).Rejection);
    }

    /// <summary>The Deposits closed the way already, so what is built on them closes none.</summary>
    [Fact]
    public void ABuildingMayBeStakedOnDepositsThatFillTheLastGap()
    {
        MatchDefinitions from = TestLand.Definitions();
        FactoryRecipeRecord onCrystal = new() { Id = new("test_on_deposit"), Factory = TestLand.Warehouse, Outputs = ShippedGoods.Of(metal: 1), CycleSeconds = 4f, OnDeposit = ShippedGoods.Crystal };
        Match match = TestLand.OnFlatGround(size: 24, definitions: from.With(recipes: [.. from.Recipes, onCrystal]));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-9f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(9f, 0f, 0f));
        for (int z = -10; z <= 6; z += 4)
        {
            match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, z));
        }

        match.AddDeposit(ShippedGoods.Crystal, new Vector3(0f, 0f, 9f), 100);
        match.AddDeposit(ShippedGoods.Crystal, new Vector3(0f, 0f, 11f), 100);
        BuildPlacement gap = match.BuildGrid.Near(match.Definitions.GetBuilding(TestLand.Warehouse), new Vector3(0f, 0f, 10f));

        Assert.Equal(PlacementRejection.None, match.CheckStake(SideId.Cyan, TestLand.Warehouse, gap).Rejection);
        Assert.Equal(PlacementRejection.None, PlacementPreview.Check(
            Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestLand.Warehouse, gap, PlacementPurpose.Stake).Rejection);
        Assert.Equal(PlacementRejection.None, match.CheckCell(SideId.Cyan, gap.GridX, gap.GridZ, TestLand.Warehouse));
    }

    /// <summary>What Cyan pays while a Worker unloads <see cref="Cargo"/> Wood at <paramref name="station"/>.</summary>
    private static Credits CostOfALoad(Match match, EntityId station)
    {
        SideId side = match.GetBuilding(station).Side;
        EntityId worker = match.SpawnUnit(side, TestMatches.Worker, match.GetBuilding(station).Position + new Vector3(0f, 0f, 2.2f));
        match.SetWorkerCargo(worker, ShippedGoods.Wood, Cargo);
        Credits before = TestLand.CreditsOf(match, side);
        Assert.True(TestOrders.For(match, MatchOrderKind.DeliverCargo, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(worker), 10f));
        return before - TestLand.CreditsOf(match, side);
    }
}
