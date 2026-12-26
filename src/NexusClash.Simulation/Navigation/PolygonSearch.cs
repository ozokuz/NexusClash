using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// The A* of <see cref="DtNavMeshQuery.FindPath(long, long, RcVec3f, RcVec3f, IDtQueryFilter, Span{long}, out int, int)"/> over one navmesh,
/// which finds the very same polygons several times faster. Detour sorts its whole open list again for every polygon it looks at, so an army
/// sent across a large Map cost a tick tens of milliseconds. Here the open list is a heap, and what is known of a polygon sits in an array.
///
/// It takes the same steps: polygons leave the open list by their cost, then by when they were first seen, and the costs are added up in the
/// same order, so ties fall the same way. It knows only what <see cref="DotRecastPathfinder"/> makes: every polygon is walkable at the same cost,
/// and none is an off-mesh connection.
/// </summary>
internal sealed class PolygonSearch
{
    /// <summary>A polygon at the edge of a tile is a place of its own for each side it is entered from; the first is for all ways within a tile.</summary>
    private const int EntriesPerPoly = 4;

    /// <summary><see cref="DtLink.side"/> of a link within a tile.</summary>
    private const byte InnerSide = 0xff;

    private readonly DtMeshTile[] _tiles;

    /// <summary>Where each tile's polygons start in <see cref="_placeOf"/>.</summary>
    private readonly int[] _firstEntry;

    /// <summary>The place in <see cref="_places"/> of each polygon and entry, if <see cref="_searchOf"/> says that this search made it.</summary>
    private readonly int[] _placeOf;
    private readonly int[] _searchOf;
    private int _search;

    private readonly List<Place> _places = [];

    /// <summary>A heap of the open places. The key holds the total cost above and the place below, so equal costs leave in the order of first sight. A place that got cheaper is in it twice, and the dearer entry is skipped.</summary>
    private readonly PriorityQueue<int, ulong> _open = new();

