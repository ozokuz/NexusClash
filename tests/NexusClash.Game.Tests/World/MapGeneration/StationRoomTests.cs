using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// Every Cluster leaves room for its Resource Station (#114): level ground on the Cluster's own
/// Elevation level, within reach of a Deposit, clear of Ramps, Cliffs and other Deposits.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StationRoomTests
{
    [TestCase]
    public void OpenGroundBesideADepositHasRoom()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        var terrain = MapTerrain.CreateFlat(40, 40);
        Vector3[] cluster = { Vector3.Zero };

        AssertThat(StationRoom.Exists(terrain, rules, cluster, cluster, _ => true)).IsTrue();
    }

    [TestCase]
    public void ANarrowRaisedStripHasNoRoomOnItsLevel()
    {
        // A 3 m strip of level 1 holds the Deposit; the open ground around it is level 0.
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        var terrain = MapTerrain.CreateFlat(40, 40);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 19; x < 22; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        Vector3[] cluster = { terrain.OnGround(new Vector3(0.5f, 0f, 0f)) };

        AssertThat(StationRoom.Exists(terrain, rules, cluster, cluster, _ => true)).IsFalse();
    }

    [TestCase]
    public void GroundCrowdedByRampsHasNoRoom()
    {
        // 4 × 4 Ramps a cell apart fill the ground round the Deposit.
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        var terrain = MapTerrain.CreateFlat(40, 40);
        for (int z = 0; z < 40; z += 5)
        {
            for (int x = 0; x < 40; x += 5)
            {
                terrain.AddRamp(new MapRamp(0, x, z, 4, 4, RampUphill.PlusX));
            }
        }

        Vector3[] cluster = { terrain.CellCenter(24, 24) };

        AssertThat(StationRoom.Exists(terrain, rules, cluster, cluster, _ => true)).IsFalse();
    }

    [TestCase]
    public void GroundNoOneCanReachHasNoRoom()
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        var terrain = MapTerrain.CreateFlat(40, 40);
        Vector3[] cluster = { Vector3.Zero };

        AssertThat(StationRoom.Exists(terrain, rules, cluster, cluster, _ => false)).IsFalse();
    }

    [TestCase(101)]
    [TestCase(202)]
    [TestCase(303)]
    [TestCase(404)]
    public void EveryClusterOnAnElevatedMapHasRoomForItsStation(int seed)
    {
        MapGenerationRules rules = MapRequestFactory.FromDefaultRules();
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 112, 112) with
        {
            ElevationLevels = 2,
            ElevationCoverage = 40,
            ObstacleDensity = 15,
            CrystalPrefersHighGround = true
        };
        GeneratedMap map = MapGenerator.Generate(settings, seed, rules).Map!;

        List<Vector3> all = new();
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            all.AddRange(cluster.Deposits);
        }

        foreach (GeneratedCluster cluster in map.Clusters)
        {
            AssertThat(StationRoom.Exists(map.Terrain, rules, cluster.Deposits, all, _ => true))
                .OverrideFailureMessage($"seed {seed}: no room for a {cluster.Type} Station at {cluster.Deposits[0]}")
                .IsTrue();
        }
    }
}
