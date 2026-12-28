using System;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How many cells of some kind lie in any rectangle of the grid, each answered from four numbers however big the rectangle is.</summary>
internal sealed class CellCounts
{
    private readonly int _cellsX;
    private readonly int _cellsZ;
    private readonly int[] _before;

    public CellCounts(MapTerrain terrain, Func<int, bool> isCounted)
        : this(terrain.CellsX, terrain.CellsZ, isCounted)
    {
    }

    public CellCounts(int cellsX, int cellsZ, Func<int, bool> isCounted)
    {
        _cellsX = cellsX;
        _cellsZ = cellsZ;
        _before = new int[(_cellsX + 1) * (_cellsZ + 1)];
        for (int z = 0; z < _cellsZ; z++)
        {
            int row = 0;
            for (int x = 0; x < _cellsX; x++)
            {
                row += isCounted((z * _cellsX) + x) ? 1 : 0;
                _before[Corner(x + 1, z + 1)] = _before[Corner(x + 1, z)] + row;
            }
        }
    }

    /// <summary>How many from the first cell to the last one, both included; cells off the grid count for nothing.</summary>
    public int In(int minX, int maxX, int minZ, int maxZ)
    {
        minX = SimMath.Clamp(minX, 0, _cellsX);
        minZ = SimMath.Clamp(minZ, 0, _cellsZ);
        maxX = SimMath.Clamp(maxX + 1, minX, _cellsX);
        maxZ = SimMath.Clamp(maxZ + 1, minZ, _cellsZ);
        return _before[Corner(maxX, maxZ)] - _before[Corner(minX, maxZ)] - _before[Corner(maxX, minZ)] + _before[Corner(minX, minZ)];
    }

    private int Corner(int x, int z) => (z * (_cellsX + 1)) + x;
}
