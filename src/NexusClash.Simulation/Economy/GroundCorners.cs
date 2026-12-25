using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// Which corners of the Build grid's cells a Unit can stand on as far as the Map's own ground goes, whatever is built there. The
/// ground never changes, so each corner is looked at once and remembered; that is no part of the match's state.
/// </summary>
internal sealed class GroundCorners
{
    private readonly MapTerrain _terrain;

    /// <summary>0 for a corner not looked at yet, 1 for a clear one, -1 for one that isn't.</summary>
    private readonly sbyte[] _seen;

    /// <param name="grid">The grid.</param>
    /// <param name="terrain">The ground of the Map; null for a match without one, which is flat.</param>
    public GroundCorners(BuildGrid grid, MapTerrain? terrain)
    {
        Grid = grid;
        _terrain = terrain ?? MapTerrain.CreateFlat(grid.CellsX, grid.CellsZ);
        _seen = new sbyte[(grid.CellsX + 1) * (grid.CellsZ + 1)];
    }

    public BuildGrid Grid { get; }

    /// <summary>True when the ground round corner (<paramref name="x"/>, <paramref name="z"/>) is walkable. One on the grid's edge never is.</summary>
    public bool IsClear(int x, int z)
    {
        if (x < 1 || z < 1 || x >= Grid.CellsX || z >= Grid.CellsZ)
        {
            return false;
        }

        ref sbyte seen = ref _seen[(z * (Grid.CellsX + 1)) + x];
        if (seen == 0)
        {
            Vector3 point = new(Grid.Origin.X + (x * BuildGrid.CellSize), 0f, Grid.Origin.Y + (z * BuildGrid.CellSize));
            seen = GroundDistanceField.IsGroundClear(_terrain, x, z, point) ? (sbyte)1 : (sbyte)-1;
        }

        return seen > 0;
    }
}
