using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// The Cover of one Glade as cells: which of them it still stands on. Sight ends at the first such cell, so one sees its edge but not into it. The match has one for what stands, a viewer one for what it knows.
/// </summary>
public sealed class CoverScreen
{
    private readonly bool[] _solid;
    private readonly Vector2 _farCorner;

    /// <param name="cells">How many cells it is wide and deep.</param>
    /// <param name="ring">How many cells thick it is.</param>
    public CoverScreen(Vector3 position, int cells, int ring)
    {
        Position = position;
        Cells = cells;
        Ring = ring;
        float half = cells * 0.5f;
        Corner = new Vector2(position.X - (half * BuildGrid.CellSize), position.Z - (half * BuildGrid.CellSize));
        _farCorner = Corner + new Vector2(cells * BuildGrid.CellSize);
        _solid = new bool[cells * cells];
        for (int cell = 0; cell < _solid.Length; cell++)
        {
            _solid[cell] = IsOfRing(cell);
        }
    }

    /// <summary>The middle of the Glade.</summary>
    public Vector3 Position { get; }
    public int Cells { get; }
    public int Ring { get; }

    /// <summary>The corner of cell 0, in X and Z.</summary>
    public Vector2 Corner { get; }

    public int Count => _solid.Length;

    public bool this[int cell] => _solid[cell];

    /// <summary>Takes the Cover off <paramref name="cell"/>, or puts it back.</summary>
    public void Set(int cell, bool isSolid) => _solid[cell] = isSolid;

    /// <summary>True when the Cover stood on <paramref name="cell"/> before anybody came: it is as round as cells allow.</summary>
    public bool IsOfRing(int cell) => DistanceOf(cell) is float away && away <= Cells * 0.5f && away > (Cells * 0.5f) - Ring;

    /// <summary>True for a cell that the Cover would stand on if it were only <paramref name="cells"/> thick round the open space.</summary>
    public bool IsWithinRing(int cell, int cells) => DistanceOf(cell) is float away && away > (Cells * 0.5f) - Ring && away <= (Cells * 0.5f) - Ring + cells;

    /// <summary>True for a cell of the open space inside.</summary>
    public bool IsInside(int cell) => DistanceOf(cell) <= (Cells * 0.5f) - Ring;

    /// <summary>True for a place in the open space inside.</summary>
    public bool IsInsideAt(Vector3 place) => CellAt(place) is >= 0 and int cell && IsInside(cell);

    public Vector3 CenterOf(int cell) => new(Corner.X + (((cell % Cells) + 0.5f) * BuildGrid.CellSize), Position.Y, Corner.Y + (((cell / Cells) + 0.5f) * BuildGrid.CellSize));

    /// <summary>The cell under <paramref name="point"/>; -1 outside the square of the Glade.</summary>
    public int CellAt(Vector3 point)
    {
        int x = (int)SimMath.Floor((point.X - Corner.X) / BuildGrid.CellSize);
        int z = (int)SimMath.Floor((point.Z - Corner.Y) / BuildGrid.CellSize);
        return x < 0 || z < 0 || x >= Cells || z >= Cells ? -1 : (z * Cells) + x;
    }

    /// <summary>True when a circle of <paramref name="radius"/> round <paramref name="center"/> reaches it.</summary>
    internal bool IsNear(Vector3 center, float radius)
    {
        float reach = (Cells * 0.5f * BuildGrid.CellSize) + radius;
        return SimMath.Abs(center.X - Position.X) <= reach && SimMath.Abs(center.Z - Position.Z) <= reach;
    }

