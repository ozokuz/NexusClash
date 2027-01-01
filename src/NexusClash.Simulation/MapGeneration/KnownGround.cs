using System;
using System.Collections.Generic;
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

    /// <summary>On each cell the number of the piece that covers it, counted from 1; 0 for open ground, and <see cref="Built"/> under a building.</summary>
    private readonly int[] _cover = new int[terrain.CellCount];
    private readonly List<NavFootprint> _pieces = [];

    /// <summary>The numbers of the pieces that lie under another on a cell: pieces of a fill may overlap.</summary>
    private readonly Dictionary<int, List<int>> _under = [];

    /// <summary>The cells over which nobody cuts a way, though Units may walk there now.</summary>
    private readonly bool[] _spared = new bool[terrain.CellCount];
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
        bool[] clear = GroundDistanceField.ClearCorners(terrain, null);
        int[] tolls = new int[clear.Length];
        int largest = 0;
        List<int> needed = [];
        foreach ((int corner, int a, int b, int c, int d) in ClosedCorners(clear))
        {
            needed.Clear();
            if (!FindClosing(corner, [], secondsToRemove, needed))
            {
                clear[corner] = false;
                continue;
            }

            float seconds = 0f;
            foreach (int piece in needed)
            {
                seconds += secondsToRemove(piece) / _pieces[piece].Size.X;
            }

            tolls[corner] = (int)SimMath.Ceiling(seconds * metersPerSecond * GroundDistanceField.StraightCost);
            largest = SimMath.Max(largest, tolls[corner]);
        }

        for (int z = 1; z < terrain.CellsZ; z++)
        {
            for (int x = 1; x < terrain.CellsX; x++)
            {
                int corner = (z * (terrain.CellsX + 1)) + x;
                (int a, int b, int c, int d) = CellsRound(corner);
                clear[corner] &= IsOpen(IsClosedForGood(a), IsClosedForGood(b), IsClosedForGood(c), IsClosedForGood(d));
            }
        }

        return GroundDistanceField.Around(terrain, sources, clear, tolls, largest);
    }

    /// <summary>The numbers of the pieces that have to go for the <paramref name="way"/> over those corners, the first on it first. Once they are gone it is open from end to end.</summary>
    /// <param name="secondsToRemove">How long each takes: where it is enough that one of several goes, it is the quickest.</param>
    public List<int> PiecesOn(List<int> way, Func<int, float> secondsToRemove)
    {
        List<int> pieces = [];
        int cornersX = terrain.CellsX + 1;
        for (int i = 0; i < way.Count; i++)
        {
            int step = i == 0 ? 0 : way[i] - way[i - 1];
            if (Math.Abs(step) is not 0 and not 1 && Math.Abs(step) != cornersX)
            {
                // Nobody steps aslant between two pieces that touch, so one of the two corners beside the step has to be open as well: that for which less has to go.
                int along = step > 0 ? cornersX : -cornersX;
                List<int> one = [];
                List<int> other = [];
                bool canPassOne = FindClosing(way[i - 1] + along, pieces, secondsToRemove, one);
                bool canPassOther = FindClosing(way[i] - along, pieces, secondsToRemove, other);
                pieces.AddRange(canPassOne && (!canPassOther || one.Sum(secondsToRemove) <= other.Sum(secondsToRemove)) ? one : other);
            }

            List<int> here = [];
            FindClosing(way[i], pieces, secondsToRemove, here);
            pieces.AddRange(here);
        }

        return pieces;
    }

    /// <summary>
    /// Adds to <paramref name="found"/> those pieces that have to go before anybody can stand on <paramref name="corner"/>, when those in <paramref name="gone"/> do as well: what takes least of all that
    /// would be enough. False when nothing is.
    /// </summary>
    private bool FindClosing(int corner, List<int> gone, Func<int, float> secondsToRemove, List<int> found)
    {
        (int a, int b, int c, int d) = CellsRound(corner);
        ReadOnlySpan<int> cells = [a, b, c, d];
        if (gone.Count == 0 && _under.Count == 0 && _cover[a] > 0 && _cover[a] == _cover[b] && _cover[a] == _cover[c] && _cover[a] == _cover[d] && !_spared[a] && !_spared[b] && !_spared[c] && !_spared[d])
        {
            found.Add(_cover[a] - 1);
            return true;
        }

        // Each bit is a cell that gets cleared.
        const int Everything = 15;
        (float Seconds, int Pieces) least = (float.PositiveInfinity, 0);
        List<int> needed = [];
        for (int cleared = 0; cleared <= Everything; cleared++)
        {
            needed.Clear();
            if (IsOpen(Stands(cells, 0), Stands(cells, 1), Stands(cells, 2), Stands(cells, 3)) && (needed.Sum(secondsToRemove), needed.Count) is var price && price.CompareTo(least) < 0)
            {
                least = price;
                found.Clear();
                found.AddRange(needed);
            }

            bool Stands(ReadOnlySpan<int> round, int i)
            {
                if (IsClosedForGood(round[i]))
                {
                    return true;
                }

                if (_cover[round[i]] == 0)
                {
                    return false;
                }

                bool stands = false;
                Take(_cover[round[i]] - 1);
                if (_under.TryGetValue(round[i], out List<int>? under))
                {
                    under.ForEach(Take);
                }

                return stands;

                void Take(int piece)
                {
                    if ((cleared & (1 << i)) == 0)
                    {
                        stands |= !gone.Contains(piece);
                    }
                    else if (!gone.Contains(piece) && !needed.Contains(piece))
                    {
                        needed.Add(piece);
                    }
                }
            }
        }

        return !float.IsInfinity(least.Seconds);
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
                foreach ((int corner, _, _, _, _) in ClosedCorners(clear))
                {
                    clear[corner] = false;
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

    /// <summary>Those of the <paramref name="clear"/> corners that nobody can stand on for what covers the four cells round them, with what that is.</summary>
    private IEnumerable<(int Corner, int A, int B, int C, int D)> ClosedCorners(bool[] clear)
    {
        for (int z = 1; z < terrain.CellsZ; z++)
        {
            for (int x = 1; x < terrain.CellsX; x++)
            {
                int corner = (z * (terrain.CellsX + 1)) + x;
                (int a, int b, int c, int d) = Round(corner);
                if (clear[corner] && !IsOpen(a != 0, b != 0, c != 0, d != 0))
                {
                    yield return (corner, a, b, c, d);
                }
            }
        }
    }

    /// <summary>What covers the four cells round a corner that isn't at the edge of the grid.</summary>
    private (int A, int B, int C, int D) Round(int corner)
    {
        (int a, int b, int c, int d) = CellsRound(corner);
        return (_cover[a], _cover[b], _cover[c], _cover[d]);
    }

    private (int A, int B, int C, int D) CellsRound(int corner)
    {
        int cell = corner - (corner / (terrain.CellsX + 1));
        return (cell - terrain.CellsX - 1, cell - terrain.CellsX, cell - 1, cell);
    }

    /// <summary>
    /// Whether anybody can stand on a corner, by which of the four cells round it are covered: beside a piece and past the end of one, and in a gap of one metre, but
    /// neither on the seam of two pieces nor where two touch with their corners.
    /// </summary>
    private static bool IsOpen(bool a, bool b, bool c, bool d) => (a ? 1 : 0) + (b ? 1 : 0) + (c ? 1 : 0) + (d ? 1 : 0) is var covered && (covered < 2 || (covered == 2 && a != d));
}
