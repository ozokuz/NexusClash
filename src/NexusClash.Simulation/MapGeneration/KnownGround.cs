using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The ground of a match with a fill as somebody knows it: the pieces they know to stand and the buildings in their way, laid on the cells. It tells which ways are open,
/// which ground they join, and what has to go for one that is closed. What isn't laid counts as open.
/// </summary>
internal sealed class KnownGround(MapTerrain terrain)
{
    private const int Built = -1;

    /// <summary>
    /// Whether anybody can stand on a corner, by which of the four cells round it are covered, each a bit: beside a piece and past the end of one, and in a gap of one metre, but
    /// neither on the seam of two pieces nor where two touch with their corners.
    /// </summary>
    private static readonly ImmutableArray<bool> _isOpen = [.. Enumerable.Range(0, 16).Select(round => BitOperations.PopCount((uint)round) is var covered && (covered < 2 || (covered == 2 && round is not 0b1001 and not 0b0110)))];

    /// <summary>The cells on one side of a corner, each a bit. Where nothing stands on one of the four sides the corner is open, whatever stands on the other.</summary>
    private static readonly ImmutableArray<int> _sides = [0b0011, 0b0101, 0b1010, 0b1100];

    /// <summary>On each cell the number of the piece that covers it, counted from 1; 0 for open ground, and <see cref="Built"/> under a building.</summary>
    private readonly int[] _cover = new int[terrain.CellCount];
    private readonly List<NavFootprint> _pieces = [];

    /// <summary>The numbers of the pieces that lie under another on a cell: pieces of a fill may overlap.</summary>
    private readonly Dictionary<int, List<int>> _under = [];

    /// <summary>The cells over which nobody cuts a way, though Units may walk there now.</summary>
    private readonly bool[] _spared = new bool[terrain.CellCount];

    /// <summary>How long each piece takes whoever asked last, and what <see cref="FindClosing"/> found and tries.</summary>
    private readonly List<float> _seconds = [];
    private readonly List<int> _closing = [];
    private readonly List<int> _needed = [];
    private bool[]? _open;
    private int[]? _islands;

    /// <summary>Lays <paramref name="pieces"/>, which are numbered from 0 on in that order, and <paramref name="buildings"/> in place of what lay there.</summary>
    /// <param name="spared">Ground that counts as open, but over which no way is cut.</param>
    public void Lay(IEnumerable<NavFootprint> pieces, IEnumerable<NavFootprint> buildings, IEnumerable<NavFootprint>? spared = null)
    {
        (_open, _islands) = (null, null);
        Array.Clear(_cover);
        Array.Clear(_spared);
        _pieces.Clear();
        _under.Clear();
        foreach (NavFootprint piece in pieces)
        {
            _pieces.Add(piece);
            Lay(piece, _pieces.Count);
        }

        foreach (NavFootprint building in buildings)
        {
            Lay(building, Built);
        }

        foreach (NavFootprint ground in spared ?? [])
        {
            foreach (int cell in CellsUnder(ground))
            {
                _spared[cell] = true;
            }
        }
    }

    public bool IsBuilt(int cell) => _cover[cell] == Built;

    /// <summary>The number of the piece on <paramref name="cell"/>, or null.</summary>
    public int? PieceOn(int cell) => _cover[cell] > 0 ? _cover[cell] - 1 : null;

    /// <summary>The open ways from the nearest of what stands on <paramref name="sources"/>.</summary>
    public GroundDistanceField OpenFrom(params IReadOnlyList<NavFootprint> sources) => GroundDistanceField.Around(terrain, sources, OpenCorners);

    /// <summary>The same for those who cut their way: each metre of a piece costs as much as they could walk while they clear it.</summary>
    /// <param name="secondsToRemove">How long the piece of that number takes one of them.</param>
    /// <param name="metersPerSecond">How far they walk meanwhile.</param>
    public GroundDistanceField CutFrom(IReadOnlyList<NavFootprint> sources, Func<int, float> secondsToRemove, float metersPerSecond)
    {
        TakeSeconds(secondsToRemove);
        bool[] clear = GroundDistanceField.ClearCorners(terrain, null);
        int[] tolls = new int[clear.Length];
        int largest = 0;
        for (int z = 1; z < terrain.CellsZ; z++)
        {
            for (int x = 1; x < terrain.CellsX; x++)
            {
                int corner = (z * (terrain.CellsX + 1)) + x;
                if (!clear[corner] || !FindClosing(corner, null))
                {
                    clear[corner] = false;
                    continue;
                }

                float seconds = 0f;
                foreach (int piece in _closing)
                {
                    seconds += _seconds[piece] / _pieces[piece].Size.X;
                }

                tolls[corner] = (int)SimMath.Ceiling(seconds * metersPerSecond * GroundDistanceField.StraightCost);
                largest = SimMath.Max(largest, tolls[corner]);
            }
        }

        return GroundDistanceField.Around(terrain, sources, clear, tolls, largest);
    }

