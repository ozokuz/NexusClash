using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Turrets fire at the nearest enemy Robot in range, 1 Ammo per shot from the Side's Goods.</summary>
public sealed class TurretTests
{
    [Fact]
    public void ATurretFiresSpendingOneAmmoPerShotAndStopsWhenItRunsOut()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, new Vector3(0f, 0f, 0f));
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 3);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 6 * TickRate.TicksPerSecond);

        Assert.Equal(3, CombatTestMatches.ShotsBy(events, turret));
        Assert.Equal(120 - 36, match.GetRobot(target).Hp);
        Assert.Equal(0, CombatTestMatches.AmmoOf(match, SideId.Cyan));
        TurretState weapon = match.GetBuilding(turret).Turret!;
        Assert.True(weapon.OutOfAmmo);
        Assert.Equal(target, weapon.Target);
    }

    [Fact]
    public void ATurretIgnoresRobotsOutOfRangeAndFriends()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, new Vector3(0f, 0f, 0f));
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 0f));
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(3f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 3);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 2 * TickRate.TicksPerSecond);

        Assert.Equal(0, CombatTestMatches.ShotsBy(events, turret));
        Assert.True(match.GetBuilding(turret).Turret!.Target.IsNone);
    }

    [Fact]
    public void AnUnfinishedTurretDoesNotFire()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, new Vector3(0f, 0f, 0f), underConstruction: true);
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 3);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, TickRate.TicksPerSecond);

        Assert.Equal(0, CombatTestMatches.ShotsBy(events, turret));
        Assert.Equal(3, CombatTestMatches.AmmoOf(match, SideId.Cyan));
    }
}
