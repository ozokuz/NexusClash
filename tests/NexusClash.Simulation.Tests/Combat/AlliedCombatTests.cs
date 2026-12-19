using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>
/// In a 2v2 match "enemy" means "on another Team": Combat robots and Turrets fire only at the other
/// Team, and Attack orders on an ally are refused like those on the own Side.
/// </summary>
public sealed class AlliedCombatTests
{
    private static readonly Vector3 _at = new(-4f, 0f, 0f);

    [Fact]
    public void CombatRobotsFireAtTheOtherTeamAndNeverAtAnAlly()
    {
        Match match = TestMatches.OnFlatGround(format: MatchFormat.TwoVsTwo);
        EntityId cyan = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _at);
        match.SetAmmo(cyan, 10);
        EntityId ally = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, _at + new Vector3(3f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Lime, TestMatches.CombatRobot, _at + new Vector3(6.5f, 0f, 0f));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 2);

        Assert.DoesNotContain(events.OfType<EntityDamaged>(), damaged => damaged.Target == ally);
        Assert.Contains(events.OfType<EntityDamaged>(), damaged => damaged.Target == enemy && damaged.Source == cyan);
    }

    [Fact]
    public void TurretsFireAtTheOtherTeamAndNeverAtAnAlly()
    {
        Match match = TestMatches.OnFlatGround(format: MatchFormat.TwoVsTwo);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 10);
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, _at);
        EntityId ally = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _at + new Vector3(3.5f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Lime, TestMatches.Worker, _at + new Vector3(6f, 0f, 0f));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 2);

        Assert.DoesNotContain(events.OfType<EntityDamaged>(), damaged => damaged.Target == ally);
        Assert.Contains(events.OfType<EntityDamaged>(), damaged => damaged.Target == enemy && damaged.Source == turret);
    }

    [Fact]
    public void AttackOrdersOnAnAllyAreRefused()
    {
        Match match = TestMatches.OnFlatGround(format: MatchFormat.TwoVsTwo);
        EntityId cyan = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _at);
        match.SetAmmo(cyan, 10);
        EntityId allyRobot = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _at + new Vector3(3f, 0f, 0f));
        EntityId allyHq = match.AddBuilding(SideId.Orange, TestMatches.Hq, _at + new Vector3(0f, 0f, 8f));
        EntityId enemy = match.SpawnRobot(SideId.Magenta, TestMatches.Worker, _at + new Vector3(-3f, 0f, 0f));

        Assert.Equal(OrderRejection.FriendlyTarget, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [cyan], allyRobot).Rejection);
        Assert.Equal(OrderRejection.FriendlyTarget, OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [cyan], allyHq).Rejection);
        Assert.True(OrderTestMatches.Submit(match, MatchOrderKind.Attack, SideId.Cyan, [cyan], enemy).Succeeded);
    }
}