    private void TakeSeconds(Func<int, float> secondsToRemove)
    {
        _seconds.Clear();
        for (int piece = 0; piece < _pieces.Count; piece++)
        {
            _seconds.Add(secondsToRemove(piece));
        }
    }

    /// <summary>The numbers of the pieces that have to go for the <paramref name="way"/> over those corners, the first on it first. Once they are gone it is open from end to end.</summary>
    /// <param name="secondsToRemove">How long each takes: where it is enough that one of several goes, it is the quickest.</param>
    public List<int> PiecesOn(List<int> way, Func<int, float> secondsToRemove)
    {
        TakeSeconds(secondsToRemove);
        List<int> pieces = [];
        int cornersX = terrain.CellsX + 1;
        for (int i = 0; i < way.Count; i++)
        {
            int step = i == 0 ? 0 : way[i] - way[i - 1];
            if (Math.Abs(step) is not 0 and not 1 && Math.Abs(step) != cornersX)
            {
                // Nobody steps aslant between two pieces that touch, so one of the two corners beside the step has to be open as well: that for which less has to go.
                int along = step > 0 ? cornersX : -cornersX;
                bool canPassOne = FindClosing(way[i - 1] + along, pieces);
                List<int> one = [.. _closing];
                bool canPassOther = FindClosing(way[i] - along, pieces);
                pieces.AddRange(canPassOne && (!canPassOther || one.Sum(piece => _seconds[piece]) <= _closing.Sum(piece => _seconds[piece])) ? one : _closing);
            }

            FindClosing(way[i], pieces);
            pieces.AddRange(_closing);
        }

        return pieces;
    }

    /// <summary>
    /// Puts into <see cref="_closing"/> those pieces that have to go before anybody can stand on <paramref name="corner"/>, when those in <paramref name="gone"/> do as well: what takes least of all
    /// that would be enough. False when nothing is. It is asked for every corner of a Map, so it makes nothing anew.
    /// </summary>
    private bool FindClosing(int corner, List<int>? gone)
    {
        _closing.Clear();
        (int a, int b, int c, int d) = CellsRound(corner);
        ReadOnlySpan<int> cells = [a, b, c, d];

        // Each bit is a cell: what stands there for good, and what could go.
        int forGood = 0;
        int covered = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            forGood |= IsClosedForGood(cells[i]) ? 1 << i : 0;
            covered |= _cover[cells[i]] > 0 ? 1 << i : 0;
        }

        covered &= ~forGood;
        if (_isOpen[forGood | covered])
        {
            return true;
        }

        if (!_isOpen[forGood])
        {
            return false;
        }

