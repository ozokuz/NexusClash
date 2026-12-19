using System;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>FNV-1a 64-bit hash over a <see cref="GeneratedMap"/>'s settings, terrain (outline, blocked cells, Elevation levels and Ramps), Obstacles, HQs and Clusters.</summary>
internal static class MapFingerprint
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    public static string Compute(GeneratedMap map)
    {
        ulong hash = OffsetBasis;
        Add(ref hash, MapGenerator.Version);
        Add(ref hash, (int)map.Settings.Shape);
        Add(ref hash, map.Settings.Width);
        Add(ref hash, map.Settings.EffectiveDepth);
        Add(ref hash, map.Settings.ObstacleDensity);
        Add(ref hash, map.Settings.ObstacleBias);
        Add(ref hash, map.Settings.WoodClusters);
        Add(ref hash, map.Settings.OreClusters);
        Add(ref hash, map.Settings.CrystalClusters);
        Add(ref hash, map.Settings.StarterClustersPerSide);
        Add(ref hash, (int)SimMath.Round(map.Settings.ClusterSpread * 1000.0));
        Add(ref hash, map.Settings.CrystalPrefersHighGround ? 1 : 0);
        Add(ref hash, map.Settings.ElevationLevels);
        Add(ref hash, map.Settings.ElevationCoverage);
        Add(ref hash, map.Seed);
        Add(ref hash, map.Attempt);

        MapTerrain terrain = map.Terrain;
        Add(ref hash, terrain.CellsX);
        Add(ref hash, terrain.CellsZ);
        for (int i = 0; i < terrain.CellCount; i++)
        {
            Add(ref hash, (terrain.IsInside(i) ? 1 : 0) | (terrain.IsBlocked(i) ? 2 : 0) | (terrain.LevelAt(i) << 2));
        }

        Add(ref hash, terrain.Ramps.Count);
        foreach (MapRamp ramp in terrain.Ramps)
        {
            Add(ref hash, ramp.LowLevel);
            Add(ref hash, ramp.MinX);
            Add(ref hash, ramp.MinZ);
            Add(ref hash, ramp.SizeX);
            Add(ref hash, ramp.SizeZ);
            Add(ref hash, (int)ramp.Uphill);
        }

        Add(ref hash, map.Obstacles.Count);
        foreach (GeneratedObstacle obstacle in map.Obstacles)
        {
            Add(ref hash, obstacle.GroundCenter);
            Add(ref hash, obstacle.Size);
        }

        Add(ref hash, map.PlayerHq);
        Add(ref hash, map.OrangeHq);
        // Maps with two HQs keep the fingerprint they had before extra HQs existed.
        foreach (Vector3 hq in map.ExtraHqs)
        {
            Add(ref hash, hq);
        }

        Add(ref hash, map.Clusters.Count);
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            Add(ref hash, (int)cluster.Type);
            Add(ref hash, (int)cluster.Role);
            Add(ref hash, cluster.Side.HasValue ? (int)cluster.Side.Value : -1);
            Add(ref hash, cluster.Deposits.Count);
            foreach (Vector3 deposit in cluster.Deposits)
            {
                Add(ref hash, deposit);
            }
        }

        return hash.ToString("X16");
    }

    private static void Add(ref ulong hash, Vector3 position)
    {
        // Centimetres, so float noise below 5 mm never changes the fingerprint.
        Add(ref hash, (int)SimMath.Round(position.X * 100.0));
        Add(ref hash, (int)SimMath.Round(position.Y * 100.0));
        Add(ref hash, (int)SimMath.Round(position.Z * 100.0));
    }

    private static void Add(ref ulong hash, int value)
    {
        unchecked
        {
            for (int shift = 0; shift < 32; shift += 8)
            {
                hash ^= (byte)(value >> shift);
                hash *= Prime;
            }
        }
    }
}
