using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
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

        Assert.Equal(CombatOrderRejection.None, match.Attack(shooter, worker));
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
        match.Attack(shooter, target);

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
        Match match = TestMatches.OnFlatGround();
        var sight = new Buildings.BuildingTestQueries();
        match.NodeQueries = sight;
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId friend = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(2f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        EntityId worker = friend;

        Assert.Equal(CombatOrderRejection.MagazineEmpty, match.Attack(shooter, enemy));
        match.SetAmmo(shooter, 5);
        Assert.Equal(CombatOrderRejection.FriendlyTarget, match.Attack(shooter, friend));
        Assert.Equal(CombatOrderRejection.InvalidTarget, match.Attack(shooter, new EntityId(999)));
        Assert.Equal(CombatOrderRejection.NotACombatRobot, match.Attack(worker, enemy));
        sight.Hidden.Add(enemy);
        Assert.Equal(CombatOrderRejection.TargetNotVisible, match.Attack(shooter, enemy));
    }

    [Fact]
    public void RunningOutOfAmmoWithoutAutoRearmStopsWithANoteAndDropsTheQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(6f, 0f, 0f));
        match.SetAmmo(shooter, 2);
        match.Attack(shooter, turret);
        match.GetRobot(shooter).Queue.Append(new QueuedOrder(RobotOrderKind.Move, new Vector3(-5f, 0f, 0f), EntityId.None, 0.5f));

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

        Assert.Equal(CombatOrderRejection.None, match.Rearm(shooter, EntityId.None));
        Assert.Equal(CombatOrder.Rearming, match.GetRobot(shooter).Combat!.Order);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Combat!.IsMagazineFull, 15f));
        Assert.Equal(6, CombatTestMatches.AmmoOf(match, SideId.Cyan));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(CombatOrder.Idle, match.GetRobot(shooter).Combat!.Order);
        Assert.Equal(CombatOrderRejection.MagazineFull, match.Rearm(shooter, EntityId.None));
    }

    [Fact]
    public void WithTooLittleAmmoItWaitsAtTheFactoryUntilMoreArrives()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 2.5f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 5);

        Assert.Equal(CombatOrderRejection.None, match.Rearm(shooter, factory));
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

        Assert.Equal(CombatOrderRejection.EnemyMunitionsFactory, match.Rearm(shooter, enemyFactory));
        Assert.Equal(CombatOrderRejection.MunitionsFactoryUnderConstruction, match.Rearm(shooter, site));
        Assert.Equal(CombatOrderRejection.NotAMunitionsFactory, match.Rearm(shooter, station));
        Assert.Equal(CombatOrderRejection.NoReachableMunitionsFactory, match.Rearm(shooter, EntityId.None));
    }

    [Fact]
    public void WithAutoRearmAnEmptyRobotRearmsThenGoesBackToItsTarget()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(-6f, 0f, 0f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(8f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 30);
        Assert.True(match.SetAutoRearm(shooter, true));

        Assert.Equal(CombatOrderRejection.None, match.Attack(shooter, turret));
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
        Assert.False(match.IsAutoFiring(shooter));

        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(-5f, 0f, 0f));
        Assert.True(match.IsAutoFiring(shooter));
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
        match.Attack(shooter, turret);

        match.Move([shooter], new Vector3(-6f, 0f, 0f));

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

        Assert.True(match.StartQueuedOrder(shooter, new QueuedOrder(RobotOrderKind.Rearm, Vector3.Zero, factory, 0.5f)));
        Assert.Equal(QueueRejection.None, match.Enqueue(shooter, new QueuedOrder(RobotOrderKind.Attack, Vector3.Zero, turret, 0.5f)));

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Combat!.Order == CombatOrder.Attacking, 5f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(turret).Hp < 300, 5f));
    }
}
