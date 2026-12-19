using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The walkable ground of a <see cref="MapTerrain"/> as geometry: flat tops at each cell's
/// Elevation level and the sloped tops of Ramps. Blocked cells, cells outside the outline and
/// Cliff walls are left out, so a navmesh built from it changes level only over Ramps. This is the
/// navmesh source for the pathfinder and the top surface the game draws.
/// </summary>
public static class WalkableGround
{
    /// <summary>
    /// The walkable quads: level tops as runs of cells along each row (row by row, low Z first),
    /// then each Ramp's top in the terrain's Ramp order.
    /// </summary>
    public static IReadOnlyList<GroundQuad> Quads(MapTerrain terrain)
    {
        List<GroundQuad> quads = new();
        AddLevelTops(terrain, quads);
        foreach (MapRamp ramp in terrain.Ramps)
        {
            quads.Add(RampTop(terrain, ramp));
        }

        return quads;
    }

    /// <summary>Flat tops: runs of walkable, non-Ramp cells of one level along each row.</summary>
    private static void AddLevelTops(MapTerrain terrain, List<GroundQuad> quads)
    {
        Vector2 origin = terrain.Origin;
        const float cell = MapTerrain.CellSize;
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            int x = 0;
            while (x < terrain.CellsX)
            {
                if (!IsFlatTop(terrain, x, z))
                {
                    x++;
                    continue;
                }

                int start = x;
                int level = terrain.LevelAt(terrain.Index(x, z));
                while (x < terrain.CellsX && IsFlatTop(terrain, x, z) && terrain.LevelAt(terrain.Index(x, z)) == level)
                {
                    x++;
                }

                float y = level * MapTerrain.LevelHeight;
                float x0 = origin.X + start * cell;
                float x1 = origin.X + x * cell;
                float z0 = origin.Y + z * cell;
                float z1 = z0 + cell;
                quads.Add(new GroundQuad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1)));
            }
        }
    }

    private static bool IsFlatTop(MapTerrain terrain, int x, int z)
    {
        int index = terrain.Index(x, z);
        return terrain.IsWalkable(index) && !terrain.IsRamp(index);
    }

    private static GroundQuad RampTop(MapTerrain terrain, MapRamp ramp)
    {
        Vector2 origin = terrain.Origin;
        const float cell = MapTerrain.CellSize;
        float x0 = origin.X + ramp.MinX * cell;
        float x1 = origin.X + (ramp.MinX + ramp.SizeX) * cell;
        float z0 = origin.Y + ramp.MinZ * cell;
        float z1 = origin.Y + (ramp.MinZ + ramp.SizeZ) * cell;
        Vector3 Corner(float x, float z) => new(x, ramp.HeightAt(terrain, new Vector3(x, 0f, z)), z);
        return new GroundQuad(Corner(x0, z0), Corner(x1, z0), Corner(x1, z1), Corner(x0, z1));
    }
}
