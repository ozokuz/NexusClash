using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.Land;

/// <summary>
/// How Cliffs are drawn a little off the sides of their cells, so that a slanting one is a line and not a stair, and their feet stand out. It is less than half a cell, and nobody walks
/// so near to a Cliff. Corners are counted in halves of a cell.
/// </summary>
internal sealed class CliffLine(MapTerrain terrain, int seed)
{
    /// <summary>How far the foot of a Cliff stands out from its top, in metres.</summary>
    private const float Foot = 0.3f;

    /// <summary>How far a corner strays from the line, in metres.</summary>
    private const float Stray = 0.2f;

    private static readonly Vector2I[] _ways = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

    /// <summary>How far the ground and the Cliffs at a corner are moved aside, in metres.</summary>
    public Vector2 AsideAt(int cornerX, int cornerZ) => Between(cornerX, cornerZ, Aside);

    /// <summary>Where the foot of the Cliff at a corner goes from its top, in metres; none where it joins a Ramp or the edge.</summary>
    public Vector2 OutwardsAt(int cornerX, int cornerZ) => Between(cornerX, cornerZ, Outwards);

    /// <summary>Halfway between two corners of cells it is halfway between what those have.</summary>
    private static Vector2 Between(int cornerX, int cornerZ, System.Func<int, int, Vector2> of)
    {
        (int x, int z) = (cornerX >> 1, cornerZ >> 1);
        (bool isHalfX, bool isHalfZ) = ((cornerX & 1) == 1, (cornerZ & 1) == 1);
        return isHalfX && isHalfZ ? Vector2.Zero : isHalfX || isHalfZ ? (of(x, z) + of(isHalfX ? x + 1 : x, isHalfZ ? z + 1 : z)) * 0.5f : of(x, z);
    }

    private Vector2 Aside(int x, int z)
    {
        if (!TryLevels(x, z, out int[] levels))
        {
            return Vector2.Zero;
        }

        // Cells lie to the upper left, upper right, lower right and lower left; between two of them goes a side.
        Vector2 sum = Vector2.Zero;
        int cliffs = 0;
        for (int i = 0; i < 4; i++)
        {
            if (levels[i] != levels[(i + 1) % 4])
            {
                sum += _ways[i];
                cliffs++;
            }
        }

        // Halfway to the middle between its neighbours on the line, a stair becomes straight.
        return cliffs != 2 ? Vector2.Zero : (sum * 0.25f) + (new Vector2(LandNoise.Hash(x, z, seed + 24) - 0.5f, LandNoise.Hash(x, z, seed + 25) - 0.5f) * Stray);
    }

    private Vector2 Outwards(int x, int z)
    {
        if (!TryLevels(x, z, out int[] levels))
        {
            return Vector2.Zero;
        }

        Vector2 down = new(levels[0] + levels[3] - levels[1] - levels[2], levels[0] + levels[1] - levels[2] - levels[3]);
        return down == Vector2.Zero ? down : down.Normalized() * Foot * (0.5f + LandNoise.Hash(x, z, seed + 26));
    }

    /// <summary>The levels of the four cells round a corner; false where one of them is a Ramp or not on the Map.</summary>
    private bool TryLevels(int x, int z, out int[] levels)
    {
        levels = new int[4];
        for (int i = 0; i < 4; i++)
        {
            int cellX = x - (i is 0 or 3 ? 1 : 0);
            int cellZ = z - (i is 0 or 1 ? 1 : 0);
            if (!terrain.IsInside(cellX, cellZ) || terrain.IsRamp(terrain.Index(cellX, cellZ)))
            {
                return false;
            }

            levels[i] = terrain.LevelAt(terrain.Index(cellX, cellZ));
        }

        return true;
    }
}
