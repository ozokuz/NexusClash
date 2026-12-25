using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Whether a Resource Station fits beside a Cluster (#114): level ground on the Cluster's own
/// Elevation level, centred a little inside a Station's reach of one of its Deposits, off and
/// clear of Ramps, a Unit's width from Cliffs, unwalkable ground and every Deposit.
/// </summary>
internal static class StationRoom
{
    /// <summary>How far inside its reach a Station is looked for, in metres: the Bot's farthest site ring.</summary>
    private const float ReachMargin = 2f;

    public static bool Exists(
        MapTerrain terrain,
        MapGenerationRules rules,
        IReadOnlyList<Vector3> cluster,
        IReadOnlyList<Vector3> allDeposits,
        Func<int, bool> reachable)
    {
        if (cluster.Count == 0)
        {
            return false;
        }

        int level = terrain.LevelAt(cluster[0]);
        float halfX = rules.StationFootprint.X * 0.5f;
        float halfZ = rules.StationFootprint.Y * 0.5f;
        float reach = SimMath.Max(0f, rules.StationReach - ReachMargin);
        int reachCells = (int)SimMath.Ceiling(reach / MapTerrain.CellSize);
        foreach (Vector3 deposit in cluster)
        {
            if (!terrain.TryWorldToCell(deposit, out int dx, out int dz))
            {
                continue;
            }

            for (int z = dz - reachCells; z <= dz + reachCells; z++)
            {
                for (int x = dx - reachCells; x <= dx + reachCells; x++)
                {
                    if (!terrain.InGrid(x, z))
                    {
                        continue;
                    }

                    int cell = terrain.Index(x, z);
                    Vector3 centre = terrain.CellCenter(cell);
                    if (Horizontal(centre, deposit) <= reach * reach
                        && terrain.LevelAt(cell) == level
                        && reachable(cell)
                        && Fits(terrain, rules, centre, halfX, halfZ, allDeposits))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a building of <paramref name="cells"/> by <paramref name="cells"/> fits centred over a Deposit at
    /// <paramref name="deposit"/>, as placement checks it. The spacing between Clusters keeps other Deposits away.
    /// </summary>
    public static bool FitsOver(MapTerrain terrain, MapGenerationRules rules, Vector3 deposit, int cells)
    {
        float half = cells * MapTerrain.CellSize * 0.5f;
        float margin = MapTerrain.AgentRadius;
        return terrain.IsLevelArea(deposit, half + margin, half + margin) && !terrain.IsNearRamp(deposit, half, half, rules.RampBuildClearance);
    }

    private static bool Fits(MapTerrain terrain, MapGenerationRules rules, Vector3 centre, float halfX, float halfZ, IReadOnlyList<Vector3> deposits)
    {
        float margin = MapTerrain.AgentRadius;
        if (!terrain.IsLevelArea(centre, halfX + margin, halfZ + margin)
            || terrain.IsNearRamp(centre, halfX, halfZ, rules.RampBuildClearance))
        {
            return false;
        }

        float gapX = halfX + rules.DepositFootprint.X * 0.5f + margin;
        float gapZ = halfZ + rules.DepositFootprint.Y * 0.5f + margin;
        foreach (Vector3 deposit in deposits)
        {
            if (SimMath.Abs(deposit.X - centre.X) < gapX && SimMath.Abs(deposit.Z - centre.Z) < gapZ)
            {
                return false;
            }
        }

        return true;
    }

    private static float Horizontal(Vector3 a, Vector3 b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
}
