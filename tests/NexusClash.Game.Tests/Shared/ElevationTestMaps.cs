using System;
using Godot;
using NexusClash.Simulation.MapGeneration;

using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>Authored Maps with Elevation levels for navmesh, placement and movement tests.</summary>
internal static class ElevationTestMaps
{
    /// <summary>The low cell row the optional Ramp starts on (world X -4 to 0, Z -2 to 3).</summary>
    public const int RampMinX = 28;
    public const int RampMinZ = 30;

    /// <summary>
    /// A 64 m square: the west half (x &lt; 0) is level 0 and the east half level 1. With
    /// <paramref name="withRamp"/> a 4 × 5 Ramp climbs east onto the high half at z ≈ 0.
    /// The Player HQ stands low at (-20, -20) and the Orange HQ high at (20, -20), unless
    /// <paramref name="orangeHq"/> moves it; <paramref name="clusters"/> adds Clusters.
    /// </summary>
    public static GeneratedMap TwoLevelMap(bool withRamp, Vector3? orangeHq = null, GeneratedCluster[]? clusters = null)
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 32; x < terrain.CellsX; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        if (withRamp)
        {
            terrain.AddRamp(new MapRamp(0, RampMinX, RampMinZ, 4, 5, RampUphill.PlusX));
        }

        Vector3 playerHq = terrain.OnGround(new Vector3(-20f, 0f, -20f).ToNumerics()).ToGodot();
        Vector3 orange = terrain.OnGround((orangeHq ?? new Vector3(20f, 0f, -20f)).ToNumerics()).ToGodot();
        MapSettings settings = new(MapShape.Square, 64, 64);
        return new GeneratedMap(settings, 1, 0, terrain, playerHq.ToNumerics(), orange.ToNumerics(), clusters ?? Array.Empty<GeneratedCluster>());
    }

    /// <summary>
    /// A 64 m square on level 0 crossed by a north–south ridge: level 1 from world X -2 to 0 and
    /// level 2 from 0 to 2. There are no Ramps. The HQs stand low at (-20, -20) and (20, -20).
    /// </summary>
    public static GeneratedMap RidgeMap()
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            terrain.SetLevel(terrain.Index(30, z), 1);
            terrain.SetLevel(terrain.Index(31, z), 1);
            terrain.SetLevel(terrain.Index(32, z), 2);
            terrain.SetLevel(terrain.Index(33, z), 2);
        }

        Vector3 playerHq = terrain.OnGround(new Vector3(-20f, 0f, -20f).ToNumerics()).ToGodot();
        Vector3 orangeHq = terrain.OnGround(new Vector3(20f, 0f, -20f).ToNumerics()).ToGodot();
        MapSettings settings = new(MapShape.Square, 64, 64);
        return new GeneratedMap(settings, 1, 0, terrain, playerHq.ToNumerics(), orangeHq.ToNumerics(), Array.Empty<GeneratedCluster>());
    }
}
