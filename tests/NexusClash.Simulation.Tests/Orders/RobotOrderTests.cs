using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Each order for Robots: its refusals and the accepted path, all through <see cref="Match.Submit"/>.</summary>
public sealed class RobotOrderTests
{
    private static readonly Vector3 _from = new(-8f, 0f, -8f);
    private static readonly Vector3 _to = new(8f, 0f, 8f);

    [Fact]
    public void MoveAndAttackMoveSendEveryRobotAndRefuseEnemyRobots()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId a = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        EntityId b = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _from + new Vector3(1.5f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _to);

        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Move(match, SideId.Cyan, [a, enemy], _to).Rejection);
        OrderOutcome move = OrderTestMatches.Move(match, SideId.Cyan, [a, b], _to);
        Assert.True(move.Succeeded);
        Assert.Equal(2, move.Accepted);

        OrderOutcome attackMove = OrderTestMatches.Move(match, SideId.Cyan, [b], Vector3.Zero, MatchOrderKind.AttackMove);
        Assert.True(attackMove.Succeeded);
        Assert.Equal(CombatOrder.AttackMoving, match.GetRobot(b).Combat!.Order);
    }

    [Fact]
    public void WorkerOrdersNeedTheIssuersOwnStationOrSiteAndAWorker()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from);
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _from + new Vector3(2f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _to);
        EntityId finished = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-8f, 0f, 8f));

        Assert.Equal(OrderRejection.NotAStation, OrderTestMatches.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Submit(match, MatchOrderKind.DeliverCargo, SideId.Cyan, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.NotAWorker, OrderTestMatches.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [combat], station).Rejection);
        Assert.Equal(OrderRejection.NoCargo, OrderTestMatches.Submit(match, MatchOrderKind.DeliverCargo, SideId.Cyan, [worker], station).Rejection);
        Assert.Equal(OrderRejection.InvalidConstructionSite, OrderTestMatches.Submit(match, MatchOrderKind.Build, SideId.Cyan, [worker], new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Submit(match, MatchOrderKind.Build, SideId.Cyan, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.AlreadyComplete, OrderTestMatches.Submit(match, MatchOrderKind.Build, SideId.Cyan, [worker], finished).Rejection);

        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(8f, 0f, -8f), underConstruction: true);
        OrderOutcome build = OrderTestMatches.Submit(match, MatchOrderKind.Build, SideId.Cyan, [worker, combat], site);
        Assert.Equal(1, build.Accepted);
        Assert.Equal(1, build.Refused);
        Assert.Equal(OrderRejection.NotAWorker, build.Rejection);
        Assert.True(build.Applied);
    }

    [Fact]
    public void AttackNeedsAVisibleEnemyTarget()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, Vector3.Zero);
        EntityId friend = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(2f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        match.SetAmmo(shooter, 24);

        // An id nothing has reads as an enemy out of sight: the answer doesn't tell the two apart.
        Assert.Equal(OrderRejection.TargetNotVisible, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [shooter], new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.FriendlyTarget, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [shooter], friend).Rejection);
        match.PlaceRobot(enemy, new Vector3(15f, 0f, 15f), 0f);
        Assert.Equal(OrderRejection.TargetNotVisible, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [shooter], enemy).Rejection);
        match.PlaceRobot(enemy, new Vector3(4f, 0f, 0f), 0f);

        Assert.True(OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [shooter, friend], enemy).Succeeded);
        Assert.Equal(CombatTarget.Live(enemy), match.GetRobot(shooter).Combat!.Target);
    }

    [Fact]
    public void RearmNeedsTheIssuersOwnMunitionsFactoryAndACombatRobotWithRoom()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _from);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _from + new Vector3(2f, 0f, 0f));
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, Vector3.Zero);
        EntityId enemyFactory = match.AddBuilding(SideId.Orange, TestMatches.MunitionsFactory, _to);

        Assert.Equal(OrderRejection.NotAMunitionsFactory, OrderTestMatches.Submit(match, MatchOrderKind.Rearm, SideId.Cyan, [combat], new EntityId(99)).Rejection);
        Assert.Equal(OrderRejection.NotOwned, OrderTestMatches.Submit(match, MatchOrderKind.Rearm, SideId.Cyan, [combat], enemyFactory).Rejection);
        Assert.Equal(OrderRejection.NotACombatRobot, OrderTestMatches.Submit(match, MatchOrderKind.Rearm, SideId.Cyan, [worker], factory).Rejection);

        match.SetAmmo(combat, 1000);
        Assert.Equal(OrderRejection.MagazineFull, OrderTestMatches.Submit(match, MatchOrderKind.Rearm, SideId.Cyan, [combat], factory).Rejection);
        match.SetAmmo(combat, 0);
        Assert.True(OrderTestMatches.Submit(match, MatchOrderKind.Rearm, SideId.Cyan, [combat], factory).Succeeded);
        Assert.Equal(CombatOrder.Rearming, match.GetRobot(combat).Combat!.Order);
    }

    [Fact]
    public void AutoRearmIsForCombatRobotsOnly()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _from);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _to);

        Assert.Equal(OrderRejection.NotACombatRobot, TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [worker.Value], true)).Rejection);
        OrderOutcome mixed = TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [combat.Value, worker.Value], false));

        Assert.Equal((1, 1), (mixed.Accepted, mixed.Refused));
        Assert.False(match.GetRobot(combat).Combat!.AutoRearm);
    }
}
