using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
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
        match.DamageRobot(target, 115);
        match.SetAmmo(shooter, 5);

        match.RunSidePhase(matchEnded: false);
        Assert.True(match.TryGetRobot(target, out RobotState dead));
        Assert.False(dead.IsAlive);
        Assert.DoesNotContain(match.TickEvents, e => e is EntityDestroyed);

        match.RunMovementPhase();
        Assert.False(match.TryGetRobot(target, out _));
        EntityDestroyed destroyed = Assert.Single(match.TickEvents.OfType<EntityDestroyed>());
        Assert.Equal(target, destroyed.Entity);
        Assert.Equal(SideId.Orange, destroyed.Side);
    }

    [Fact]
    public void ABuildingDestroyedInTheSidePhaseLeavesAtTheSameRemovalPoint()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, new Vector3(5f, 0f, 0f));
        match.DamageBuilding(turret, 295);
        match.SetAmmo(shooter, 5);
        match.Attack(shooter, turret);

        match.RunSidePhase(matchEnded: false);
        Assert.True(match.TryGetBuilding(turret, out _));
        match.RunMovementPhase();

        Assert.False(match.TryGetBuilding(turret, out _));
        Assert.Contains(match.TickEvents.OfType<EntityDestroyed>(), e => e.Entity == turret);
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
