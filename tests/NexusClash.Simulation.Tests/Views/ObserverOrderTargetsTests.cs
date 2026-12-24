using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Views;

/// <summary>
/// What a viewer's <see cref="RobotDetail"/> and <see cref="TurretView"/> say a Robot or Turret
/// works on and whether it is Idle: the views decide and draw from these instead of the match.
/// </summary>
public sealed class ObserverOrderTargetsTests
{
    private static readonly Vector3 _west = new(-12f, 0f, 0f);

    [Fact]
    public void AWorkerOnAStationNamesItsStationAndDepositAndEndsWithALoopingOrder()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _west);
        EntityId deposit = match.AddDeposit(RawResourceType.Wood, _west + new Vector3(5f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _west + new Vector3(0f, 0f, 3f));
        match.Fog.Refresh();
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(worker, out RobotView idle));
        Assert.True(idle.Detail!.IsIdle);
        Assert.False(idle.Detail.EndsWithLoopingOrder);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(worker, out RobotView working));
        RobotDetail detail = working.Detail!;
        Assert.False(detail.IsIdle);
        Assert.True(detail.EndsWithLoopingOrder);
        Assert.False(detail.IsOneTimeDelivery);
        Assert.Equal(station, detail.Targets.Station);
        Assert.Equal(deposit, detail.Targets.Deposit);
        Assert.True(detail.Targets.Attack.IsNone);
    }

    [Fact]
    public void AnAttackTargetIsNamedOnlyWhileTheViewerSeesIt()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId raider = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _west);
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Runner, _west + new Vector3(4f, 0f, 0f));
        match.SetAmmo(raider, 10);
        match.Fog.Refresh();
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [raider], enemy).Succeeded);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(raider, out RobotView seen));
        Assert.Equal(enemy, seen.Detail!.Targets.Attack);

        Assert.True(TestOrders.Move(match, [enemy], new Vector3(14f, 0f, 14f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Fog.IsVisibleTo(SideId.Cyan, enemy), 5f));

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(raider, out RobotView hidden));
        Assert.Equal(CombatOrder.Attacking, hidden.Detail!.CombatOrder);
        Assert.True(hidden.Detail.Targets.Attack.IsNone);
        Assert.Equal(enemy, Observer.Observe(match, Viewer.Spectator).Robots[0].Detail!.Targets.Attack);
    }

    [Fact]
    public void ATurretNamesTheRobotItAimsAtToItsTeam()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 0, ore: 0, crystal: 0, metal: 0, ammo: 30));
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, Vector3.Zero);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 3f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f));
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(turret, out BuildingView idle));
        Assert.True(idle.Detail!.Turret!.TargetId.IsNone);

        TestMatches.RunTicks(match, 5);

        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(turret, out BuildingView aiming));
        Assert.Equal(enemy, aiming.Detail!.Turret!.TargetId);
        Assert.Equal(TestMatches.CombatRobot, aiming.Detail.Turret.Target);
    }
}