        (float Seconds, int Pieces) least = (float.PositiveInfinity, 0);
        foreach (int cleared in _sides)
        {
            if ((cleared & forGood) != 0)
            {
                continue;
            }

            _needed.Clear();
            float seconds = 0f;
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cleared & covered & (1 << i)) == 0)
                {
                    continue;
                }

                List<int>? under = _under.Count > 0 && _under.TryGetValue(cells[i], out List<int>? below) ? below : null;
                for (int layer = -1; layer < (under?.Count ?? 0); layer++)
                {
                    int piece = layer < 0 ? _cover[cells[i]] - 1 : under![layer];
                    if (gone?.Contains(piece) != true && !_needed.Contains(piece))
                    {
                        _needed.Add(piece);
                        seconds += _seconds[piece];
                    }
                }
            }

            if ((seconds, _needed.Count).CompareTo(least) < 0)
            {
                least = (seconds, _needed.Count);
                _closing.Clear();
                _closing.AddRange(_needed);
            }
        }

        return true;
    }

    public Vector3 PointAt(int corner) =>
        new(terrain.Origin.X + (corner % (terrain.CellsX + 1) * MapTerrain.CellSize), 0f, terrain.Origin.Y + (corner / (terrain.CellsX + 1) * MapTerrain.CellSize));

    /// <summary>Adds to <paramref name="found"/> the numbers of the pieces on <paramref name="ground"/> or nearer to it than <paramref name="padding"/>, each once.</summary>
    public void FindPieces(NavFootprint ground, float padding, List<int> found)
    {
        terrain.CellRange(ground.Center, (ground.Size.X * 0.5f) + padding, (ground.Size.Y * 0.5f) + padding, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(terrain.CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(terrain.CellsX - 1, maxX); x++)
            {
                int cell = terrain.Index(x, z);
                if (PieceOn(cell) is int piece && !found.Contains(piece))
                {
                    found.Add(piece);
                }

                if (_under.TryGetValue(cell, out List<int>? under))
                {
                    found.AddRange(under.FindAll(below => !found.Contains(below)));
                }
            }
        }
    }

    /// <summary>
    /// Adds to <paramref name="found"/> the numbers of the islands of open ground within <paramref name="reach"/> of what stands on <paramref name="place"/>, each once: whoever stands
    /// on one can walk all over it, and to no other.
    /// </summary>
    public void FindIslands(NavFootprint place, float reach, List<int> found)
    {
        _islands ??= Islands(OpenCorners);
        foreach (int corner in GroundDistanceField.CornersNear(terrain, place.Center, place.Size, reach))
        {
            if (_islands[corner] is > 0 and int island && !found.Contains(island))
            {
                found.Add(island);
            }
        }
    }

    private bool[] OpenCorners
    {
        get
        {
            if (_open == null)
            {
                bool[] clear = GroundDistanceField.ClearCorners(terrain, null);
                for (int z = 1; z < terrain.CellsZ; z++)
                {
                    for (int x = 1; x < terrain.CellsX; x++)
                    {
                        int corner = (z * (terrain.CellsX + 1)) + x;
                        (int a, int b, int c, int d) = CellsRound(corner);
                        clear[corner] &= _isOpen[(_cover[a] != 0 ? 1 : 0) | (_cover[b] != 0 ? 2 : 0) | (_cover[c] != 0 ? 4 : 0) | (_cover[d] != 0 ? 8 : 0)];
                    }
                }

                _open = clear;
            }

            return _open;
        }
    }

    /// <summary>A diagonal step needs both straight ones beside it, so straight steps alone find all that is joined.</summary>
    private int[] Islands(bool[] open)
    {
        int[] islands = new int[open.Length];
        int cornersX = terrain.CellsX + 1;
        Stack<int> next = [];
        int count = 0;
        for (int start = 0; start < open.Length; start++)
        {
            if (!open[start] || islands[start] != 0)
            {
                continue;
            }

            islands[start] = ++count;
            next.Push(start);
            while (next.TryPop(out int corner))
            {
                // A clear corner never lies on the grid's edge, so all four neighbours exist.
                Take(corner - cornersX);
                Take(corner - 1);
                Take(corner + 1);
                Take(corner + cornersX);
            }
        }

        return islands;

        void Take(int corner)
        {
            if (open[corner] && islands[corner] == 0)
            {
                islands[corner] = count;
                next.Push(corner);
            }
        }
    }

    private void Lay(NavFootprint ground, int number)
    {
        foreach (int cell in CellsUnder(ground))
        {
            if (PieceOn(cell) is int below)
            {
                if (!_under.TryGetValue(cell, out List<int>? under))
                {
                    _under.Add(cell, under = []);
                }

                under.Add(below);
            }

            _cover[cell] = number;
        }
    }

    private IEnumerable<int> CellsUnder(NavFootprint ground)
    {
        const float Slack = 0.05f;
        terrain.CellRange(ground.Center, (ground.Size.X * 0.5f) - Slack, (ground.Size.Y * 0.5f) - Slack, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(terrain.CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(terrain.CellsX - 1, maxX); x++)
            {
                yield return terrain.Index(x, z);
            }
        }
    }

    private bool IsClosedForGood(int cell) => _spared[cell] || _cover[cell] == Built;

    private (int A, int B, int C, int D) CellsRound(int corner)
    {
        int cell = corner - (corner / (terrain.CellsX + 1));
        return (cell - terrain.CellsX - 1, cell - terrain.CellsX, cell - 1, cell);
    }
}
