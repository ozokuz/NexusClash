using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Authored Maps with Elevation levels for High-ground tests.</summary>
internal static class TestElevationMaps
{
    /// <summary>
    /// A 64 m square: the west half (x &lt; 0) is level 0 and the east half level 1, with a 4 × 5
    /// Ramp climbing east onto the high half at z ≈ 0 unless <paramref name="withRamp"/> is false.
    /// The HQs stand at (-20, -20) and at <paramref name="orangeHq"/> (by default (20, -20)), then at
    /// each of <paramref name="extraHqs"/>; the Map holds <paramref name="clusters"/>.
    /// </summary>
    public static GeneratedMap TwoLevelMap(
        bool withRamp = true,
        IReadOnlyList<GeneratedCluster>? clusters = null,
        Vector3? orangeHq = null,
        IReadOnlyList<Vector3>? extraHqs = null)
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
            terrain.AddRamp(new MapRamp(0, 28, 30, 4, 5, RampUphill.PlusX));
        }

        Vector3 cyanHq = terrain.OnGround(new Vector3(-20f, 0f, -20f));
        Vector3 orange = terrain.OnGround(orangeHq ?? new Vector3(20f, 0f, -20f));
        List<Vector3> extras = new();
        foreach (Vector3 extra in extraHqs ?? [])
        {
            extras.Add(terrain.OnGround(extra));
        }

        return new GeneratedMap(
            new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, cyanHq, orange,
            clusters ?? Array.Empty<GeneratedCluster>(), extraHqs: extras);
    }

    /// <summary>
    /// A 64 m square with a north–south ridge: cells x = 30–31 (world x -2 to 0) are level 1 and
    /// x = 32–33 (world x 0 to 2) level 2, with no Ramp. The HQs stand at (-20, -20) and (20, -20).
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

        Vector3 cyanHq = terrain.OnGround(new Vector3(-20f, 0f, -20f));
        Vector3 orangeHq = terrain.OnGround(new Vector3(20f, 0f, -20f));
        return new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, cyanHq, orangeHq, Array.Empty<GeneratedCluster>());
    }
}
