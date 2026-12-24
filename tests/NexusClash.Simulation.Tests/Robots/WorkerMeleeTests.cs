using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>
/// Worker melee: a Worker hits only what it is ordered to, 5 damage a second within 1.25 m of the
/// target's edge and no Ammo, keeps its cargo, and drops the attack when the target dies or leaves sight.
/// </summary>
public sealed class WorkerMeleeTests
{
    private static readonly Vector3 _base = new(-8f, 0f, -8f);

    private static OrderOutcome Attack(Match match, EntityId worker, EntityId target) =>
        TestOrders.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [worker], target);

    [Fact]
    public void AWorkerNeverAttacksWhatItWasNotOrderedTo()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _base);
        EntityId enemyWorker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _base + new Vector3(1f, 0f, 0f));
        EntityId enemyCombat = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, _base + new Vector3(0f, 0f, 1f));
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, _base + new Vector3(0f, 0f, 5f));

        TestMatches.RunTicks(match, (int)(1.5f / TickRate.TickSeconds));

        Assert.Equal(CombatOrder.Idle, match.GetRobot(worker).Weapon!.Order);
        Assert.Equal(80, match.GetRobot(enemyWorker).Hp);
        Assert.Equal(match.GetRobot(enemyCombat).MaxHp, match.GetRobot(enemyCombat).Hp);
        Assert.Equal(match.GetBuilding(enemyStation).MaxHp, match.GetBuilding(enemyStation).Hp);
    }

    [Fact]
    public void BeingHitDoesNotStopAGatheringWorkerAndRefusedAttacksKeepItsJob()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _base + new Vector3(-4f, 0f, 0f));
        match.AddDeposit(RawResourceType.Wood, _base + new Vector3(2f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _base);
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.Gathering, 10f));

        TestDamage.Deal(match, worker, 15);
        TestMatches.RunTicks(match, 3);
        Assert.Equal(GatheringPhase.Gathering, match.GetRobot(worker).Gathering!.Phase);

        EntityId hidden = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(14f, 0f, 14f));
        TestMatches.RunTicks(match, 1);
        Assert.False(Attack(match, worker, station).Succeeded);
        Assert.False(Attack(match, worker, hidden).Succeeded);

        GatheringState job = match.GetRobot(worker).Gathering!;
        Assert.Equal(GatheringPhase.Gathering, job.Phase);
        Assert.Equal(station, job.Station);
    }

    [Fact]
    public void AnAttackKeepsTheCargoAndHitsForFiveEverySecondWithoutAmmo()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _base);
        match.SetWorkerCargo(worker, RawResourceType.Wood, 6);
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _base + new Vector3(1.5f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        int ammo = TestMatches.GoodsOf(match, SideId.Cyan).Ammo;

        Assert.True(Attack(match, worker, target).Succeeded);
        GatheringState job = match.GetRobot(worker).Gathering!;
        Assert.Equal(CombatOrder.Attacking, match.GetRobot(worker).Weapon!.Order);
        Assert.Equal(6, job.CargoAmount);
        Assert.Equal(75, match.GetRobot(target).Hp);

        TestMatches.RunTicks(match, (int)(0.5f / TickRate.TickSeconds));
        Assert.Equal(75, match.GetRobot(target).Hp);
        TestMatches.RunTicks(match, (int)(0.6f / TickRate.TickSeconds));
        Assert.Equal(70, match.GetRobot(target).Hp);
        Assert.Equal(ammo, TestMatches.GoodsOf(match, SideId.Cyan).Ammo);

        TestDamage.Destroy(match, target);
        TestMatches.RunTicks(match, 2);
        job = match.GetRobot(worker).Gathering!;
        Assert.Equal(CombatOrder.Idle, match.GetRobot(worker).Weapon!.Order);
        Assert.False(match.GetRobot(worker).Weapon!.Target.IsLive);
        Assert.Equal(6, job.CargoAmount);
    }

    [Fact]
    public void ATargetLeavingSightEndsTheAttack()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, _base);
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Runner, _base + new Vector3(4f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        Assert.True(Attack(match, worker, target).Succeeded);

        Assert.True(TestOrders.Move(match, [target], new Vector3(14f, 0f, 14f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Fog.IsVisibleTo(SideId.Cyan, target), 5f));
        TestMatches.RunTicks(match, 2);

        Assert.Equal(CombatOrder.Idle, match.GetRobot(worker).Weapon!.Order);
    }

    [Fact]
    public void AWorkerHitsASiteAndAnHqAndItsBlowOnTheLastHqWins()
    {
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 7), TestMatches.Definitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(64, 64)));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-20f, 0f, 0f));
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(10f, 0f, 0f));
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 8f), underConstruction: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 5.5f));
        TestMatches.RunTicks(match, 1);

        int siteHp = match.GetBuilding(site).Hp;
        Assert.True(Attack(match, worker, site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(site).Hp == siteHp - 5, 3f));

        int hqHp = match.GetBuilding(hq).Hp;
        Assert.True(Attack(match, worker, hq).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(hq).Hp == hqHp - 5, 10f));

        // The Worker steps away while a Striker takes the HQ down to its last 5 HP, then comes back for the blow.
        Assert.True(TestOrders.Move(match, [worker], new Vector3(0f, 0f, 2f)).Succeeded);
        TestDamage.Deal(match, hq, match.GetBuilding(hq).Hp - 5, from: new Vector3(10f, 0f, -5f));
        Assert.Equal(5, match.GetBuilding(hq).Hp);
        Assert.True(Attack(match, worker, hq).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Outcome.IsOver, 5f));
        Assert.Contains(match.Robots, robot => robot.Id == worker);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan), match.Outcome.WinningTeam);
    }
}
