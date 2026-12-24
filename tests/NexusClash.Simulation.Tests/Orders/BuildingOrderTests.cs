using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Placement, factory and removal orders: their refusals and the accepted path, all through <see cref="Match.Submit"/>.</summary>
public sealed class BuildingOrderTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Fact]
    public void PlacementRefusesUnknownTypesAndWhatTheSideCantAfford()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(10, 0));

        Assert.Equal(OrderRejection.InvalidBuildingType, TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, new DefinitionId("no_such_building"), new BuildPlacement(20, 20))).Rejection);
        Assert.Equal(OrderRejection.NotAffordable, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open).Rejection);
        Assert.Equal(OrderRejection.OutOfBounds, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new Vector3(500f, 0f, 0f)).Rejection);

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(100, 0));
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open);
        Assert.True(placed.Succeeded);
        Assert.True(match.GetBuilding(placed.Created).IsUnderConstruction);
    }

    [Fact]
    public void ProductionBuildingOrdersNeedTheIssuersOwnOperationalProductionBuilding()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(100, 0));
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _open);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f), underConstruction: true);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-6f, 0f, 6f));
        EntityId enemy = match.AddBuilding(SideId.Orange, TestMatches.RobotFactory, new Vector3(6f, 0f, -6f));

        Assert.Equal(OrderRejection.InvalidTarget, TestOrders.OnBuilding(match, MatchOrderKind.EnqueueUnit, SideId.Cyan, new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.EnqueueUnit, SideId.Cyan, enemy).Rejection);
        Assert.Equal(OrderRejection.NotAProductionBuilding, TestOrders.OnBuilding(match, MatchOrderKind.EnqueueUnit, SideId.Cyan, station).Rejection);
        Assert.Equal(OrderRejection.NotOperational, TestOrders.OnBuilding(match, MatchOrderKind.EnqueueUnit, SideId.Cyan, site).Rejection);
        Assert.Equal(OrderRejection.InvalidUnitType, TestOrders.OnBuilding(match, MatchOrderKind.EnqueueUnit, SideId.Cyan, factory).Rejection);
        Assert.Equal(OrderRejection.InvalidUnitType, TestOrders.Enqueue(match, SideId.Cyan, factory, new DefinitionId("no_such_unit")).Rejection);
        Assert.Equal(OrderRejection.InvalidWaitingIndex, TestOrders.OnBuilding(match, MatchOrderKind.CancelWaitingUnit, SideId.Cyan, factory, 0).Rejection);

        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelWaitingUnit, SideId.Cyan, factory, 0).Succeeded);
        Assert.Empty(match.GetBuilding(factory).ProductionBuilding!.Waiting);

        Assert.Equal(OrderRejection.AlreadySet, TestOrders.OnBuilding(match, MatchOrderKind.PauseProductionBuilding, SideId.Cyan, factory, 0).Rejection);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.PauseProductionBuilding, SideId.Cyan, factory, 1).Succeeded);
        Assert.True(match.GetBuilding(factory).ProductionBuilding!.IsPaused);
    }

    [Fact]
    public void AutomaticFactoryPauseNeedsAnAutomaticFactory()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId metal = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, _open);
        EntityId units = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f));

        Assert.Equal(OrderRejection.NotAFactory, TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, SideId.Cyan, units, 1).Rejection);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, SideId.Cyan, metal, 1).Succeeded);
        Assert.True(match.GetBuilding(metal).AutomaticFactory!.IsPaused);
    }

    [Fact]
    public void DeconstructAndCancelFollowTheRemovalRules()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        EntityId enemy = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(-6f, 0f, 6f));

        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, enemy).Rejection);
        Assert.Equal(OrderRejection.HqNeedsAnotherHq, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, hq).Rejection);
        Assert.Equal(OrderRejection.NotDeconstructing, TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Rejection);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.Equal(OrderRejection.AlreadyDeconstructing, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Rejection);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Succeeded);

        TestDamage.Deal(match, station, 1);
        Assert.Equal(OrderRejection.UnderAttack, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Rejection);
    }

    [Fact]
    public void DemolishDestroysAnythingButAnHq()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        Assert.Equal(OrderRejection.CannotDemolishHq, TestOrders.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, hq).Rejection);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, station).Succeeded);
        Assert.False(match.TryGetBuilding(station, out _));
        Assert.Equal(OrderRejection.InvalidTarget, TestOrders.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, station).Rejection);
    }

    [Fact]
    public void DemolishIsRefusedUnderAttackUntilTheWindowCloses()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, _open);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        TestDamage.Deal(match, turret, 1);

        Assert.Equal(OrderRejection.UnderAttack, TestOrders.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, turret).Rejection);
        Assert.True(match.GetBuilding(turret).IsAlive);

        TestMatches.RunTicks(match, (5 * TickRate.TicksPerSecond) + 2);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, turret).Succeeded);
        Assert.False(match.TryGetBuilding(turret, out _));
        Assert.Equal(before, TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void WhatDependsOnADeconstructedBuildingLetsGo()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-8f, 0f, 6f), 100);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(8f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 4f));
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);
        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.Equal(2, CapCount(match));

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, factory).Succeeded);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.False(view.TryGetBuilding(station, out _));
        Assert.False(view.TryGetBuilding(factory, out _));
        Assert.True(view.TryGetUnit(worker, out UnitView unit));
        Assert.Equal(GatheringPhase.Idle, unit.Detail!.Gathering);
        Assert.Equal(UnitActivityKind.Idle, unit.Detail.Activity.Kind);
        Assert.Equal(1, CapCount(match));
    }

    /// <summary>What counts against Cyan's Unit cap, as Cyan sees it: its live Units and the builds holding a slot.</summary>
    private static int CapCount(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).SideOf(SideId.Cyan)!.UnitCount!.Value;
}
