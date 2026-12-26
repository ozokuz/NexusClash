using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Roads;

/// <summary>Which cell of the Build grid lies next to which, for a road: nothing leads up or down a Cliff, only a Ramp does.</summary>
public sealed class RoadCells
{
    /// <summary>How far to either side of an edge between two cells its height is looked at, in metres.</summary>
    private const float BesideEdge = 0.01f;

    private readonly int _cellsX;
    private readonly int _count;

    /// <summary>The sides of each cell on which the ground jumps; null for a flat Map.</summary>
    private readonly RoadSides[]? _jumps;

    public RoadCells(BuildGrid grid, MapTerrain? terrain)
    {
        _cellsX = grid.CellsX;
        _count = grid.CellsX * grid.CellsZ;
        if (terrain is not { MaxLevel: > 0 })
        {
            return;
        }

        _jumps = new RoadSides[_count];
        for (int cell = 0; cell < _count; cell++)
        {
            Vector3 center = grid.CellCenter(cell % _cellsX, cell / _cellsX);
            Mark(terrain, _jumps, cell, center, RoadSides.East, Vector3.UnitX);
            Mark(terrain, _jumps, cell, center, RoadSides.South, Vector3.UnitZ);
        }
    }

    /// <summary>The cell next to <paramref name="cell"/> on <paramref name="side"/>; -1 past the edge of the grid and across a Cliff.</summary>
    public int Next(int cell, RoadSides side) => _jumps != null && (_jumps[cell] & side) != 0 ? -1 : side switch
    {
        RoadSides.North => cell >= _cellsX ? cell - _cellsX : -1,
        RoadSides.South => cell + _cellsX < _count ? cell + _cellsX : -1,
        RoadSides.East => cell % _cellsX < _cellsX - 1 ? cell + 1 : -1,
        RoadSides.West => cell % _cellsX > 0 ? cell - 1 : -1,
        _ => -1,
    };

    private void Mark(MapTerrain terrain, RoadSides[] jumps, int cell, Vector3 center, RoadSides side, Vector3 towards)
    {
        int next = Next(cell, side);
        Vector3 edge = center + (towards * BuildGrid.CellSize * 0.5f);
        if (next >= 0 && SimMath.Abs(terrain.HeightAt(edge - (towards * BesideEdge)) - terrain.HeightAt(edge + (towards * BesideEdge))) > MapTerrain.AgentMaxClimb)
        {
            jumps[cell] |= side;
            jumps[next] |= RoadLinks.Opposite(side);
        }
    }
}
