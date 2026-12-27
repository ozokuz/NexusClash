using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Places seeded rock and ridge footprints on connected, flat ground. Increasing the bias
/// concentrates them along the front: the band where the ground distances to the two nearest Teams
/// are similar.
/// </summary>
internal static class ObstaclePlacement
{
    public static bool TryPlace(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Settings.ObstacleDensity == 0)
        {
            return true;
        }

        MapTerrain terrain = draft.Terrain;
        GroundDistanceField originalField = draft.FieldFor(SideId.Cyan);
        MapRandom obstacleRandom = new(unchecked((int)random.NextUInt64()));
        double bias = draft.Settings.ObstacleBias / 100.0;
        int hqDistance = NearestEnemyHqCost(draft);
        List<(int Cell, double Priority)> candidates = new();
        for (int i = 0; i < terrain.CellCount; i++)
        {
            if (originalField.IsReachable(i))
            {
                int distanceDifference = FrontDistance(draft, i);
                // Give cells near the middle a higher chance to come first, blending with a
                // uniform chance so intermediate bias still spreads Obstacles outside the middle.
                double middleBand = draft.Rules.ObstacleMiddleBandSharpness * distanceDifference / hqDistance;
                double bandSquared = middleBand * middleBand;
                double middleWeight = 1.0 / (1.0 + bandSquared * bandSquared);
                double weight = 1.0 - bias + bias * middleWeight;
                candidates.Add((i, obstacleRandom.NextDouble() / weight));
            }
        }

        candidates.Sort((a, b) => a.Priority == b.Priority ? a.Cell.CompareTo(b.Cell) : a.Priority.CompareTo(b.Priority));
        int target = (int)SimMath.Ceiling(candidates.Count * (draft.Settings.ObstacleDensity / 100.0)
            / SimMath.Max(1, draft.Rules.ObstacleCellsPerShape));
        float hqClearance = SimMath.Max(draft.Rules.HqEdgeInset,
            SimMath.Max(draft.Rules.BuildableAreaRadius + 1f, SimMath.Length(draft.Rules.HqFootprint) / 2f));
        List<Vector3> hqs = new();
        foreach (SideId side in draft.Sides)
        {
            hqs.Add(draft.HqPosition(side));
        }

        int clearance = SimMath.Max(1, draft.Rules.ObstacleClearanceCells);

        foreach ((int cell, _) in candidates)
        {
            Vector3 center = terrain.GroundPoint(cell);
            Vector3 size = obstacleRandom.Pick(draft.Rules.ObstacleShapes);
            CellRect footprint = FootprintAt(terrain, cell, size);
            if (!Fits(terrain, footprint, center.Y, clearance, hqs, hqClearance)
                || draft.IsReserved(center, (size.X * 0.5f) + (clearance * MapTerrain.CellSize), (size.Z * 0.5f) + (clearance * MapTerrain.CellSize)))
            {
                continue;
            }

            BlockFootprint(terrain, footprint);
            draft.AddObstacle(new GeneratedObstacle(center, size));
            if (draft.Obstacles.Count == target)
            {
                break;
            }
        }

        if (draft.Obstacles.Count < target)
        {
            failure = "The Map doesn't have room for the requested Obstacle density.";
            return false;
        }

        draft.RefreshHqFields();
        if (!draft.FieldFor(SideId.Cyan).StillReachesEverywhere(originalField))
        {
            failure = "Obstacles cut off part of the Map.";
            return false;
        }

        return true;
    }

    /// <summary>The shortest ground cost between two enemy HQs.</summary>
    private static int NearestEnemyHqCost(MapDraft draft)
    {
        int nearest = int.MaxValue;
        foreach (SideId side in draft.Sides)
        {
            foreach (SideId enemy in MatchFormats.EnemiesOf(draft.Rules.Format, side))
            {
                nearest = SimMath.Min(nearest, draft.FieldFor(side).CostAt(draft.HqCell(enemy)));
            }
        }

        return nearest;
    }

    /// <summary>
    /// How far <paramref name="cell"/> is from the front line: the gap between its ground costs to
    /// the nearest and the second-nearest Team (a Team's cost is its nearest HQ's).
    /// </summary>
    private static int FrontDistance(MapDraft draft, int cell)
    {
        int nearest = int.MaxValue;
        int second = int.MaxValue;
        foreach (SideId side in draft.Sides)
        {
            if (MatchFormats.AlliesOf(draft.Rules.Format, side)[0] != side)
            {
                continue;
            }

            int team = int.MaxValue;
            foreach (SideId ally in MatchFormats.AlliesOf(draft.Rules.Format, side))
            {
                team = SimMath.Min(team, draft.FieldFor(ally).CostAt(cell));
            }

            if (team < nearest)
            {
                second = nearest;
                nearest = team;
            }
            else if (team < second)
            {
                second = team;
            }
        }

        return second - nearest;
    }

    private static CellRect FootprintAt(MapTerrain terrain, int cell, Vector3 size)
    {
        int width = (int)(size.X / MapTerrain.CellSize);
        int depth = (int)(size.Z / MapTerrain.CellSize);
        return new CellRect(terrain.XOf(cell) - width / 2, terrain.ZOf(cell) - depth / 2, width, depth);
    }

    private static bool Fits(MapTerrain terrain, CellRect footprint, float height, int clearance,
        List<Vector3> hqs, float hqClearance)
    {
        // Leave walkable ground between footprints, around outline edges and at elevation changes.
        // The entire clearance area must be at the same height as the footprint.
        CellRect area = footprint.Grow(clearance);
        for (int z = area.MinZ; z < area.EndZ; z++)
        {
            for (int x = area.MinX; x < area.EndX; x++)
            {
                if (!terrain.IsWalkable(x, z) || terrain.GroundPoint(terrain.Index(x, z)).Y != height)
                {
                    return false;
                }
            }
        }

        float clearanceSquared = hqClearance * hqClearance;
        for (int z = footprint.MinZ; z < footprint.EndZ; z++)
        {
            for (int x = footprint.MinX; x < footprint.EndX; x++)
            {
                Vector3 position = terrain.CellCenter(x, z);
                foreach (Vector3 hq in hqs)
                {
                    if (HorizontalDistanceSquared(position, hq) < clearanceSquared)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X;
        float z = a.Z - b.Z;
        return x * x + z * z;
    }

    private static void BlockFootprint(MapTerrain terrain, CellRect footprint)
    {
        for (int z = footprint.MinZ; z < footprint.EndZ; z++)
        {
            for (int x = footprint.MinX; x < footprint.EndX; x++)
            {
                terrain.SetBlocked(terrain.Index(x, z), true);
            }
        }
    }
}
