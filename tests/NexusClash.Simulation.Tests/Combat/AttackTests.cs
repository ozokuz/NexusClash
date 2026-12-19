using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Attack Orders, Magazines, Rearming at a Munitions Factory and Auto-rearm.</summary>
public sealed class AttackTests
{
    [Fact]
    public void AnAttackKillsItsTargetAndKeepsItNamedAsDestroyed()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        match.SetAmmo(shooter, 24);

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], worker).Succeeded);
        Assert.Equal(CombatTarget.Live(worker), match.GetRobot(shooter).Combat!.Target);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetRobot(worker, out _), 15f));
        CombatState combat = match.GetRobot(shooter).Combat!;
        Assert.Equal(new CombatTarget(worker, TargetStatus.Destroyed), combat.Target);
        Assert.NotEqual(CombatTarget.None, combat.Target);
        Assert.Equal(CombatOrder.Idle, combat.Order);
        Assert.Equal(24 - 8, combat.Ammo);
    }

    [Fact]
    public void ShotsAreEventsWithTheirTickPlaceAndSide()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        match.SetAmmo(shooter, 24);
        match.Submit(SideId.Cyan, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Cyan, [shooter], target));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 3);

        ShotFired shot = Assert.Single(events.OfType<ShotFired>());
        Assert.Equal(0, shot.Tick);
        Assert.Equal(SideId.Cyan, shot.Side);
        Assert.Equal(shooter, shot.Shooter);
        Assert.Equal(target, shot.Target);
        Assert.True(shot.Hit);
        Assert.Equal(1.24f, shot.Position.Y, 3);
        EntityDamaged damaged = Assert.Single(events.OfType<EntityDamaged>());
        Assert.Equal(new EntityDamaged(0, SideId.Orange, match.GetRobot(target).Position, target, shooter, 10, 70), damaged);
    }

    [Fact]
    public void FriendlyEmptyAndHiddenTargetsAreRefused()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId friend = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(2f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        EntityId farEnemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(15f, 0f, 15f));

        Assert.Equal(OrderRejection.MagazineEmpty, Attack(match, shooter, enemy));
        match.SetAmmo(shooter, 5);
        Assert.Equal(OrderRejection.FriendlyTarget, Attack(match, shooter, friend));
        // An id nothing has is refused as a hidden one, so the answer never tells what the fog hides.
        Assert.Equal(OrderRejection.TargetNotVisible, Attack(match, shooter, new EntityId(999)));
        Assert.Equal(OrderRejection.TargetNotVisible, Attack(match, shooter, farEnemy));
    }

    [Fact]
    public void RunningOutOfAmmoWithoutAutoRearmStopsWithANoteAndDropsTheQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(6f, 0f, 0f));
        match.SetAmmo(shooter, 2);
        TestOrders.For(match, MatchOrderKind.Attack, [shooter], turret);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [shooter], point: new Vector3(-5f, 0f, 0f)).Succeeded);
        Assert.Equal(1, match.GetRobot(shooter).Queue.Count);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 3 * TickRate.TicksPerSecond);

        CombatState combat = match.GetRobot(shooter).Combat!;
        Assert.Equal(0, combat.Ammo);
        Assert.Equal(CombatOrder.Idle, combat.Order);
        Assert.Equal(CombatStop.MagazineEmpty, combat.Stop);
        Assert.Equal(0, match.GetRobot(shooter).Queue.Count);
        Assert.Equal(300 - 20, match.GetBuilding(turret).Hp);
        Assert.Contains(events.OfType<CombatStopped>(), e => e.Robot == shooter && e.Reason == CombatStop.MagazineEmpty);
    }

    [Fact]
    public void ARearmOrderFillsTheMagazineFromTheSidesAmmoAtAMunitionsFactory()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 8f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, -4f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 30);

        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [shooter]).Succeeded);
        Assert.Equal(CombatOrder.Rearming, match.GetRobot(shooter).Combat!.Order);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Combat!.IsMagazineFull, 15f));
        Assert.Equal(6, CombatTestMatches.AmmoOf(match, SideId.Cyan));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(CombatOrder.Idle, match.GetRobot(shooter).Combat!.Order);
        Assert.Equal(OrderRejection.MagazineFull, TestOrders.For(match, MatchOrderKind.Rearm, [shooter]).Rejection);
    }

    [Fact]
    public void WithTooLittleAmmoItWaitsAtTheFactoryUntilMoreArrives()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 2.5f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 5);

        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [shooter], factory).Succeeded);
        CombatState combat = match.GetRobot(shooter).Combat!;
        Assert.Equal(5, combat.Ammo);
        Assert.Equal(CombatOrder.WaitingForAmmo, combat.Order);
        Assert.Equal(CombatStop.WaitingForAmmo, combat.Stop);

        CombatTestMatches.AddAmmo(match, SideId.Cyan, 50);
        TestMatches.RunTicks(match, 1);
        Assert.True(combat.IsMagazineFull);
        Assert.Equal(CombatOrder.Idle, combat.Order);
        Assert.Equal(CombatStop.None, combat.Stop);
    }

    [Fact]
    public void RearmRefusesEnemyAndUnfinishedFactories()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId enemyFactory = match.AddBuilding(SideId.Orange, TestMatches.MunitionsFactory, new Vector3(6f, 0f, 6f));
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(-6f, 0f, 6f), underConstruction: true);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-6f, 0f, -6f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));

        Assert.Equal(OrderRejection.NotOwned, Rearm(match, shooter, enemyFactory));
        Assert.Equal(OrderRejection.MunitionsFactoryUnderConstruction, Rearm(match, shooter, site));
        Assert.Equal(OrderRejection.NotAMunitionsFactory, Rearm(match, shooter, station));
        Assert.Equal(OrderRejection.NoReachableMunitionsFactory, Rearm(match, shooter, EntityId.None));
    }

    [Fact]
    public void WithAutoRearmAnEmptyRobotRearmsThenGoesBackToItsTarget()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(-6f, 0f, 0f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(8f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 30);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [shooter], true)).Succeeded);

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], turret).Succeeded);
        CombatState combat = match.GetRobot(shooter).Combat!;
        Assert.Equal(CombatOrder.Rearming, combat.Order);
        Assert.Equal(turret, combat.ResumeTarget);

        Assert.True(TestMatches.RunUntil(match, () => combat.Order == CombatOrder.Attacking, 15f));
        Assert.Equal(CombatTarget.Live(turret), combat.Target);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(turret).Hp < 300, 15f));
    }

    [Fact]
    public void AnIdleCombatRobotFiresAtEnemyCombatRobotsInRangeButNotAtWorkers()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(3f, 0f, 0f));
        match.SetAmmo(shooter, 10);

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(80, match.GetRobot(worker).Hp);
        Assert.True(match.IsRobotIdle(shooter));

        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(-5f, 0f, 0f));
        Assert.False(match.IsRobotIdle(shooter));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(110, match.GetRobot(enemy).Hp);
        Assert.Equal(9, match.GetRobot(shooter).Combat!.Ammo);
    }

    [Fact]
    public void AMoveOrderCancelsTheAttack()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(5f, 0f, 0f));
        match.SetAmmo(shooter, 10);
        TestOrders.For(match, MatchOrderKind.Attack, [shooter], turret);

        Assert.True(TestOrders.Move(match, [shooter], new Vector3(-6f, 0f, 0f)).Succeeded);

        CombatState combat = match.GetRobot(shooter).Combat!;
        Assert.Equal(CombatOrder.Moving, combat.Order);
        Assert.Equal(CombatTarget.None, combat.Target);
        Assert.True(TestMatches.RunUntil(match, () => combat.Order == CombatOrder.Idle, 10f));
    }

    [Fact]
    public void QueuedAttackAndRearmOrdersRunInTheMatch()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 3f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(6f, 0f, -2f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 24);

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Rearm, [shooter], factory).Succeeded);
        Assert.Equal(CombatOrder.Rearming, match.GetRobot(shooter).Combat!.Order);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Attack, [shooter], turret).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Combat!.Order == CombatOrder.Attacking, 5f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(turret).Hp < 300, 5f));
    }

    private static OrderRejection Attack(Match match, EntityId shooter, EntityId target) =>
        TestOrders.For(match, MatchOrderKind.Attack, [shooter], target).Rejection;

    private static OrderRejection Rearm(Match match, EntityId shooter, EntityId factory) =>
        TestOrders.For(match, MatchOrderKind.Rearm, [shooter], factory).Rejection;
}