    /// <summary>True when the Cover stands somewhere between <paramref name="eyes"/> and <paramref name="target"/>; the cells those two are on don't count.</summary>
    public bool Blocks(Vector3 eyes, Vector3 target)
    {
        // Every sight on the Map asks this, and nearly all of them pass by.
        if ((eyes.X < Corner.X && target.X < Corner.X) || (eyes.Z < Corner.Y && target.Z < Corner.Y) || (eyes.X >= _farCorner.X && target.X >= _farCorner.X) || (eyes.Z >= _farCorner.Y && target.Z >= _farCorner.Y))
        {
            return false;
        }

        float fromX = (eyes.X - Corner.X) / BuildGrid.CellSize;
        float fromZ = (eyes.Z - Corner.Y) / BuildGrid.CellSize;
        float toX = (target.X - Corner.X) / BuildGrid.CellSize;
        float toZ = (target.Z - Corner.Y) / BuildGrid.CellSize;
        float acrossX = toX - fromX;
        float acrossZ = toZ - fromZ;
        float enter = 0f;
        float leave = 1f;
        if (!Clip(fromX, acrossX, ref enter, ref leave) || !Clip(fromZ, acrossZ, ref enter, ref leave) || enter > leave)
        {
            return false;
        }

        int x = SimMath.Clamp((int)SimMath.Floor(fromX + (acrossX * enter)), 0, Cells - 1);
        int z = SimMath.Clamp((int)SimMath.Floor(fromZ + (acrossZ * enter)), 0, Cells - 1);
        int startX = (int)SimMath.Floor(fromX);
        int startZ = (int)SimMath.Floor(fromZ);
        int endX = (int)SimMath.Floor(toX);
        int endZ = (int)SimMath.Floor(toZ);
        int stepX = acrossX > 0f ? 1 : -1;
        int stepZ = acrossZ > 0f ? 1 : -1;
        float nextX = acrossX == 0f ? float.PositiveInfinity : ((acrossX > 0f ? x + 1 : x) - fromX) / acrossX;
        float nextZ = acrossZ == 0f ? float.PositiveInfinity : ((acrossZ > 0f ? z + 1 : z) - fromZ) / acrossZ;
        float stepAlongX = acrossX == 0f ? float.PositiveInfinity : 1f / SimMath.Abs(acrossX);
        float stepAlongZ = acrossZ == 0f ? float.PositiveInfinity : 1f / SimMath.Abs(acrossZ);
        while (x >= 0 && z >= 0 && x < Cells && z < Cells && !(x == endX && z == endZ))
        {
            if (_solid[(z * Cells) + x] && !(x == startX && z == startZ))
            {
                return true;
            }

            if (SimMath.Min(nextX, nextZ) > 1f)
            {
                return false;
            }

            if (nextX < nextZ)
            {
                x += stepX;
                nextX += stepAlongX;
            }
            else
            {
                z += stepZ;
                nextZ += stepAlongZ;
            }
        }

        return false;
    }

    /// <summary>True when somebody can walk from outside to the open space, from cell to cell.</summary>
    public bool HasWayIn()
    {
        Queue<int> next = new();
        bool[] seen = new bool[_solid.Length];
        for (int cell = 0; cell < _solid.Length; cell++)
        {
            if (DistanceOf(cell) > Cells * 0.5f || (IsOfRing(cell) && !_solid[cell] && (cell % Cells == 0 || cell % Cells == Cells - 1 || cell < Cells || cell >= _solid.Length - Cells)))
            {
                seen[cell] = true;
                next.Enqueue(cell);
            }
        }

        while (next.TryDequeue(out int cell))
        {
            if (IsInside(cell))
            {
                return true;
            }

            foreach (int beside in (int[])[cell % Cells > 0 ? cell - 1 : -1, cell % Cells < Cells - 1 ? cell + 1 : -1, cell - Cells, cell + Cells])
            {
                if (beside >= 0 && beside < _solid.Length && !_solid[beside] && !seen[beside])
                {
                    seen[beside] = true;
                    next.Enqueue(beside);
                }
            }
        }

        return false;
    }

    private float DistanceOf(int cell)
    {
        float x = (cell % Cells) + 0.5f - (Cells * 0.5f);
        float z = (cell / Cells) + 0.5f - (Cells * 0.5f);
        return SimMath.Sqrt((x * x) + (z * z));
    }

    /// <summary>Narrows the part of a line that lies between the two edges of the square; false when none does.</summary>
    private bool Clip(float from, float across, ref float enter, ref float leave)
    {
        if (across == 0f)
        {
            return from >= 0f && from < Cells;
        }

        float first = -from / across;
        float second = (Cells - from) / across;
        enter = SimMath.Max(enter, SimMath.Min(first, second));
        leave = SimMath.Min(leave, SimMath.Max(first, second));
        return true;
    }
}
