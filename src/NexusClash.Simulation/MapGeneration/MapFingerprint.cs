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
        foreach (ClusterCount clusters in map.Settings.Clusters)
        {
            Add(ref hash, clusters.Count);
        }

        Add(ref hash, map.Settings.StarterClustersPerSide);
        Add(ref hash, (int)SimMath.Round(map.Settings.ClusterSpread * 1000.0));
        Add(ref hash, map.Settings.PreferHighGround ? 1 : 0);
        Add(ref hash, map.Settings.ElevationLevels);
        Add(ref hash, map.Settings.ElevationCoverage);
        Add(ref hash, map.Seed);
        Add(ref hash, map.Attempt);

        MapTerrain terrain = map.Terrain;
        Add(ref hash, terrain.CellsX);
        Add(ref hash, terrain.CellsZ);
        for (int i = 0; i < terrain.CellCount; i++)
        {
            Add(ref hash, (terrain.IsInside(i) ? 1 : 0) | (terrain.IsBlocked(i) ? 2 : 0) | (terrain.LevelAt(i) << 2) | (terrain.IsWater(i) ? 1 << 10 : 0) | (terrain.MarkAt(i) << 11));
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
            Add(ref hash, RawResourceIndex(map.Settings, cluster));
            Add(ref hash, (int)cluster.Role);
            Add(ref hash, cluster.Side.HasValue ? (int)cluster.Side.Value : -1);
            Add(ref hash, cluster.Deposits.Count);
            foreach (Vector3 deposit in cluster.Deposits)
            {
                Add(ref hash, deposit);
            }
        }

        // A Map that keeps no place free keeps the fingerprint it had before there were any.
        foreach (ReservedPlace place in map.Reserved)
        {
            Add(ref hash, place.Set);
            Add(ref hash, (int)place.Sharing);
            Add(ref hash, place.Position);
            Add(ref hash, (int)place.Size.X);
        }

        // A Map without a fill keeps the fingerprint it had before there were any.
        if (map.Fill is GeneratedFill fill)
        {
            Add(ref hash, (int)fill.Density);
            Add(ref hash, fill.Pieces.Count);
            foreach (Vector3 piece in fill.Pieces)
            {
                Add(ref hash, piece);
            }

            for (int i = 0; fill.HasGroups && i < fill.Pieces.Count; i++)
            {
                Add(ref hash, fill.GroupOf(i));
            }
        }

        return hash.ToString("X16");
    }

    /// <summary>
    /// The place of a Cluster's Raw resource in the Map settings; -1 on an authored Map that doesn't
    /// list it. The hash takes the place rather than the id, so Maps keep the fingerprint they had
    /// when the Raw resources were numbered.
    /// </summary>
    private static int RawResourceIndex(MapSettings settings, GeneratedCluster cluster)
    {
        for (int i = 0; i < settings.Clusters.Count; i++)
        {
            if (settings.Clusters[i].Good == cluster.Good)
            {
                return i;
            }
        }

        return -1;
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
