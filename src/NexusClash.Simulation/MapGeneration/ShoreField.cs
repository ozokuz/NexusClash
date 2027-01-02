using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>For each cell of timed ground that some marks close, the nearest ground that stays open and how far it is on foot. It follows from the Map, so it is no state.</summary>
internal sealed class ShoreField
{
    private const int Unreached = int.MaxValue;

    private readonly MapTerrain _terrain;
    private readonly int[] _cost;
    private readonly int[] _shore;

    /// <param name="closed">The marks that are closed then.</param>
    public ShoreField(MapTerrain terrain, int closed)
    {
        _terrain = terrain;
        _cost = new int[terrain.CellCount];
        _shore = new int[terrain.CellCount];
        System.Array.Fill(_cost, Unreached);
        CostBuckets open = new();
        for (int cell = 0; cell < _cost.Length; cell++)
        {
            if (HasRoom(cell, closed))
            {
                _cost[cell] = 0;
                _shore[cell] = cell;
                open.Enqueue(cell, 0);
            }
        }

        while (open.TryDequeue(out int cell, out int cost))
        {
            if (cost != _cost[cell])
            {
                continue;
            }

            foreach ((int next, int step) in StepsFrom(cell))
            {
                if (cost + step < _cost[next] && terrain.CanStep(cell, next))
                {
                    _cost[next] = cost + step;
                    _shore[next] = _shore[cell];
                    open.Enqueue(next, cost + step);
                }
            }
        }
    }

    /// <summary>The way from <paramref name="place"/> to ground that stays open, in metres: 0 for a place on such ground.</summary>
    public float MetresFrom(Vector3 place) =>
        _terrain.TryWorldToCell(place, out int x, out int z) && _cost[_terrain.Index(x, z)] is not Unreached and int cost ? cost / (float)GroundDistanceField.StraightCost : 0f;

    /// <summary>The middle of the nearest cell that stays open; <paramref name="place"/> itself where none can be reached.</summary>
    public Vector3 NearestTo(Vector3 place) =>
        _terrain.TryWorldToCell(place, out int x, out int z) && _cost[_terrain.Index(x, z)] != Unreached ? _terrain.CellCenter(_shore[_terrain.Index(x, z)]) : place;

    /// <summary>True when a Unit has room on <paramref name="cell"/>: nothing beside it is closed or blocked.</summary>
    private bool HasRoom(int cell, int closed)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!_terrain.InGrid(x + dx, z + dz) || _terrain.Index(x + dx, z + dz) is var near && (!_terrain.IsWalkable(near) || _terrain.IsClosed(near, closed)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private IEnumerable<(int Cell, int Cost)> StepsFrom(int cell)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dz != 0) && _terrain.InGrid(x + dx, z + dz))
                {
                    yield return (_terrain.Index(x + dx, z + dz), dx == 0 || dz == 0 ? GroundDistanceField.StraightCost : GroundDistanceField.DiagonalCost);
                }
            }
        }
    }
}
