using NexusClash.Simulation.Views;
using NexusClash.Simulation.Orders;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Attack-move: walk to the point, stop to fight the highest-priority visible enemy in range, then carry on.</summary>
public sealed class AttackMoveTests
{
    private static void StartAttackMove(Match match, EntityId robot, Vector3 point)
    {
        Assert.True(TestOrders.Move(match, [robot], point, MatchOrderKind.AttackMove).Succeeded);
    }

    [Fact]
    public void ItFightsWhatItMeetsOnTheWayThenCarriesOn()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-12f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(0f, 0f, 3f));
        match.SetAmmo(shooter, 24);

        StartAttackMove(match, shooter, new Vector3(12f, 0f, 0f));
        Assert.Equal(CombatOrder.AttackMoving, match.GetRobot(shooter).Weapon!.Order);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetRobot(worker, out _), 20f));
        Assert.True(match.GetRobot(shooter).Position.X < 0f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Weapon!.Order == CombatOrder.Idle, 20f));
        Assert.True(match.GetRobot(shooter).Position.X > 10f);
    }

    [Fact]
    public void ItPrefersCombatRobotsOverWorkers()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(2f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(0f, 0f, 6f));
        match.SetAmmo(shooter, 24);

        StartAttackMove(match, shooter, new Vector3(-10f, 0f, 0f));
        TestMatches.RunTicks(match, 1);

        Assert.Equal(80, match.GetRobot(worker).Hp);
        Assert.Equal(110, match.GetRobot(enemy).Hp);
    }

    [Fact]
    public void AnEmptyMagazineWithAutoRearmQueuesTheAttackMoveAfterRearming()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(-10f, 0f, -8f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-6f, 0f, 0f));
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(-2f, 0f, 0f));
        match.SetAmmo(shooter, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [shooter], true)).Succeeded);

        StartAttackMove(match, shooter, new Vector3(10f, 0f, 0f));
        TestMatches.RunTicks(match, 1);

        RobotState robot = match.GetRobot(shooter);
        Assert.Equal(CombatOrder.Rearming, robot.Weapon!.Order);
        QueuedOrder next = Assert.Single(robot.Queue.Entries);
        Assert.Equal(RobotOrderKind.AttackMove, next.Kind);
        Assert.Equal(10f, next.Point.X, 0.5f);
    }

    [Fact]
    public void AnAttackMoveOrderKillsWhatItMeetsByPriorityThenReachesThePointAndAWorkerOnlyWalks()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 at = new(4f, 0f, 0f);
        Vector3 point = new(-8f, 0f, 0f);
        // All four within weapon range at once, the lowest priority nearest: only priority decides the order.
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, at + new Vector3(0f, 0f, 4.5f));
        EntityId enemyWorker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, at + new Vector3(3f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, at + new Vector3(0f, 0f, -5f));
        EntityId enemyCombat = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, at + new Vector3(5.5f, 0f, 1f));
        TestDamage.DealAll(
            match,
            (enemyWorker, match.GetRobot(enemyWorker).Hp - 1),
            (enemyCombat, match.GetRobot(enemyCombat).Hp - 1),
            (station, match.GetBuilding(station).Hp - 1),
            (turret, match.GetBuilding(turret).Hp - 1));

        // The Robots come only now, so the attacker does not open fire while the Strikers work.
        EntityId attacker = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, at);
        match.SetAmmo(attacker, 24);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, at + new Vector3(-1.5f, 0f, 0f));

        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [attacker, worker], point, -1f, 0.5f));

        List<EntityId> deaths = new();
        bool workerAttacked = false;
        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            Assert.All(result.Outcomes, outcome => Assert.Equal(2, outcome.Accepted));
            deaths.AddRange(result.Events.OfType<EntityDestroyed>().Select(destroyed => destroyed.Entity));
            workerAttacked |= match.GetRobot(worker).Weapon!.Order == CombatOrder.Attacking;
            if (deaths.Count == 4 && match.GetRobot(attacker).Weapon!.Order == CombatOrder.Idle && !IsMoving(match, worker))
            {
                break;
            }
        }

        Assert.Equal([enemyCombat, turret, enemyWorker, station], deaths);
        Assert.True(Vector3.Distance(match.GetRobot(attacker).Position, point) <= 2.5f);
        Assert.True(Vector3.Distance(match.GetRobot(worker).Position, point) <= 2.5f);
        Assert.False(workerAttacked);
        Assert.Equal(match.GetRobot(worker).MaxHp, match.GetRobot(worker).Hp);
    }

    [Fact]
    public void WithoutAutoRearmAnAttackMoveStopsWhereItsMagazineEmptiesWithANote()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 at = new(-8f, 0f, 0f);
        Vector3 point = at + new Vector3(12f, 0f, 0f);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 100);
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, at + new Vector3(-6f, 0f, 6f));
        EntityId attacker = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, at);
        match.SetAmmo(attacker, 2);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, at + new Vector3(8f, 0f, 3f));

        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [attacker], point, -1f, 0.5f));
        List<TickEvent> events = new();
        bool wentToRearm = false;
        for (int tick = 0; tick < 25 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            Assert.All(result.Outcomes, outcome => Assert.True(outcome.Succeeded));
            events.AddRange(result.Events);
            wentToRearm |= match.GetRobot(attacker).Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
        }

        RobotState robot = match.GetRobot(attacker);
        Assert.Equal(0, robot.Weapon!.Ammo);
        Assert.Equal(2, events.OfType<EntityDamaged>().Count(damaged => damaged.Target == station && damaged.Source == attacker));
        Assert.False(wentToRearm);
        Assert.Equal(CombatOrder.Idle, robot.Weapon.Order);
        Assert.False(IsMoving(match, attacker));
        Assert.True(Vector3.Distance(robot.Position, point) > 2.5f);
        Assert.Contains(events.OfType<CombatStopped>(), stopped => stopped.Robot == attacker && stopped.Reason == CombatStop.MagazineEmpty);
    }

    private static bool IsMoving(Match match, EntityId robot) =>
        Observer.Observe(match, Viewer.Spectator).TryGetRobot(robot, out RobotView view) && view.IsMoving;
}
