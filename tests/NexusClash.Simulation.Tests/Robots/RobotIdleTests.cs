using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>
/// Idle: no Order, an empty Order queue, and not fighting, gathering, building, rearming or
/// recovering health at an HQ. A full-health Robot standing at the HQ is Idle.
/// </summary>
public sealed class RobotIdleTests
{
    private static readonly Vector3 _hq = new(-10f, 0f, -10f);

    [Fact]
    public void ADamagedRobotHealingAtTheHqIsNotIdleUntilItIsBackToFullHealth()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _hq);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _hq + new Vector3(4f, 0f, 0f));
        Assert.True(match.IsRobotIdle(worker));

        TestDamage.Deal(match, worker, 10);
        Assert.False(match.IsRobotIdle(worker));

        // The 5 s recovery delay plus 10 HP at 5 HP/s, with margin.
        TestMatches.RunTicks(match, 9 * TickRate.TicksPerSecond);
        RobotView view = RobotOf(match, worker);
        Assert.Equal(view.MaxHp, view.Hp);
        Assert.True(match.IsRobotIdle(worker));
    }

    [Fact]
    public void ADamagedRobotAwayFromTheHqIsIdle()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _hq);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(10f, 0f, 10f));
        TestDamage.Deal(match, worker, 10);
        Assert.True(match.GetRobot(worker).IsDamaged);

        Assert.True(match.IsRobotIdle(worker));
    }

    [Fact]
    public void AWorkerWhoseStationIsDestroyedBecomesIdle()
    {
        (Match match, EntityId worker, EntityId station) = WorkerAtItsStation();

        TestDamage.Destroy(match, station);
        TestMatches.RunTicks(match, 2);

        Assert.True(match.IsRobotIdle(worker));
    }

    [Fact]
    public void AWorkerKeepsItsStationWhileItIsDeconstructingAndAfterTheDeconstructIsCancelledButIdlesOnceItIsGone()
    {
        (Match match, EntityId worker, EntityId station) = WorkerAtItsStation();

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.IsRobotIdle(worker));
        Assert.NotEqual(GatheringPhase.Idle, RobotOf(match, worker).Detail!.Gathering);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Succeeded);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.IsRobotIdle(worker));
        Assert.NotEqual(GatheringPhase.Idle, RobotOf(match, worker).Detail!.Gathering);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(station, out _), 30f));
        TestMatches.RunTicks(match, 2);
        Assert.True(match.IsRobotIdle(worker));
    }

    [Fact]
    public void AnAttackMovingCombatRobotIsNotIdleEvenWhileItHaltsToFight()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 from = new(4f, 0f, 0f);
        EntityId attacker = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, from);
        match.SetAmmo(attacker, 10);
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, from + new Vector3(3f, 0f, 0f));
        Assert.True(match.IsRobotIdle(attacker));

        Assert.True(TestOrders.Move(match, SideId.Cyan, [attacker], from + new Vector3(-12f, 0f, 0f), MatchOrderKind.AttackMove).Succeeded);
        Assert.False(match.IsRobotIdle(attacker));

        // The enemy Worker is in weapon range, so the robot stops walking to fight it.
        TestMatches.RunTicks(match, 2);
        RobotView view = RobotOf(match, attacker);
        Assert.Equal(CombatOrder.AttackMoving, view.Detail!.CombatOrder);
        Assert.False(view.IsMoving);
        Assert.False(match.IsRobotIdle(attacker));
    }

    /// <summary>A Cyan Worker gathering for a finished Wood Station beside a Wood Deposit.</summary>
    private static (Match Match, EntityId Worker, EntityId Station) WorkerAtItsStation()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        match.AddDeposit(RawResourceType.Wood, new Vector3(-8f, 0f, 6f), 1000);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 4f));
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);
        TestMatches.RunTicks(match, 5);
        Assert.False(match.IsRobotIdle(worker));
        return (match, worker, station);
    }

    private static RobotView RobotOf(Match match, EntityId robot)
    {
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetRobot(robot, out RobotView view));
        return view;
    }
}
