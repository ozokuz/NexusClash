using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Which of the ground that needs not stay open a fill covers, and where it is thin.</summary>
internal sealed partial class FillPlot
{
    /// <summary>How far into a closed part somebody may get before a piece has to stand in the way, in cells.</summary>
    private const int ClosedDepth = 2;

    /// <summary>The narrowest closed part: with <see cref="ClosedDepth"/> cells from either side there is still one between.</summary>
    private const int LeastWidth = (2 * ClosedDepth) + 1;

    /// <summary>The smallest thin part, in cells: a handful of pieces.</summary>
    private const int LeastThin = 60;

    /// <summary>How often the ground covered is measured to come near the share asked for.</summary>
    private const int Measures = 12;

    /// <summary>How many cells lie side by side with one.</summary>
    private const int Ways = 4;

    private readonly bool[] _covered;
    private readonly bool[] _closed;

    /// <summary>Covers <paramref name="sharePercent"/> of the Map, or all there is when that is less, the thickest country first.</summary>
    /// <param name="sharePercent">How much of the Map.</param>
    /// <param name="clearings">How far round each HQ nothing grows, in Seat order.</param>
    /// <param name="leanings">How much more easily something grows in reach of a first Resource Station of each, in shares of the whole range of <see cref="_lie"/>; less than 0 for less.</param>
    public void Cover(int sharePercent, float[] clearings, float[] leanings)
    {
        double[] lie = LieWithFirstWoods(clearings, leanings);
        int inside = Enumerable.Range(0, _terrain.CellCount).Count(_terrain.IsInside);
        int wanted = (int)((long)inside * sharePercent / 100);
        CoverBy(lie, wanted, fillsAll: false);

        // Spaces large enough to be a clearing get a path, and what then is still cut off is covered.
        foreach (List<int> pocket in Pockets().Where(pocket => pocket.Count >= _layout.LeastPocketCells))
        {
            TryLeadTo(new FillGround.Errand(_terrain.CellCenter(pocket[pocket.Count / 2]), System.Numerics.Vector2.Zero, MapTerrain.CellSize));
        }

        CoverBy(lie, wanted, fillsAll: true);
        MakeUneven(wanted, lie);
        Thin(lie);
    }

    private double[] LieWithFirstWoods(float[] clearings, float[] leanings)
    {
        double[] lie = [.. _lie];
        float near = _draft.Rules.StarterClusterMaxDistance + (StationReach * 0.5f);
        double firstWood = _layout.FirstWoodBonusPercent / 100.0;
        for (int side = 0; side < _draft.Sides.Count; side++)
        {
            GroundDistanceField walk = _draft.FieldFor(_draft.Sides[side]);
            for (int cell = 0; cell < lie.Length; cell++)
            {
                int way = walk.CostAt(cell);
                lie[cell] += (way <= (clearings[side] + _layout.FirstWood) * GroundDistanceField.StraightCost ? firstWood : 0)
                    + (way <= near * GroundDistanceField.StraightCost ? leanings[side] : 0);
            }
        }

        if (Fill.IsMass)
        {
            double edge = _layout.EdgeBonusPercent / 100.0;
            for (int cell = 0; cell < lie.Length; cell++)
            {
                lie[cell] += SimMath.Min(SimMath.Min(_terrain.XOf(cell), _cellsX - 1 - _terrain.XOf(cell)), SimMath.Min(_terrain.ZOf(cell), _cellsZ - 1 - _terrain.ZOf(cell))) < _layout.EdgeBelt ? edge : 0;
            }
        }

        return lie;
    }

    private void CoverBy(double[] lie, int wanted, bool fillsAll)
    {
        double low = 0;
        double high = lie.Max();
        double best = low;
        int nearest = int.MaxValue;
        for (int i = 0; i < Measures; i++)
        {
            double least = i == 0 ? low : (low + high) / 2;
            int covered = CoverAbove(lie, least, fillsAll);
            if (SimMath.Abs(covered - wanted) < nearest)
            {
                nearest = SimMath.Abs(covered - wanted);
                best = least;
            }

            if (covered > wanted)
            {
                low = least;
            }
            else if (i == 0)
            {
                break;
            }
            else
            {
                high = least;
            }
        }

        CoverAbove(lie, best, fillsAll);
    }

    /// <summary>Covers every cell above <paramref name="least"/> where that makes no belt too narrow for a piece, and the small spaces nobody would get into. Returns how many it covers.</summary>
    private int CoverAbove(double[] lie, double least, bool fillsAll)
    {
        bool[] wide = Widened(cell => CanCover(cell) && lie[cell] >= least, Fill.FootprintCells);
        for (int cell = 0; cell < _covered.Length; cell++)
        {
            _covered[cell] = wide[cell] && CanCover(cell);
        }

        foreach (List<int> pocket in Pockets())
        {
            if (fillsAll || pocket.Count < _layout.LeastPocketCells)
            {
                foreach (int cell in pocket.Where(cell => CanCover(cell) && lie[cell] >= 0))
                {
                    _covered[cell] = true;
                }
            }
        }

        if (Fill.IsMass)
        {
            MakeWhole(_layout.LeastMassPieces);
        }

        return _covered.Count(covered => covered);
    }

    private bool CanCover(int cell) => !_open[cell] && _terrain.IsWalkable(cell) && !_terrain.IsRamp(cell);

