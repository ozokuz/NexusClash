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
        Assert.True(match.TryValidateDestination(robot, point, out Vector3 sampled, out Vector3[]? path));
        match.StartAttackMove(robot, sampled, path);
    }

    [Fact]
    public void ItFightsWhatItMeetsOnTheWayThenCarriesOn()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-12f, 0f, 0f));
        EntityId worker = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(0f, 0f, 3f));
        match.SetAmmo(shooter, 24);

        StartAttackMove(match, shooter, new Vector3(12f, 0f, 0f));
        Assert.Equal(CombatOrder.AttackMoving, match.GetRobot(shooter).Combat!.Order);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetRobot(worker, out _), 20f));
        Assert.True(match.GetRobot(shooter).Position.X < 0f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(shooter).Combat!.Order == CombatOrder.Idle, 20f));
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
        match.SetAutoRearm(shooter, true);

        StartAttackMove(match, shooter, new Vector3(10f, 0f, 0f));
        TestMatches.RunTicks(match, 1);

        RobotState robot = match.GetRobot(shooter);
        Assert.Equal(CombatOrder.Rearming, robot.Combat!.Order);
        QueuedOrder next = Assert.Single(robot.Queue.Entries);
        Assert.Equal(RobotOrderKind.AttackMove, next.Kind);
        Assert.Equal(10f, next.Point.X, 0.5f);
    }
}
