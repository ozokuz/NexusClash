using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// The walls <see cref="UnitAvoidance"/> keeps Units off (ADR 0015), each linked to its
/// neighbours along the boundary it belongs to. Footprint walls come first, four per footprint in
/// the order given, then terrain walls in the pathfinder's fixed order; that index order breaks
/// ties between walls equally far away. Both kinds sit in a grid; the terrain's is built once, the
/// footprints' whenever they change.
/// </summary>
internal sealed class AvoidanceWalls
{
    private const float CellSize = 8f;

    private readonly List<NavFootprint> _footprints = new();
    private readonly List<NavFootprint> _newFootprints = new();
    private WallGrid _footprintWalls = new([]);
    private WallGrid _terrainWalls = new([]);

    /// <summary>How many footprint walls there are: walls with a lower index keep a Unit's radius clear.</summary>
    public int FootprintWallCount => _footprintWalls.Count;

    public OrcaWall this[int index] => index < _footprintWalls.Count ? _footprintWalls[index] : _terrainWalls[index - _footprintWalls.Count];

    /// <summary>Takes the terrain's walls, linking the end of each to the start of the next where they meet.</summary>
    public void SetTerrain(IReadOnlyList<NavWall> walls)
    {
        ArgumentNullException.ThrowIfNull(walls);
        List<NavWall> kept = new();
        foreach (NavWall wall in walls)
        {
            if (wall.Start.X != wall.End.X || wall.Start.Z != wall.End.Z)
            {
                kept.Add(wall);
            }
        }

        // Where boundaries pinch, two walls may start (or end) at one point: the first in order wins.
        Dictionary<Vector3, int> startingAt = new();
        Dictionary<Vector3, int> endingAt = new();
        for (int i = 0; i < kept.Count; i++)
        {
            startingAt.TryAdd(kept[i].Start, i);
            endingAt.TryAdd(kept[i].End, i);
        }

        var linked = new OrcaWall[kept.Count];
        for (int i = 0; i < kept.Count; i++)
        {
            OrcaVector start = Flat(kept[i].Start);
            OrcaVector end = Flat(kept[i].End);
            int previous = endingAt.TryGetValue(kept[i].Start, out int p) && p != i ? p : -1;
            int next = startingAt.TryGetValue(kept[i].End, out int n) && n != i ? n : -1;
            OrcaVector previousStart = previous >= 0 ? Flat(kept[previous].Start) : default;
            OrcaVector nextEnd = next >= 0 ? Flat(kept[next].End) : default;
            linked[i] = new OrcaWall(
                start,
                end,
                (end - start).Normalized(),
                StartConvex: previous < 0 || LeftOf(previousStart, start, end) >= 0f,
                EndConvex: next < 0 || LeftOf(start, end, nextEnd) >= 0f,
                HasPrevious: previous >= 0,
                PreviousDirection: previous >= 0 ? (start - previousStart).Normalized() : default,
                HasNext: next >= 0,
                NextDirection: next >= 0 ? (nextEnd - end).Normalized() : default);
        }

        _terrainWalls = new WallGrid(linked);
    }

    /// <summary>Replaces the footprint walls with the outlines of <paramref name="footprints"/>, in the order given; nothing is built when they are the ones it has.</summary>
    public void SetFootprints(IEnumerable<NavFootprint> footprints)
    {
        ArgumentNullException.ThrowIfNull(footprints);
        _newFootprints.Clear();
        _newFootprints.AddRange(footprints);
        if (CollectionsMarshal.AsSpan(_newFootprints).SequenceEqual(CollectionsMarshal.AsSpan(_footprints)))
        {
            return;
        }

        _footprints.Clear();
        _footprints.AddRange(_newFootprints);
        List<OrcaWall> walls = new(_footprints.Count * 4);
        foreach (NavFootprint footprint in _footprints.SelectMany(footprint => footprint.Parts()))
        {
            Vector2[] corners = footprint.Corners();
            float doubleArea = 0f;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 a = corners[i];
                Vector2 b = corners[(i + 1) % corners.Length];
                doubleArea += (a.X * b.Y) - (b.X * a.Y);
            }

            if (doubleArea == 0f)
            {
                continue;
            }

            // Counter-clockwise (X right, Z up), so the ground outside lies on each wall's right.
            if (doubleArea < 0f)
            {
                Array.Reverse(corners);
            }

            int count = corners.Length;
            for (int i = 0; i < count; i++)
            {
                OrcaVector previous = Flat(corners[(i + count - 1) % count]);
                OrcaVector start = Flat(corners[i]);
                OrcaVector end = Flat(corners[(i + 1) % count]);
                OrcaVector next = Flat(corners[(i + 2) % count]);
                walls.Add(new OrcaWall(
                    start, end, (end - start).Normalized(), true, true, true, (start - previous).Normalized(), true, (next - end).Normalized()));
            }
        }