    /// <summary>The cells that lie in some square of <paramref name="width"/> cells full of those chosen. Ground nobody walks on fills a square as well.</summary>
    private bool[] Widened(Func<int, bool> isChosen, int width = LeastWidth)
    {
        // A square may reach over the edge of the grid, so there is one for each cell and for each of so many rows and columns before the first.
        int before = width - 1;
        CellCounts gaps = new(_cellsX, _cellsZ, cell => _terrain.IsWalkable(cell) && !isChosen(cell));
        int columns = _cellsX + before;
        CellCounts full = new(columns, _cellsZ + before, square => IsFull((square % columns) - before, (square / columns) - before));
        bool[] wide = new bool[_terrain.CellCount];
        for (int cell = 0; cell < wide.Length; cell++)
        {
            int x = _terrain.XOf(cell);
            int z = _terrain.ZOf(cell);
            wide[cell] = full.In(x, x + before, z, z + before) > 0;
        }

        return wide;

        bool IsFull(int x, int z) => gaps.In(x, x + before, z, z + before) == 0;
    }

    /// <summary>The parts of the open ground nobody walks to from an HQ.</summary>
    private List<List<int>> Pockets()
    {
        bool[] reached = Flood(_draft.HqCells, cell => !_covered[cell]);
        return PartsOf(cell => _terrain.IsWalkable(cell) && !_covered[cell] && !reached[cell]);
    }

    /// <summary>Chooses the thin parts: what is too narrow to close, and where the country is easiest next to open ground, away from the HQs, whose first wood is all alike.</summary>
    private void Thin(double[] lie)
    {
        if (Fill.IsMass)
        {
            _covered.CopyTo(_closed, 0);
            return;
        }

        int covered = _covered.Count(cell => cell);
        double[] ease = FillNoise.Make(_random, _cellsX, _cellsZ, _featureSize + (_featureSize / 2));
        bool MayThin(int cell) => _covered[cell] && lie[cell] == _lie[cell];
        double[] order = [.. Enumerable.Range(0, _covered.Length).Where(MayThin).Select(cell => ease[cell]).OrderDescending()];
        int count = SimMath.Min(order.Length, (int)((long)covered * _layout.ThinPercent / 100));
        double least = count == 0 ? double.MaxValue : order[count - 1];
        bool[] thin = Widened(cell => MayThin(cell) && ease[cell] >= least);
        bool[] thick = Widened(cell => _covered[cell] && !thin[cell]);
        for (int cell = 0; cell < _closed.Length; cell++)
        {
            _closed[cell] = _covered[cell] && thick[cell] && !(thin[cell] && MayThin(cell));
        }

        // A thin part nobody can walk into, or one of two or three pieces, is closed like the rest, as far as it isn't too narrow for that.
        bool[] reached = Flood(_draft.HqCells, cell => !_closed[cell]);
        foreach (List<int> part in PartsOf(cell => _covered[cell] && !_closed[cell]))
        {
            if (part.Count < LeastThin || !reached[part[0]])
            {
                part.ForEach(cell => _closed[cell] = true);
            }
        }

        OpenNarrow();
    }

    /// <summary>What is too narrow to close counts as thin: its pieces stand loosely, and somebody walks between them.</summary>
    private void OpenNarrow()
    {
        if (Fill.IsMass)
        {
            return;
        }

        bool[] wide = Widened(cell => _closed[cell]);
        for (int cell = 0; cell < _closed.Length; cell++)
        {
            _closed[cell] &= wide[cell];
        }
    }

    /// <summary>The cells somebody walks to from <paramref name="starts"/> over those that <paramref name="isFree"/>, side by side: two that only meet at a corner are not joined.</summary>
    private bool[] Flood(IEnumerable<int> starts, Func<int, bool> isFree)
    {
        bool[] reached = new bool[_terrain.CellCount];
        Stack<int> left = new();
        foreach (int start in starts)
        {
            reached[start] = true;
            left.Push(start);
        }

        while (left.TryPop(out int at))
        {
            for (int way = 0; way < Ways; way++)
            {
                int next = BesideTo(at, way);
                if (next >= 0 && !reached[next] && isFree(next) && _terrain.CanStep(at, next))
                {
                    reached[next] = true;
                    left.Push(next);
                }
            }
        }

        return reached;
    }

    /// <summary>The separate parts of the ground where <paramref name="isIn"/>, in the order of their first cells.</summary>
    private List<List<int>> PartsOf(Func<int, bool> isIn)
    {
        bool[] seen = new bool[_terrain.CellCount];
        List<List<int>> parts = [];
        for (int first = 0; first < seen.Length; first++)
        {
            if (seen[first] || !isIn(first))
            {
                continue;
            }

            seen[first] = true;
            List<int> part = [first];
            for (int i = 0; i < part.Count; i++)
            {
                for (int way = 0; way < Ways; way++)
                {
                    int next = BesideTo(part[i], way);
                    if (next >= 0 && !seen[next] && isIn(next) && _terrain.CanStep(part[i], next))
                    {
                        seen[next] = true;
                        part.Add(next);
                    }
                }
            }

            parts.Add(part);
        }

        return parts;
    }

    /// <summary>The cells side by side with <paramref name="cell"/>.</summary>
    private IEnumerable<int> Beside(int cell)
    {
        for (int way = 0; way < Ways; way++)
        {
            if (BesideTo(cell, way) is >= 0 and int next)
            {
                yield return next;
            }
        }
    }

    /// <summary>The cell beside <paramref name="cell"/> on one of its four sides, or -1 off the grid. The floods ask for it millions of times.</summary>
    private int BesideTo(int cell, int way) => way switch
    {
        0 => cell % _cellsX > 0 ? cell - 1 : -1,
        1 => cell % _cellsX < _cellsX - 1 ? cell + 1 : -1,
        2 => cell - _cellsX,
        _ => cell + _cellsX < _terrain.CellCount ? cell + _cellsX : -1,
    };
}
