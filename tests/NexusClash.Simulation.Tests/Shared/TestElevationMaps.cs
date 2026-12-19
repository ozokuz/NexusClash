using System;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Authored Maps with Elevation levels for High-ground tests.</summary>
internal static class TestElevationMaps
{
    /// <summary>
    /// A 64 m square: the west half (x &lt; 0) is level 0 and the east half level 1, with a 4 × 5
    /// Ramp climbing east onto the high half at z ≈ 0. The HQs stand at (-20, -20) and (20, -20).
    /// </summary>
    public static GeneratedMap TwoLevelMap()
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 32; x < terrain.CellsX; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        terrain.AddRamp(new MapRamp(0, 28, 30, 4, 5, RampUphill.PlusX));
        Vector3 cyanHq = terrain.OnGround(new Vector3(-20f, 0f, -20f));
        Vector3 orangeHq = terrain.OnGround(new Vector3(20f, 0f, -20f));
        return new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, cyanHq, orangeHq, Array.Empty<GeneratedCluster>());
    }
}
