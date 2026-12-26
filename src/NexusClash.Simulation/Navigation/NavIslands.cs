using System;
using System.Collections.Generic;
using DotRecast.Detour;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// Which polygons of a navmesh hang together, so "is there a way" needs no search. Links nearly always go both ways, but Detour stops at a few
/// for one edge and nothing promises it. A navmesh with a link that has no way back therefore has no islands at all, and every question goes to a search.
/// </summary>
internal sealed class NavIslands
{
    /// <summary>The island of each polygon, from 1; tile by tile. Null when the navmesh has a link that goes one way only.</summary>
    private readonly int[]? _islandOf;
    private readonly int[] _firstPoly;

    /// <param name="closed">Polygons with one of these flags belong to no island.</param>
    public NavIslands(DtNavMesh navMesh, ushort closed = 0)
    {
        var tiles = new DtMeshTile[navMesh.GetMaxTiles()];
        _firstPoly = new int[tiles.Length];
        int count = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = navMesh.GetTile(i);
            _firstPoly[i] = count;
            count += tiles[i].data?.header.polyCount ?? 0;
        }

        int[] islandOf = new int[count];
        int islands = 0;
        Stack<long> reached = new();
        foreach (DtMeshTile tile in tiles)
        {
            for (int poly = 0; poly < (tile.data?.header.polyCount ?? 0); poly++)
            {
                long first = navMesh.GetPolyRefBase(tile) | (long)poly;
                if (islandOf[IndexOf(first)] != 0 || (tile.data!.polys[poly].flags & closed) != 0)
                {
                    continue;
                }

                islandOf[IndexOf(first)] = ++islands;
                reached.Push(first);
                while (reached.TryPop(out long from))
                {
                    if (!TrySpread(tiles, from, islands, islandOf, reached, closed))
                    {
                        return;
                    }
                }
            }
        }

        _islandOf = islandOf;
    }

    /// <summary>The number of the island <paramref name="polyRef"/> belongs to, or 0 when that isn't known.</summary>
    public int IslandOf(long polyRef) => _islandOf?[IndexOf(polyRef)] ?? 0;

    /// <summary>Puts every neighbour of <paramref name="from"/> on its island; false when one has no link back.</summary>
    private bool TrySpread(DtMeshTile[] tiles, long from, int island, int[] islandOf, Stack<long> reached, ushort closed)
    {
        DtDetour.DecodePolyId(from, out _, out int tileIndex, out int poly);
        DtMeshTile tile = tiles[tileIndex];
        for (int i = tile.data.polys[poly].firstLink; i != DtDetour.DT_NULL_LINK; i = tile.links[i].next)
        {
            long to = tile.links[i].refs;
            if (to == 0)
            {
                continue;
            }

            if (!HasLink(tiles, to, from))
            {
                return false;
            }

            if (islandOf[IndexOf(to)] == 0 && (closed == 0 || (PolyOf(tiles, to).flags & closed) == 0))
            {
                islandOf[IndexOf(to)] = island;
                reached.Push(to);
            }
        }

        return true;
    }

    private static DtPoly PolyOf(DtMeshTile[] tiles, long polyRef)
    {
        DtDetour.DecodePolyId(polyRef, out _, out int tile, out int poly);
        return tiles[tile].data.polys[poly];
    }

    private static bool HasLink(DtMeshTile[] tiles, long from, long to)
    {
        DtDetour.DecodePolyId(from, out _, out int tileIndex, out int poly);
        DtMeshTile tile = tiles[tileIndex];
        for (int i = tile.data.polys[poly].firstLink; i != DtDetour.DT_NULL_LINK; i = tile.links[i].next)
        {
            if (tile.links[i].refs == to)
            {
                return true;
            }
        }

        return false;
    }

    private int IndexOf(long polyRef)
    {
        DtDetour.DecodePolyId(polyRef, out _, out int tile, out int poly);
        return _firstPoly[tile] + poly;
    }
}