        _footprintWalls = new WallGrid(walls.ToArray());
    }

    /// <summary>
    /// Fills <paramref name="found"/> with every wall within <paramref name="range"/> of
    /// <paramref name="position"/> that faces it, nearest first, ties by index.
    /// </summary>
    public void Near(OrcaVector position, float range, List<(float DistanceSquared, int Index)> found)
    {
        found.Clear();
        _footprintWalls.Near(position, range, 0, found);
        _terrainWalls.Near(position, range, _footprintWalls.Count, found);
    }

    private static void Consider(OrcaWall wall, int index, OrcaVector position, float rangeSquared, List<(float DistanceSquared, int Index)> found)
    {
        // Only a wall with the Unit on its walkable side counts (RVO2 checks the same).
        if (LeftOf(wall.Start, wall.End, position) >= 0f)
        {
            return;
        }

        float distanceSquared = DistanceSquaredToSegment(wall.Start, wall.End, position);
        if (distanceSquared >= rangeSquared)
        {
            return;
        }

        int at = found.Count;
        while (at > 0 && (found[at - 1].DistanceSquared > distanceSquared
            || (found[at - 1].DistanceSquared == distanceSquared && found[at - 1].Index > index)))
        {
            at--;
        }

        found.Insert(at, (distanceSquared, index));
    }

    /// <summary>RVO2's leftOf: positive when <paramref name="c"/> lies left of the line from <paramref name="a"/> to <paramref name="b"/>.</summary>
    private static float LeftOf(OrcaVector a, OrcaVector b, OrcaVector c) => OrcaVector.Det(a - c, b - a);

    private static float DistanceSquaredToSegment(OrcaVector a, OrcaVector b, OrcaVector c)
    {
        OrcaVector ab = b - a;
        float r = ((c - a) * ab) / ab.LengthSquared;
        if (r < 0f)
        {
            return (c - a).LengthSquared;
        }

        if (r > 1f)
        {
            return (c - b).LengthSquared;
        }

        return (c - (a + (r * ab))).LengthSquared;
    }

    private static OrcaVector Flat(Vector3 point) => new(point.X, point.Z);

    private static OrcaVector Flat(Vector2 point) => new(point.X, point.Y);

    /// <summary>Walls listed in every cell their bounding box touches, ascending index per cell.</summary>
    private sealed class WallGrid
    {
        private readonly OrcaWall[] _walls;
        private readonly OrcaVector _origin;
        private readonly int _width;
        private readonly int _height;
        private readonly int[] _cellStart = [0];
        private readonly int[] _cellWalls = [];
        private readonly int[] _seenInQuery;
        private int _query;

        public WallGrid(OrcaWall[] walls)
        {
            _seenInQuery = new int[walls.Length];
            _walls = walls;
            if (walls.Length == 0)
            {
                return;
            }

            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (OrcaWall wall in _walls)
            {
                minX = SimMath.Min(minX, SimMath.Min(wall.Start.X, wall.End.X));
                minZ = SimMath.Min(minZ, SimMath.Min(wall.Start.Y, wall.End.Y));
                maxX = SimMath.Max(maxX, SimMath.Max(wall.Start.X, wall.End.X));
                maxZ = SimMath.Max(maxZ, SimMath.Max(wall.Start.Y, wall.End.Y));
            }

            _origin = new OrcaVector(minX, minZ);
            _width = (int)((maxX - minX) / CellSize) + 1;
            _height = (int)((maxZ - minZ) / CellSize) + 1;
            int cellCount = _width * _height;
            _cellStart = new int[cellCount + 1];
            for (int pass = 0; pass < 2; pass++)
            {
                int[] fill = pass == 0 ? _cellStart : (int[])_cellStart.Clone();
                for (int i = 0; i < _walls.Length; i++)
                {
                    OrcaWall wall = _walls[i];
                    (int x0, int z0) = CellOf(new OrcaVector(SimMath.Min(wall.Start.X, wall.End.X), SimMath.Min(wall.Start.Y, wall.End.Y)));
                    (int x1, int z1) = CellOf(new OrcaVector(SimMath.Max(wall.Start.X, wall.End.X), SimMath.Max(wall.Start.Y, wall.End.Y)));
                    for (int z = z0; z <= z1; z++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int cell = (z * _width) + x;
                            if (pass == 0)
                            {
                                fill[cell + 1]++;
                            }
                            else
                            {
                                _cellWalls[fill[cell]++] = i;
                            }
                        }
                    }
                }

                if (pass == 0)
                {
                    for (int c = 0; c < cellCount; c++)
                    {
                        _cellStart[c + 1] += _cellStart[c];
                    }

                    _cellWalls = new int[_cellStart[cellCount]];
                }
            }
        }

        public int Count => _walls.Length;

        public OrcaWall this[int index] => _walls[index];

        /// <summary>Adds the walls in range to <paramref name="found"/>, the first wall here as <paramref name="firstIndex"/>.</summary>
        public void Near(OrcaVector position, float range, int firstIndex, List<(float DistanceSquared, int Index)> found)
        {
            if (_walls.Length == 0)
            {
                return;
            }

            float rangeSquared = range * range;
            _query++;
            (int minX, int minZ) = CellOf(new OrcaVector(position.X - range, position.Y - range));
            (int maxX, int maxZ) = CellOf(new OrcaVector(position.X + range, position.Y + range));
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int cell = (z * _width) + x;
                    for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                    {
                        int wall = _cellWalls[k];
                        if (_seenInQuery[wall] != _query)
                        {
                            _seenInQuery[wall] = _query;
                            Consider(_walls[wall], firstIndex + wall, position, rangeSquared, found);
                        }
                    }
                }
            }
        }

        private (int X, int Z) CellOf(OrcaVector point)
        {
            int x = (int)SimMath.Floor((point.X - _origin.X) / CellSize);
            int z = (int)SimMath.Floor((point.Y - _origin.Y) / CellSize);
            return (SimMath.Clamp(x, 0, _width - 1), SimMath.Clamp(z, 0, _height - 1));
        }
    }
}
