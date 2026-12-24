using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>
/// High-ground accuracy: shots up a Cliff miss with the tuned chance (one roll on the match RNG
/// per shot, the same on the same seed), spend their Ammo and deal no damage; level, downhill and
/// up-Ramp shots always hit. A High-ground shooter is revealed to its target's Side.
/// </summary>
public sealed class HighGroundTests
{
    /// <summary>
    /// Fires <paramref name="shots"/> shots up the Cliff at a target that outlasts them all, one Magazine
    /// top-up a shot, and records each as a hit ('o') or a miss ('x').
    /// </summary>
    private static string RecordUphillShots(Match match, int shots, out int ammoSpent)
    {
        Vector3 low = match.Map!.Terrain.OnGround(new Vector3(-3f, 0f, -10f));
        Vector3 high = match.Map.Terrain.OnGround(new Vector3(3f, 0f, -10f));
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, low);
        EntityId target = match.SpawnRobot(SideId.Orange, TestDamage.Striker, high);
        match.SetAmmo(shooter, 2);
        match.Submit(SideId.Cyan, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Cyan, [shooter], target));

        System.Text.StringBuilder pattern = new();
        ammoSpent = 0;
        for (int i = 0; i < shots; i++)
        {
            match.SetAmmo(shooter, 2);
            int hp = match.GetRobot(target).Hp;
            ShotFired shot = NextShot(match, shooter);
            ammoSpent += 2 - match.GetRobot(shooter).Weapon!.Ammo;
            Assert.Equal(shot.Hit, match.GetRobot(target).Hp < hp);
            pattern.Append(shot.Hit ? 'o' : 'x');
        }

        return pattern.ToString();
    }

    /// <summary>Runs whole ticks until <paramref name="shooter"/> fires, and returns the shot.</summary>
    private static ShotFired NextShot(Match match, EntityId shooter)
    {
        for (int i = 0; i < 2 * TickRate.TicksPerSecond; i++)
        {
            ShotFired? shot = match.Step().Events.OfType<ShotFired>().SingleOrDefault(s => s.Shooter == shooter);
            if (shot != null)
            {
                return shot;
            }
        }

        throw new Xunit.Sdk.XunitException($"{shooter} fired no shot.");
    }

    [Fact]
    public void UphillCliffShotsHitAtTheTunedRateAndSpendTheirAmmo()
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 0.35f);

        string pattern = RecordUphillShots(match, 400, out int ammoSpent);

        float hitRate = pattern.Count(c => c == 'o') / 400f;
        Assert.Equal(400, ammoSpent);
        Assert.InRange(hitRate, 0.55f, 0.75f);
    }

    [Fact]
    public void UphillHitsAndMissesRepeatExactlyOnTheSameSeed()
    {
        string first = RecordUphillShots(CombatTestMatches.OnTwoLevelMap(0.5f, seed: 4242), 60, out _);
        string second = RecordUphillShots(CombatTestMatches.OnTwoLevelMap(0.5f, seed: 4242), 60, out _);

        Assert.Contains('x', first);
        Assert.Contains('o', first);
        Assert.Equal(first, second);
    }

    [Theory]
    [InlineData(-12f, -10f, -8f, -10f)]
    [InlineData(3f, 14f, -3f, 14f)]
    public void LevelAndDownhillShotsAlwaysHit(float shooterX, float shooterZ, float targetX, float targetZ)
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 1f);
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, match.Map!.Terrain.OnGround(new Vector3(shooterX, 0f, shooterZ)));
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, match.Map.Terrain.OnGround(new Vector3(targetX, 0f, targetZ)));
        match.SetAmmo(shooter, 20);
        match.Submit(SideId.Cyan, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Cyan, [shooter], target));

        // Five 10-damage hits leave the 80 HP Worker standing.
        for (int i = 0; i < 5; i++)
        {
            int hp = match.GetRobot(target).Hp;
            Assert.True(NextShot(match, shooter).Hit);
            Assert.True(match.GetRobot(target).Hp < hp);
        }
    }

    [Fact]
    public void AnUpRampShotAlwaysHits()
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 1f);
        MapRamp ramp = match.Map!.Terrain.Ramps[0];
        EntityId shooter = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, ramp.BottomLanding(match.Map.Terrain));
        EntityId target = match.SpawnRobot(SideId.Orange, TestMatches.Worker, ramp.TopLanding(match.Map.Terrain));
        match.SetAmmo(shooter, 20);

        TestOrders.For(match, MatchOrderKind.Attack, [shooter], target);

        Assert.Equal(70, match.GetRobot(target).Hp);
    }

    [Fact]
    public void AMissIsAShotEventWithoutDamage()
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 1f, revealSeconds: 2f);
        EntityId low = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, match.Map!.Terrain.OnGround(new Vector3(-3f, 0f, -10f)));
        EntityId high = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, match.Map.Terrain.OnGround(new Vector3(3f, 0f, -10f)));
        match.SetAmmo(low, 5);
        match.SetAmmo(high, 5);

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 1);

        ShotFired up = events.OfType<ShotFired>().Single(s => s.Shooter == low);
        Assert.False(up.Hit);
        Assert.True(events.OfType<ShotFired>().Single(s => s.Shooter == high).Hit);
        Assert.DoesNotContain(events.OfType<EntityDamaged>(), d => d.Source == low);
    }

    [Fact]
    public void AHighGroundShooterIsRevealedToItsTargetsTeam()
    {
        Match match = CombatTestMatches.OnTwoLevelMap(uphillMissChance: 1f, revealSeconds: 2f, fogOfWar: true);
        EntityId low = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, match.Map!.Terrain.OnGround(new Vector3(-3f, 0f, -10f)));
        EntityId high = match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, match.Map.Terrain.OnGround(new Vector3(3f, 0f, -10f)));
        match.SetAmmo(high, 5);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, high));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 1);

        Assert.True(events.OfType<ShotFired>().Single(s => s.Shooter == high).Hit);
        // The reveal starts in the Side phase and the tick's Fog of war counts the first tick off it.
        Assert.Equal(2f - TickRate.TickSeconds, match.Fog.TeamOf(SideId.Cyan).Reveals[high], 4);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, high));
        Assert.True(match.Fog.IsVisibleTo(SideId.Orange, low));
    }
}