    public PolygonSearch(DtNavMesh navMesh)
    {
        _tiles = new DtMeshTile[navMesh.GetMaxTiles()];
        _firstEntry = new int[_tiles.Length];
        int entries = 0;
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i] = navMesh.GetTile(i);
            _firstEntry[i] = entries;
            entries += (_tiles[i].data?.header.polyCount ?? 0) * EntriesPerPoly;
        }

        _placeOf = new int[entries];
        _searchOf = new int[entries];
    }

    /// <summary>
    /// Writes the polygons from <paramref name="startRef"/> to <paramref name="endRef"/> into <paramref name="path"/> and returns how many: when there is
    /// no way, those to the polygon nearest <paramref name="end"/>; when there are too many, the first of them. Polygons with a flag of <paramref name="closed"/> are none.
    /// </summary>
    public int FindPath(long startRef, long endRef, RcVec3f start, RcVec3f end, Span<long> path, ushort closed = 0)
    {
        if (startRef == endRef)
        {
            path[0] = startRef;
            return 1;
        }

        _search++;
        _places.Clear();
        _open.Clear();
        float startTotal = RcVec3f.Distance(start, end) * DtDefaultQueryHeuristic.H_SCALE;
        int nearest = PlaceAt(startRef, 0, out _);
        ref Place first = ref At(nearest);
        first.Position = start;
        first.Total = startTotal;
        first.State = PlaceState.Open;
        _open.Enqueue(nearest, Key(startTotal, nearest));
        float nearestLeft = startTotal;
        while (_open.TryDequeue(out int from, out ulong key))
        {
            ref Place leaving = ref At(from);
            if (leaving.State != PlaceState.Open || Key(leaving.Total, from) != key)
            {
                continue;
            }

            leaving.State = PlaceState.Closed;
            if (leaving.Ref == endRef)
            {
                nearest = from;
                break;
            }

            // A copy: a new place may move the list.
            Place best = leaving;
            long cameFrom = best.Parent < 0 ? 0 : At(best.Parent).Ref;
            DtDetour.DecodePolyId(best.Ref, out _, out int tileIndex, out int polyIndex);
            DtMeshTile tile = _tiles[tileIndex];
            DtPoly poly = tile.data.polys[polyIndex];
            for (int i = poly.firstLink; i != DtDetour.DT_NULL_LINK; i = tile.links[i].next)
            {
                DtLink link = tile.links[i];
                if (link.refs == 0 || link.refs == cameFrom || (closed != 0 && IsClosed(link.refs, closed)))
                {
                    continue;
                }

                int to = PlaceAt(link.refs, link.side == InnerSide ? 0 : link.side >> 1, out bool isNew);
                ref Place place = ref At(to);
                if (isNew)
                {
                    place.Position = MiddleOfEdge(tile, poly, link.refs);
                }

                float cost = best.Cost + RcVec3f.Distance(best.Position, place.Position);
                float left = RcVec3f.Distance(place.Position, end);
                if (link.refs == endRef)
                {
                    cost += left;
                    left = 0f;
                }
                else
                {
                    left *= DtDefaultQueryHeuristic.H_SCALE;
                }

                float total = cost + left;
                if (!isNew && total >= place.Total)
                {
                    continue;
                }

                place.Parent = from;
                place.Cost = cost;
                place.Total = total;
                place.State = PlaceState.Open;
                _open.Enqueue(to, Key(total, to));
                if (left < nearestLeft)
                {
                    nearestLeft = left;
                    nearest = to;
                }
            }
        }

        return WriteWayTo(nearest, path);
    }

    private bool IsClosed(long polyRef, ushort closed)
    {
        DtDetour.DecodePolyId(polyRef, out _, out int tile, out int poly);
        return (_tiles[tile].data.polys[poly].flags & closed) != 0;
    }

    private int WriteWayTo(int last, Span<long> path)
    {
        int length = 0;
        for (int at = last; at >= 0; at = At(at).Parent)
        {
            length++;
        }

        int index = length;
        for (int at = last; at >= 0; at = At(at).Parent)
        {
            if (--index < path.Length)
            {
                path[index] = At(at).Ref;
            }
        }

        return SimMath.Min(length, path.Length);
    }

    private ref Place At(int place) => ref CollectionsMarshal.AsSpan(_places)[place];

    private int PlaceAt(long polyRef, int entry, out bool isNew)
    {
        DtDetour.DecodePolyId(polyRef, out _, out int tile, out int poly);
        int index = _firstEntry[tile] + (poly * EntriesPerPoly) + entry;
        isNew = _searchOf[index] != _search;
        if (isNew)
        {
            _searchOf[index] = _search;
            _placeOf[index] = _places.Count;
            _places.Add(new Place { Ref = polyRef, Parent = -1 });
        }

        return _placeOf[index];
    }

    /// <summary>The middle of the edge that <paramref name="poly"/> shares with <paramref name="neighbour"/>, by the first link between them.</summary>
    private static RcVec3f MiddleOfEdge(DtMeshTile tile, DtPoly poly, long neighbour)
    {
        int index = poly.firstLink;
        while (tile.links[index].refs != neighbour)
        {
            index = tile.links[index].next;
        }

        DtLink link = tile.links[index];
        float[] verts = tile.data.verts;
        int a = poly.verts[link.edge] * 3;
        int b = poly.verts[(link.edge + 1) % poly.vertCount] * 3;
        RcVec3f left = new(verts[a], verts[a + 1], verts[a + 2]);
        RcVec3f right = new(verts[b], verts[b + 1], verts[b + 2]);
        if (link.side != InnerSide && (link.bmin != 0 || link.bmax != 255))
        {
            // Only part of an edge between two tiles is shared.
            const float share = 1.0f / 255.0f;
            left = RcVec.Lerp(verts, a, b, link.bmin * share);
            right = RcVec.Lerp(verts, a, b, link.bmax * share);
        }

        return new RcVec3f((left.X + right.X) * 0.5f, (left.Y + right.Y) * 0.5f, (left.Z + right.Z) * 0.5f);
    }

    /// <summary>Sorts by cost, then by place: the bits of floats that aren't negative sort as the floats do.</summary>
    private static ulong Key(float total, int place) => ((ulong)BitConverter.SingleToUInt32Bits(total) << 32) | (uint)place;

    private enum PlaceState
    {
        New,
        Open,
        Closed,
    }

    /// <summary>A polygon as entered from one side, with the cheapest way there found so far.</summary>
    private struct Place
    {
        public long Ref;
        public RcVec3f Position;
        public float Cost;
        public float Total;
        public int Parent;
        public PlaceState State;
    }
}
