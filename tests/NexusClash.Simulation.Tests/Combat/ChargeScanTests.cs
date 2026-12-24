using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>What looking for enemies to charge costs: a crowd beside enemies it can't reach spreads few path searches over its ticks.</summary>
public sealed class ChargeScanTests
{
    /// <summary>Two of the crowd look in one tick, each at three enemies and the one it charges, with four searches for each.</summary>
    private const int MostSearches = 32;

    private const int Seconds = 2;

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    [InlineData(true, 20)]
    [InlineData(false, 20)]
    public void ACrowdBelowEnemiesOnHighGroundSearchesFewPathsInAnyTick(bool withRamp, int enemies)
    {
        Match match = BelowACliff(withRamp, out CountingPathfinder paths, out GeneratedMap map);
        SpawnCrowd(match, map, TestMelee.Swordsman);
        for (int i = 0; i < enemies; i++)
        {
            SpawnAbove(match, map, i);
        }

        int peak = PeakSearches(match, paths);

        Assert.InRange(peak, 1, MostSearches);
    }

    [Fact]
    public void ACrowdOnAnAttackMoveSearchesFewPathsToABuildingItCannotReach()
    {
        Match match = BelowACliff(withRamp: false, out CountingPathfinder paths, out GeneratedMap map);
        List<EntityId> crowd = SpawnCrowd(match, map, TestMelee.Swordsman);
        match.AddBuilding(SideId.Orange, TestMatches.Station, map.Terrain.OnGround(new Vector3(4f, 0f, 15f)));
        Vector3 point = map.Terrain.OnGround(new Vector3(-3f, 0f, 17f));
        Assert.True(TestOrders.Move(match, [.. crowd], point, MatchOrderKind.AttackMove).Succeeded);

        int peak = PeakSearches(match, paths);

        Assert.InRange(peak, 1, MostSearches);
    }

    [Fact]
    public void AUnitGetsToAnEnemyItCanReachPastManyItCannot()
    {
        Match match = BelowACliff(withRamp: false, out _, out GeneratedMap map);
        for (int i = 0; i < 8; i++)
        {
            SpawnAbove(match, map, i);
        }

        // All those above stand nearer than the one on the Unit's own level.
        match.SpawnUnit(SideId.Cyan, TestMelee.Shieldbearer, map.Terrain.OnGround(new Vector3(-1f, 0f, 15f)));
        EntityId below = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(new Vector3(-8.5f, 0f, 15f)));

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(below, out _), 25f));
    }

    [Fact]
    public void UnitsThatDoNotChargeSearchNoPaths()
    {
        Match match = BelowACliff(withRamp: true, out CountingPathfinder paths, out GeneratedMap map);
        foreach (EntityId unit in SpawnCrowd(match, map, TestMatches.CombatRobot))
        {
            match.SetAmmo(unit, 10);
        }

        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(new Vector3(9f, 0f, 15f)));

        Assert.Equal(0, PeakSearches(match, paths));
    }

    private static Match BelowACliff(bool withRamp, out CountingPathfinder paths, out GeneratedMap map)
    {
        map = TestElevationMaps.TwoLevelMap(withRamp);
        paths = new CountingPathfinder(new DotRecastPathfinder(map.Terrain));
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false }, TestMelee.Definitions(), paths);
    }

    private static List<EntityId> SpawnCrowd(Match match, GeneratedMap map, DefinitionId definition)
    {
        List<EntityId> crowd = [];
        for (int i = 0; i < 20; i++)
        {
            crowd.Add(match.SpawnUnit(SideId.Cyan, definition, map.Terrain.OnGround(new Vector3(-2f - ((i % 4) * 0.8f), 0f, 13f + (i / 4 * 0.8f)))));
        }

        return crowd;
    }

    private static void SpawnAbove(Match match, GeneratedMap map, int index) =>
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, map.Terrain.OnGround(new Vector3(3f + (index % 4 * 0.6f), 0f, 15f + (index / 4 * 0.6f))));

    /// <summary>The most path searches in one tick, over a few seconds.</summary>
    private static int PeakSearches(Match match, CountingPathfinder paths)
    {
        int peak = 0;
        for (int tick = 0; tick < Seconds * TickRate.TicksPerSecond; tick++)
        {
            paths.Searches = 0;
            match.Step();
            peak = Math.Max(peak, paths.Searches);
        }

        return peak;
    }
}
