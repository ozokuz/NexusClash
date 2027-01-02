using System;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Ground that a public clock closes and opens again (ADR 0053), cell by cell. Each such cell has a mark from 1 to <see cref="MostMarks"/>, and the match says which marks are closed now as a
/// mask with bit <c>mark - 1</c> for each. To whoever looks for a way without that mask it is ground like any other.
/// </summary>
public sealed partial class MapTerrain
{
    /// <summary>How many kinds of timed ground a Map can tell apart.</summary>
    public const int MostMarks = 7;

    private byte[]? _marks;

    /// <summary>True when the Map has any.</summary>
    public bool HasTimedGround => _marks != null;

    /// <summary>The mark of a cell; 0 for ground that is always open.</summary>
    public int MarkAt(int index) => _marks?[index] ?? 0;

    public int MarkAt(Vector3 world) => _marks != null && TryWorldToCell(world, out int x, out int z) ? _marks[Index(x, z)] : 0;

    /// <summary>True while the marks in <paramref name="closed"/> are closed and the cell has one of them.</summary>
    public bool IsClosed(int index, int closed) => closed != 0 && IsClosedMark(MarkAt(index), closed);

    /// <summary>The same for the ground under <paramref name="world"/>.</summary>
    public bool IsClosedAt(Vector3 world, int closed) => closed != 0 && IsClosedMark(MarkAt(world), closed);

    /// <summary>True when any cell under a footprint round <paramref name="center"/> is closed then.</summary>
    public bool IsAreaClosed(Vector3 center, float halfX, float halfZ, int closed)
    {
        if (_marks == null || closed == 0)
        {
            return false;
        }

        for (float z = center.Z - halfZ + (CellSize * 0.5f); z < center.Z + halfZ; z += CellSize)
        {
            for (float x = center.X - halfX + (CellSize * 0.5f); x < center.X + halfX; x += CellSize)
            {
                if (IsClosedAt(new Vector3(x, center.Y, z), closed))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsClosedMark(int mark, int closed) => mark > 0 && (closed & (1 << (mark - 1))) != 0;

    internal void SetMark(int index, int mark)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mark, MostMarks);
        (_marks ??= new byte[CellCount])[index] = (byte)mark;
    }

    /// <summary>A copy of this ground where whatever <paramref name="closed"/> closes can't be walked on.</summary>
    internal MapTerrain While(int closed)
    {
        MapTerrain then = With([]);
        for (int i = 0; i < CellCount; i++)
        {
            if (IsClosed(i, closed))
            {
                then._blocked[i] = true;
            }
        }

        return then;
    }
}
