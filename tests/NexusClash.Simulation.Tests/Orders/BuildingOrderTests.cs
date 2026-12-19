using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Placement, factory and removal orders: their refusals and the accepted path, all through <see cref="Match.Submit"/>.</summary>
public sealed class BuildingOrderTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Fact]
    public void PlacementRefusesUnknownTypesAndWhatTheSideCantAfford()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, new GoodAmounts(10, 0));

        Assert.Equal(OrderRejection.InvalidBuildingType, TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, new DefinitionId("no_such_building"), _open)).Rejection);
        Assert.Equal(OrderRejection.NotAffordable, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open).Rejection);
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new Vector3(500f, 0f, 0f)).Rejection);

        TestMatches.SetGoods(match, SideId.Cyan, new GoodAmounts(100, 0));
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open);
        Assert.True(placed.Succeeded);
        Assert.True(match.GetBuilding(placed.Created).IsUnderConstruction);
    }

    [Fact]
    public void RobotFactoryOrdersNeedTheIssuersOwnOperationalRobotFactory()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, new GoodAmounts(100, 0));
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _open);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f), underConstruction: true);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-6f, 0f, 6f));
        EntityId enemy = match.AddBuilding(SideId.Orange, TestMatches.RobotFactory, new Vector3(6f, 0f, -6f));

        Assert.Equal(OrderRejection.InvalidTarget, OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, enemy).Rejection);
        Assert.Equal(OrderRejection.NotARobotFactory, OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, station).Rejection);
        Assert.Equal(OrderRejection.NotOperational, OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, site).Rejection);
        Assert.Equal(OrderRejection.InvalidRobotType, OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, factory).Rejection);
        Assert.Equal(OrderRejection.InvalidRobotType, OrderTestMatches.Enqueue(match, SideId.Cyan, factory, new DefinitionId("no_such_robot")).Rejection);
        Assert.Equal(OrderRejection.InvalidWaitingIndex, OrderTestMatches.OnBuilding(match, MatchOrderKind.CancelWaitingRobot, SideId.Cyan, factory, 0).Rejection);

        Assert.True(OrderTestMatches.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.True(OrderTestMatches.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker).Succeeded);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.CancelWaitingRobot, SideId.Cyan, factory, 0).Succeeded);
        Assert.Empty(match.GetBuilding(factory).RobotFactory!.Waiting);

        Assert.Equal(OrderRejection.AlreadySet, OrderTestMatches.OnBuilding(match, MatchOrderKind.PauseRobotFactory, SideId.Cyan, factory, 0).Rejection);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.PauseRobotFactory, SideId.Cyan, factory, 1).Succeeded);
        Assert.True(match.GetBuilding(factory).RobotFactory!.IsPaused);
    }

    [Fact]
    public void AutomaticFactoryPauseNeedsAnAutomaticFactory()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId metal = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, _open);
        EntityId robots = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f));

        Assert.Equal(OrderRejection.NotAFactory, OrderTestMatches.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, SideId.Cyan, robots, 1).Rejection);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, SideId.Cyan, metal, 1).Succeeded);
        Assert.True(match.GetBuilding(metal).AutomaticFactory!.IsPaused);
    }

    [Fact]
    public void DeconstructAndCancelFollowTheRemovalRules()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        EntityId enemy = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(-6f, 0f, 6f));

        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, enemy).Rejection);
        Assert.Equal(OrderRejection.HqNeedsAnotherHq, OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, hq).Rejection);
        Assert.Equal(OrderRejection.NotDeconstructing, OrderTestMatches.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Rejection);

        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.Equal(OrderRejection.AlreadyDeconstructing, OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Rejection);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Succeeded);

        match.DamageBuilding(station, 1);
        Assert.Equal(OrderRejection.UnderAttack, OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Rejection);
    }

    [Fact]
    public void DemolishDestroysAnythingButAnHq()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-8f, 0f, -8f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);

        Assert.Equal(OrderRejection.CannotDemolishHq, OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, hq).Rejection);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, station).Succeeded);
        Assert.False(match.TryGetBuilding(station, out _));
        Assert.Equal(OrderRejection.InvalidTarget, OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, station).Rejection);
    }

    [Fact]
    public void DemolishIsRefusedUnderAttackUntilTheWindowCloses()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, _open);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        match.DamageBuilding(turret, 1);

        Assert.Equal(OrderRejection.UnderAttack, OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, turret).Rejection);
        Assert.True(match.GetBuilding(turret).IsAlive);

        TestMatches.RunTicks(match, (5 * TickRate.TicksPerSecond) + 2);

        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.Demolish, SideId.Cyan, turret).Succeeded);
        Assert.False(match.TryGetBuilding(turret, out _));
        Assert.Equal(before, TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void WhatDependsOnADeconstructedBuildingLetsGo()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, new GoodAmounts(500, 500));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        match.AddDeposit(RawResourceType.Wood, new Vector3(-8f, 0f, 6f), 100);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(8f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 4f));
        Assert.True(OrderTestMatches.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, factory, 0).Succeeded);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.EnqueueRobot, SideId.Cyan, factory, 0).Succeeded);
        Assert.Equal(2, CapCount(match));

        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.True(OrderTestMatches.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, factory).Succeeded);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.False(view.TryGetBuilding(station, out _));
        Assert.False(view.TryGetBuilding(factory, out _));
        Assert.True(view.TryGetRobot(worker, out RobotView robot));
        Assert.Equal(WorkerState.Idle, robot.Detail!.WorkerState);
        Assert.Equal(RobotActivityKind.Idle, robot.Detail.Activity.Kind);
        Assert.Equal(1, CapCount(match));
    }

    /// <summary>What counts against Cyan's Robot cap, as Cyan sees it: its live Robots and the builds holding a slot.</summary>
    private static int CapCount(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).SideOf(SideId.Cyan)!.RobotCount!.Value;
}
