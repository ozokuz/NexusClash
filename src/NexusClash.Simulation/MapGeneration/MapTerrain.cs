using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The ground of a Map as a grid of 1 m cells centred on the world origin: X runs along Width and
/// Z along Depth. A cell is inside the outline or not, and walkable when it is inside and nothing
/// blocks it. Obstacles (#105) block inside cells; each cell also has an Elevation level, and Ramps
/// join adjacent levels (see MapTerrain.Elevation.cs). Everything else (navmesh, Minimap,
/// placement bounds, ground height) reads the Map through this grid.
/// </summary>
public sealed partial class MapTerrain
{
    /// <summary>The edge of one grid cell in metres.</summary>
    public const float CellSize = 1f;

    private readonly bool[] _inside;
    private readonly bool[] _blocked;
    private int[]? _edgeDistance;

    public MapTerrain(int cellsX, int cellsZ)
    {
        if (cellsX <= 0 || cellsZ <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cellsX), "A Map needs at least one cell on each side.");
        }

        CellsX = cellsX;
        CellsZ = cellsZ;
        _inside = new bool[cellsX * cellsZ];
        _blocked = new bool[cellsX * cellsZ];
    }

    /// <summary>A flat terrain where every cell is inside the outline: for authored test maps.</summary>
    public static MapTerrain CreateFlat(int width, int depth)
    {
        MapTerrain terrain = new(width, depth);
        Array.Fill(terrain._inside, true);
        return terrain;
    }

    /// <summary>A copy of this ground where the cells under <paramref name="obstacles"/> are free.</summary>
    internal MapTerrain With(IEnumerable<GeneratedObstacle> obstacles)
    {
        MapTerrain opened = new(CellsX, CellsZ) { _levels = (byte[]?)_levels?.Clone(), _rampOf = (short[]?)_rampOf?.Clone() };
        _inside.CopyTo(opened._inside, 0);
        _blocked.CopyTo(opened._blocked, 0);
        opened._ramps.AddRange(_ramps);
        foreach (GeneratedObstacle obstacle in obstacles)
        {
            CellRange(obstacle.GroundCenter, obstacle.Size.X * 0.5f, obstacle.Size.Z * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    opened._blocked[Index(x, z)] = false;
                }
            }
        }

        return opened;
    }

    public int CellsX { get; }
    public int CellsZ { get; }
    public int CellCount => CellsX * CellsZ;

    /// <summary>Width (X) and Depth (Z) of the grid in metres.</summary>
    public Vector2 Size => new(CellsX * CellSize, CellsZ * CellSize);

    /// <summary>World X and Z of the grid's lowest corner.</summary>
    public Vector2 Origin => -Size * 0.5f;

    public int Index(int x, int z) => z * CellsX + x;
    public int XOf(int index) => index % CellsX;
    public int ZOf(int index) => index / CellsX;
    public bool InGrid(int x, int z) => x >= 0 && z >= 0 && x < CellsX && z < CellsZ;

    public bool IsInside(int index) => _inside[index];
    public bool IsInside(int x, int z) => InGrid(x, z) && _inside[Index(x, z)];
    public bool IsBlocked(int index) => _blocked[index];
    public bool IsWalkable(int index) => _inside[index] && !_blocked[index];
    public bool IsWalkable(int x, int z) => InGrid(x, z) && IsWalkable(Index(x, z));

    public void SetInside(int index, bool value)
    {
        _inside[index] = value;
        InvalidateDistances();
    }

    /// <summary>Marks an inside cell as blocked ground, such as an Obstacle (#105).</summary>
    public void SetBlocked(int index, bool value)
    {
        _blocked[index] = value;
        InvalidateDistances();
    }

    public Vector3 CellCenter(int index) => CellCenter(XOf(index), ZOf(index));

    public Vector3 CellCenter(int x, int z)
    {
        Vector2 origin = Origin;
        return new Vector3(origin.X + (x + 0.5f) * CellSize, 0f, origin.Y + (z + 0.5f) * CellSize);
    }

    /// <summary>The cell under <paramref name="world"/>; false when it is outside the grid.</summary>
    public bool TryWorldToCell(Vector3 world, out int x, out int z)
    {
        Vector2 origin = Origin;
        x = (int)SimMath.Floor((world.X - origin.X) / CellSize);
        z = (int)SimMath.Floor((world.Z - origin.Y) / CellSize);
        return InGrid(x, z);
    }

    public bool IsWalkableAt(Vector3 world)
    {
        return TryWorldToCell(world, out int x, out int z) && IsWalkable(x, z);
    }

    /// <summary>True when every cell the XZ rectangle touches is walkable.</summary>
    public bool IsAreaWalkable(Vector3 center, float halfX, float halfZ)
    {
        CellRange(center, halfX, halfZ, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!IsWalkable(x, z))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Chamfer distance from each walkable cell to the nearest unwalkable cell or the grid edge, in
    /// <see cref="GroundDistanceField"/> cost units (10 per straight step); 0 on unwalkable cells.
    /// </summary>
    public int EdgeDistanceCost(int index)
    {
        _edgeDistance ??= ComputeEdgeDistance();
        return _edgeDistance[index];
    }

    /// <summary>Distance in metres from the cell to the nearest unwalkable ground.</summary>
    public float EdgeDistanceMeters(int index) => EdgeDistanceCost(index) * CellSize / GroundDistanceField.StraightCost;

    /// <summary>The cells an XZ rectangle touches, as inclusive grid ranges (possibly beyond the grid).</summary>
    /// <summary>The first and last cells an XZ rectangle touches, which may lie off the grid.</summary>
    internal void CellRange(Vector3 center, float halfX, float halfZ, out int minX, out int maxX, out int minZ, out int maxZ)
    {
        Vector2 origin = Origin;
        minX = (int)SimMath.Floor((center.X - halfX - origin.X) / CellSize);
        maxX = (int)SimMath.Ceiling((center.X + halfX - origin.X) / CellSize) - 1;
        minZ = (int)SimMath.Floor((center.Z - halfZ - origin.Y) / CellSize);
        maxZ = (int)SimMath.Ceiling((center.Z + halfZ - origin.Y) / CellSize) - 1;
    }

    private int[] ComputeEdgeDistance()
    {
        // Cells beyond the grid count as unwalkable.
        return ChamferDistance.From(CellsX, CellsZ, i => !IsWalkable(i), borderIsSource: true);
    }

    private void InvalidateDistances()
    {
        _clearCorners = null;
        _edgeDistance = null;
        _flatDistance = null;
        _cachedMaxLevel = -1;
        _cachedCellHeights = null;
    }
}
