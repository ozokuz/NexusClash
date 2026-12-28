using System;
using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// Which sight sources reach which part of the Map, in tiles of <see cref="TileSize"/> metres, so that a question about a place looks only
/// at those near enough to matter. It never leaves one out that sees the place, and may name one that doesn't, or the same one twice.
/// </summary>
internal sealed class SightIndex
{
    private const float TileSize = 16f;

    /// <summary>More than what rounding can take from a distance.</summary>
    private const float Margin = 0.1f;

    private readonly Vector2 _origin;
    private readonly int _width;
    private readonly int _height;

    /// <summary>For each tile where its chain in <see cref="_links"/> begins; -1 for a tile nobody reaches.</summary>
    private readonly int[] _first;
    private readonly List<(int Source, int Next)> _links = new();

    public SightIndex(Vector2 origin, int cellsX, int cellsZ)
    {
        _origin = origin;
        _width = (int)SimMath.Ceiling(cellsX * FogOfWar.CellSize / TileSize);
        _height = (int)SimMath.Ceiling(cellsZ * FogOfWar.CellSize / TileSize);
        _first = new int[_width * _height];
    }

    /// <summary>Takes in <paramref name="sources"/> instead of those before, each reaching <paramref name="slack"/> further than its range.</summary>
    public void Fill(List<SightSource> sources, float slack)
    {
        Array.Fill(_first, -1);
        _links.Clear();
        for (int i = 0; i < sources.Count; i++)
        {
            SightSource source = sources[i];
            float reach = source.Range + slack + Margin;
            (int minX, int maxX, int minZ, int maxZ) = TilesOf(source.Position, new Vector2(reach, reach));
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    ref int first = ref _first[z * _width + x];
                    _links.Add((i, first));
                    first = _links.Count - 1;
                }
            }
        }
    }

    /// <summary>Puts into <paramref name="found"/> the numbers of the sources that may reach the rectangle <paramref name="half"/> to each side of <paramref name="center"/>.</summary>
    public void Find(Vector3 center, Vector2 half, List<int> found)
    {
        found.Clear();
        (int minX, int maxX, int minZ, int maxZ) = TilesOf(center, half);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                for (int link = _first[z * _width + x]; link >= 0; link = _links[link].Next)
                {
                    found.Add(_links[link].Source);
                }
            }
        }
    }

    /// <summary>The number of the tile <paramref name="place"/> is on.</summary>
    public int TileOf(Vector3 place) => (TileAt(place.Z - _origin.Y, _height) * _width) + TileAt(place.X - _origin.X, _width);

    /// <summary>False when no source reaches tile <paramref name="tile"/> or one beside it, so that nobody sees anything there that is smaller than a tile.</summary>
    public bool IsReachedAround(int tile)
    {
        int column = tile % _width;
        int row = tile / _width;
        for (int z = SimMath.Max(0, row - 1); z <= SimMath.Min(_height - 1, row + 1); z++)
        {
            for (int x = SimMath.Max(0, column - 1); x <= SimMath.Min(_width - 1, column + 1); x++)
            {
                if (_first[(z * _width) + x] >= 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The tiles a rectangle lies on; what is off the Map counts to the tile at its edge.</summary>
    private (int MinX, int MaxX, int MinZ, int MaxZ) TilesOf(Vector3 center, Vector2 half) => (
        TileAt(center.X - half.X - _origin.X, _width), TileAt(center.X + half.X - _origin.X, _width),
        TileAt(center.Z - half.Y - _origin.Y, _height), TileAt(center.Z + half.Y - _origin.Y, _height));

    private static int TileAt(float offset, int count) => SimMath.Clamp((int)SimMath.Floor(offset / TileSize), 0, count - 1);
}
