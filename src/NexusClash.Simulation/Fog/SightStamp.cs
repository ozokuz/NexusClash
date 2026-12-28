using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// The one sight function both fogs use: the match's <see cref="FogOfWar"/> and a LAN Guest's
/// <see cref="ViewFog"/> stamp what a sight source sees, and size the grid over the Map, the same way.
/// </summary>
internal static class SightStamp
{
    /// <summary>The fog grid over a Map of <paramref name="size"/> metres: cells across, cells down and the corner of cell (0, 0).</summary>
    public static (int Width, int Height, Vector2 Origin) GridFor(Vector2 size) => (
        SimMath.Max(8, (int)SimMath.Round(size.X / FogOfWar.CellSize)),
        SimMath.Max(8, (int)SimMath.Round(size.Y / FogOfWar.CellSize)),
        new Vector2(-size.X * 0.5f, -size.Y * 0.5f));

    /// <summary>Marks Visible every cell whose centre <paramref name="center"/> sees within <paramref name="radius"/>; a cliff blocks sight uphill, from <paramref name="levelsUp"/> levels above the ground there, the Cover of a Glade in <paramref name="screens"/> every way, and woods as <paramref name="shade"/> says.</summary>
    public static void StampCircle(VisibilityState[] grid, int width, int height, Vector2 origin, MapTerrain? terrain, Vector3 center, float radius, int levelsUp = 0,
        List<CoverScreen>? screens = null, FillShade shade = default)
    {
        if (radius <= 0f)
        {
            return;
        }

        List<CoverScreen>? near = null;
        for (int i = 0; i < (screens?.Count ?? 0); i++)
        {
            if (screens![i].IsNear(center, radius))
            {
                (near ??= []).Add(screens[i]);
            }
        }

        float radiusSquared = radius * radius;
        int minX = SimMath.Max(0, (int)SimMath.Floor((center.X - radius - origin.X) / FogOfWar.CellSize));
        int maxX = SimMath.Min(width - 1, (int)SimMath.Ceiling((center.X + radius - origin.X) / FogOfWar.CellSize));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((center.Z - radius - origin.Y) / FogOfWar.CellSize));
        int maxZ = SimMath.Min(height - 1, (int)SimMath.Ceiling((center.Z + radius - origin.Y) / FogOfWar.CellSize));

        bool checkElevation = terrain != null && terrain.MaxLevel > 0;
        float observerHeight = checkElevation ? terrain!.HeightAt(center) + (levelsUp * MapTerrain.LevelHeight) : 0f;
        if (checkElevation && observerHeight >= terrain!.MaxLevel * MapTerrain.LevelHeight - 0.01f)
        {
            checkElevation = false;
        }

        float[]? heights = checkElevation ? terrain!.CellHeightsIfElevated : null;
        bool aligned = checkElevation && heights != null && width == terrain!.CellsX && height == terrain.CellsZ;

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellZ = origin.Y + (z + 0.5f) * FogOfWar.CellSize;
            float dz = cellZ - center.Z;
            float dzSquared = dz * dz;
            int row = z * width;
            for (int x = minX; x <= maxX; x++)
            {
                int index = row + x;
                if (grid[index] == VisibilityState.Visible)
                {
                    continue;
                }

                float cellX = origin.X + (x + 0.5f) * FogOfWar.CellSize;
                float dx = cellX - center.X;
                if (dx * dx + dzSquared > radiusSquared)
                {
                    continue;
                }

                if (shade.Hides(x, z))
                {
                    continue;
                }

                if (near != null && IsBehind(near, center, new Vector3(cellX, 0f, cellZ)))
                {
                    continue;
                }

                if (!checkElevation)
                {
                    grid[index] = VisibilityState.Visible;
                }
                else if (aligned)
                {
                    if (heights![index] <= observerHeight + 0.01f
                        || !terrain!.CrossesCliffUpwardToCell(center, observerHeight, x, z, heights))
                    {
                        grid[index] = VisibilityState.Visible;
                    }
                }
                else if (!terrain!.CrossesCliffUpward(center, observerHeight, new Vector3(cellX, 0f, cellZ)))
                {
                    grid[index] = VisibilityState.Visible;
                }
            }
        }
    }

    private static bool IsBehind(List<CoverScreen> screens, Vector3 eyes, Vector3 target)
    {
        foreach (CoverScreen screen in screens)
        {
            if (screen.Blocks(eyes, target))
            {
                return true;
            }
        }

        return false;
    }
}
