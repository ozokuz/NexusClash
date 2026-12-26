using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Cover;

/// <summary>The ground a source of cover covers: a shape around a footprint. Two that are equal cover the same cells of the same Map.</summary>
/// <param name="Yaw">Where cover falls for <see cref="CoverShape.Behind"/>, in radians: 0 along +Z.</param>
/// <param name="Level">The Elevation level it stands on: it covers nothing higher.</param>
public readonly record struct CoverArea(CoverShape Shape, Vector3 Center, Vector2 Size, float Reach, float Spread, float Yaw, int Level)
{
    /// <summary>The cells of <paramref name="grid"/> in this area.</summary>
    internal List<int> CellsOn(CoverGrid grid)
    {
        List<int> cells = [];
        (float sin, float cos) = Shape == CoverShape.Behind ? ((float)SimMath.Sin(Yaw), (float)SimMath.Cos(Yaw)) : (0f, 0f);
        Vector2 half = Size * 0.5f;
        float deep = (half.X * SimMath.Abs(sin)) + (half.Y * SimMath.Abs(cos));
        float wide = (half.X * SimMath.Abs(cos)) + (half.Y * SimMath.Abs(sin)) + Spread;
        float most = SimMath.Max(half.X, half.Y) + deep + wide + Reach;
        (int fromX, int fromZ) = grid.CellAt(Center - new Vector3(most, 0f, most));
        (int toX, int toZ) = grid.CellAt(Center + new Vector3(most, 0f, most));
        for (int z = SimMath.Max(0, fromZ); z <= SimMath.Min(grid.CellsZ - 1, toZ); z++)
        {
            for (int x = SimMath.Max(0, fromX); x <= SimMath.Min(grid.CellsX - 1, toX); x++)
            {
                Vector3 offset = grid.CenterOf(x, z) - Center;
                if (Holds(offset.X, offset.Z, half, sin, cos, deep, wide) && grid.LevelOf(x, z) <= Level)
                {
                    cells.Add(grid.Index(x, z));
                }
            }
        }

        return cells;
    }

    private bool Holds(float x, float z, Vector2 half, float sin, float cos, float deep, float wide)
    {
        float besideX = SimMath.Max(0f, SimMath.Abs(x) - half.X);
        float besideZ = SimMath.Max(0f, SimMath.Abs(z) - half.Y);
        if (Shape == CoverShape.Around)
        {
            return (besideX * besideX) + (besideZ * besideZ) <= Reach * Reach;
        }

        float along = (x * sin) + (z * cos);
        return (besideX > 0f || besideZ > 0f) && along > 0f && along <= deep + Reach && SimMath.Abs((x * cos) - (z * sin)) <= wide;
    }

    /// <summary>
    /// The cells behind higher ground: those with a cell of a higher level within <paramref name="reach"/> metres towards where the wind or the light
    /// comes from.
    /// </summary>
    internal static List<int> BehindHighGround(CoverGrid grid, float yaw, float reach)
    {
        List<int> cells = [];
        Vector3 back = new(-(float)SimMath.Sin(yaw), 0f, -(float)SimMath.Cos(yaw));
        for (int z = 0; z < grid.CellsZ && !grid.IsFlat; z++)
        {
            for (int x = 0; x < grid.CellsX; x++)
            {
                int level = grid.LevelOf(x, z);
                bool isCovered = false;
                for (float distance = 1f; distance <= reach && !isCovered; distance += 1f)
                {
                    (int atX, int atZ) = grid.CellAt(grid.CenterOf(x, z) + (back * distance));
                    isCovered = grid.Holds(atX, atZ) && grid.LevelOf(atX, atZ) > level;
                }

                if (isCovered)
                {
                    cells.Add(grid.Index(x, z));
                }
            }
        }

        return cells;
    }
}

/// <summary>The cells of one metre that cover is kept in: those of the Map's ground, or of a flat field without a Map.</summary>
internal sealed class CoverGrid(Vector2 size, MapTerrain? terrain)
{
    private readonly Vector2 _origin = terrain?.Origin ?? size * -0.5f;

    public int CellsX { get; } = terrain?.CellsX ?? (int)SimMath.Ceiling(size.X);
    public int CellsZ { get; } = terrain?.CellsZ ?? (int)SimMath.Ceiling(size.Y);

    public bool IsFlat => terrain == null || terrain.MaxLevel == 0;

    public int Index(int x, int z) => (z * CellsX) + x;

    public bool Holds(int x, int z) => x >= 0 && z >= 0 && x < CellsX && z < CellsZ;

    public int LevelOf(int x, int z) => terrain?.LevelAt(terrain.Index(x, z)) ?? 0;

    public int LevelAt(Vector3 place) => terrain?.LevelAt(place) ?? 0;

    public Vector3 CenterOf(int x, int z) => new(_origin.X + x + 0.5f, 0f, _origin.Y + z + 0.5f);

    public (int X, int Z) CellAt(Vector3 place) => ((int)SimMath.Floor(place.X - _origin.X), (int)SimMath.Floor(place.Z - _origin.Y));
}
