using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Dead entities stay in the match, skipped by targeting, until the tick's one removal point after movement.</summary>
public sealed class RemovalTests
{
    [Fact]
    public void ARobotKilledInTheSidePhaseLeavesOnlyAtTheEndOfTheMovementPhase()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(4f, 0f, 0f));
        TestDamage.Deal(match, target, 115, from: new Vector3(4f, 0f, 5f));
        match.SetAmmo(shooter, 5);

        List<TickEvent> events = [.. match.Step().Events];

        Assert.False(match.TryGetRobot(target, out _));
        EntityDestroyed destroyed = Assert.Single(events.OfType<EntityDestroyed>());
        // The killing hit comes first, the removal last: nothing moves after the removal point.
        Assert.True(events.FindIndex(e => e is EntityDamaged d && d.Target == target) < events.IndexOf(destroyed));
        Assert.Same(destroyed, events[^1]);
        Assert.Equal(target, destroyed.Entity);
        Assert.Equal(SideId.Orange, destroyed.Side);
    }

    [Fact]
    public void ABuildingDestroyedInTheSidePhaseLeavesAtTheSameRemovalPoint()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(5f, 0f, 0f));
        TestDamage.Deal(match, turret, 295, from: new Vector3(5f, 0f, 5f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        match.SetAmmo(shooter, 5);
        match.Submit(SideId.Cyan, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Cyan, [shooter], turret));

        List<TickEvent> events = [.. match.Step().Events];

        Assert.False(match.TryGetBuilding(turret, out _));
        EntityDestroyed destroyed = Assert.Single(events.OfType<EntityDestroyed>(), e => e.Entity == turret);
        Assert.Same(destroyed, events[^1]);
    }

    [Fact]
    public void TheSimulationDrawsNoRandomnessOutsideItsOwnRng()
    {
        static ulong Play()
        {
            Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 0.5f);
            EntityId low = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, match.Map!.Terrain.OnGround(new Vector3(-3f, 0f, -10f)));
            EntityId high = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, match.Map.Terrain.OnGround(new Vector3(3f, 0f, -10f)));
            match.SetAmmo(low, 24);
            match.SetAmmo(high, 24);
            CombatTestMatches.RunTicksCollecting(match, 20 * TickRate.TicksPerSecond);
            return match.ComputeStateHash();
        }

        // Missed shots used to draw their landing point from a cosmetic RNG; now views do. Two runs agree.
        Assert.Equal(Play(), Play());
    }
}
