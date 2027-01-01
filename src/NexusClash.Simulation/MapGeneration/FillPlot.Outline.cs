using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The uneven outline of a fill that is one mass (<see cref="FillLayoutRules.LongestStraightSide"/>). Clearings, ways and the squares kept free cut it along straight lines, so bays are bitten into the sides, and it bulges
/// where the ground before it needs not stay open. Ways, and clearings but for those round HQs and meadows, are never narrower than without, and the clearings of the HQs are evened out afterwards as for any fill.
/// </summary>
internal sealed partial class FillPlot
{
    /// <summary>By what share of its radius a clearing round an HQ or a meadow reaches further in one direction and less far in another, where the outline is uneven.</summary>
    private const float UnevenSwing = 0.25f;

    private bool IsUneven => Fill.IsMass && _layout.LongestStraightSide > 0f;

    /// <summary>The smallest bay or bulge, in metres. Smaller ones make a comb of it that from high up is as straight as before.</summary>
    private const double LeastBay = 2.5;

    /// <summary>The smallest where cover is missing.</summary>
    private const double SparingBay = 2;

    /// <summary>How many bays and bulges are tried at each side that is too straight.</summary>
    private const int BaysTried = 24;

    /// <summary>By how many cells a bay may cost more than another and still be taken by chance, so that not all are as small as they can be.</summary>
    private const double Whim = 8;

    /// <summary>How often the sides are looked over: a long one is broken up bit by bit.</summary>
    private const int Looks = 40;

    /// <summary>After how many of them a change will do that only moves a straight part elsewhere, where the next look may get at it.</summary>
    private const int FirstLooks = 3;

    /// <summary>How often bulges are tried all along the outline where cover is missing, and how many cells one has to promise.</summary>
    private const int GrowthRounds = 3;
    private const int LeastGain = 5;

    /// <summary>A mass of fewer pieces than this goes once the bays are cut. It was large enough before them, so it may be smaller than one that is laid.</summary>
    private int LeastLeft => (_layout.LeastMassPieces + 1) / 2;

    /// <summary>How far off the line between its ends a side may be and still look straight, in half metres: less than the steps of a slanted one, as it follows the grid.</summary>
    private const int OffLine = 3;

    /// <summary>One of the four edges of a cell: 0 towards less Z, 1 towards more X, 2 towards more Z and 3 towards less X. Followed round the mass, each leads towards what the next one faces.</summary>
    private readonly record struct Edge(int Cell, int Way)
    {
        public int Key => (Cell * 4) + Way;
        public int Ahead => (Way + 1) % 4;
    }

    /// <summary>For each edge (<see cref="Edge.Key"/>) the cell beyond it, -1 beyond the grid, and whether one steps onto that from there; made when they are first needed.</summary>
    private int[]? _beyond;
    private bool[]? _isStep;

    /// <summary>The middles of the edges that are followed, in half cells.</summary>
    private readonly List<(int X, int Z)> _along = [];

    /// <summary>When each edge was last followed, by the number of the count.</summary>
    private int[]? _followed;
    private int _counts;

    /// <summary>How many cells the mass should cover.</summary>
    private int _wanted;

    private void FindSteps()
    {
        if (_beyond != null)
        {
            return;
        }

        _beyond = new int[_covered.Length * 4];
        _isStep = new bool[_beyond.Length];
        _followed = new int[_beyond.Length];
        for (int key = 0; key < _beyond.Length; key++)
        {
            int cell = key / 4;
            int x = _terrain.XOf(cell) + (key % 4 == 1 ? 1 : key % 4 == 3 ? -1 : 0);
            int z = _terrain.ZOf(cell) + (key % 4 == 2 ? 1 : key % 4 == 0 ? -1 : 0);
            bool isOnGrid = x >= 0 && z >= 0 && x < _cellsX && z < _cellsZ;
            _beyond[key] = isOnGrid ? _terrain.Index(x, z) : -1;
            _isStep[key] = isOnGrid && _terrain.IsWalkable(_beyond[key]) && _terrain.CanStep(cell, _beyond[key]);
        }
    }

    private (int X, int Z) TwiceMiddleOf(Edge edge) =>
        ((2 * _terrain.XOf(edge.Cell)) + (edge.Way == 1 ? 2 : edge.Way == 3 ? 0 : 1), (2 * _terrain.ZOf(edge.Cell)) + (edge.Way == 2 ? 2 : edge.Way == 0 ? 0 : 1));

    /// <param name="wanted">How many cells the mass should cover.</param>
    /// <param name="lie">Where it comes most easily.</param>
    private void MakeUneven(int wanted, double[] lie)
    {
        if (!IsUneven)
        {
            return;
        }

        FindSteps();
        _wanted = wanted;
        BreakUp();
        if (Missing > 0)
        {
            Grow(lie);
            BreakUp();
        }
    }

    /// <summary>How many cells the mass covers less than it should.</summary>
    private int Missing => _wanted - _covered.Count(covered => covered);

    /// <summary>Cuts bays and makes bulges until no side is straight for too long.</summary>
    private void BreakUp()
    {
        int missing = Missing;
        bool[] isNext = new bool[_covered.Length];
        Array.Fill(isNext, true);
        bool isWhole = false;
        for (int look = 0; look < Looks; look++)
        {
            if (!isNext.Contains(true))
            {
                if (isWhole)
                {
                    return;
                }

                // Small masses that go may have met others at a corner, so all of it is looked over once more.
                MakeWhole(LeastLeft);
                isWhole = true;
                Array.Fill(isNext, true);
            }

            // After the first time only round the sides there was something to do at.
            bool[] isNow = isNext;
            isNext = new bool[_covered.Length];
            for (int cell = 0; cell < _covered.Length; cell++)
            {
                for (int way = 0; way < 4 && isNow[cell] && _covered[cell] && !IsDeep(cell); way++)
                {
                    List<Edge> side = StraightFrom(new Edge(cell, way));
                    if (side.Count > 0)
                    {
                        isWhole = false;
                        CellRect near = Near(side);
                        missing += Break(side, near, missing > 0, isStubborn: look >= FirstLooks);
                        foreach (int again in CellsIn(near))
                        {
                            isNext[again] = true;
                        }
                    }
                }
            }
        }

        MakeWhole(LeastLeft);
    }

    /// <summary>Gives back what the bays took, as far as the ground allows: new masses where it is thickest, and bulges all along the outline that make no side straight.</summary>
    private void Grow(double[] lie)
    {
        int missing = Missing;
        int radius = (int)SimMath.Ceiling(_layout.BayDepth);
        CellCounts taken = new(_cellsX, _cellsZ, cell => _covered[cell] || !CanCover(cell));
        int[] rooms = [.. Enumerable.Range(0, _covered.Length).Where(cell => taken.In(_terrain.XOf(cell) - radius, _terrain.XOf(cell) + radius, _terrain.ZOf(cell) - radius, _terrain.ZOf(cell) + radius) == 0)];
        foreach (int cell in rooms.OrderByDescending(cell => lie[cell]))
        {
            Edge middle = new(cell, 0);
            if (missing > 0 && !CellsRound(middle, radius + _layout.NarrowestGap + 1).Any(near => _covered[near]))
            {
                missing += Keep(Change(middle, radius, isBulge: true), near: null);
            }
        }

        for (int round = 0; round < GrowthRounds && missing > 0; round++)
        {
            HashSet<int> done = [];
            Edge[] edges = [.. Enumerable.Range(0, _covered.Length).Where(cell => _covered[cell] && !IsDeep(cell)).SelectMany(cell => Enumerable.Range(0, 4).Select(way => new Edge(cell, way))).Where(IsOutline)];
            foreach (Edge edge in edges.OrderBy(_ => _random.NextUInt64()))
            {
                double reach = _random.Range(LeastBay, _layout.BayDepth);
                if (missing <= 0 || done.Contains(edge.Cell) || !IsOutline(edge) || CellsRound(edge, reach).Count(cell => !_covered[cell] && CanCover(cell)) < LeastGain)
                {
                    continue;
                }

                // One try for each bit of outline as long as the bulge is wide.
                foreach (int cell in CellsRound(edge, LeastBay))
                {
                    done.Add(cell);
                }

                missing += Keep(Change(edge, reach, isBulge: true), Near([edge]));
            }
        }
    }

    /// <summary>Keeps what <see cref="Change"/> did where it covers more, closes no way and leaves no more sides straight <paramref name="near"/> it, or else undoes it. Returns how many cells that cost.</summary>
    private int Keep(List<int> changed, CellRect? near)
    {
        int lost = changed.Sum(cell => _covered[cell] ? -1 : 1);
        int after = lost < 0 && near is CellRect there ? CountStraight(there) : 0;
        Flip(changed);
        if (lost >= 0 || (near is CellRect here && after > CountStraight(here)) || ClosesAWay(changed))
        {
            return 0;
        }

        Flip(changed);
        return lost;
    }

    private IEnumerable<int> CellsRound(Edge middle, double radius)
    {
        (int middleX, int middleZ) = TwiceMiddleOf(middle);
        return CellsIn(Box(middle, (int)SimMath.Ceiling(radius))).Where(cell => IsWithin(cell, middleX, middleZ, radius));
    }

    private bool IsWithin(int cell, int middleX, int middleZ, double radius)
    {
        int dx = (2 * _terrain.XOf(cell)) + 1 - middleX;
        int dz = (2 * _terrain.ZOf(cell)) + 1 - middleZ;
        return (dx * dx) + (dz * dz) <= 4 * radius * radius;
    }

    /// <summary>As far round <paramref name="side"/> as a bay at either end of it reaches, and a part beyond it that is just too long.</summary>
    private CellRect Near(List<Edge> side) => Box(side[side.Count / 2], (int)SimMath.Ceiling(_layout.BayDepth + _layout.LongestStraightSide) + Fill.FootprintCells);

    /// <summary>The cells of the grid up to <paramref name="around"/> from the middle of an edge.</summary>
    private CellRect Box(Edge edge, int around)
    {
        (int middleX, int middleZ) = TwiceMiddleOf(edge);
        int minX = SimMath.Max(0, (middleX / 2) - around);
        int minZ = SimMath.Max(0, (middleZ / 2) - around);
        return new CellRect(minX, minZ, SimMath.Min(_cellsX, (middleX / 2) + around + 1) - minX, SimMath.Min(_cellsZ, (middleZ / 2) + around + 1) - minZ);
    }

    private IEnumerable<int> CellsIn(CellRect rect)
    {
        for (int z = rect.MinZ; z < rect.EndZ; z++)
        {
            for (int x = rect.MinX; x < rect.EndX; x++)
            {
                yield return _terrain.Index(x, z);
            }
        }
    }

    /// <summary>Breaks up a side with the bay or bulge that leaves the fewest straight and takes the least. Returns how many cells that cost; 0 as well when none helps.</summary>
    /// <param name="side">The side.</param>
    /// <param name="near">The ground it may change.</param>
    /// <param name="wantsMore">True when the mass should rather grow.</param>
    /// <param name="isStubborn">True when nothing helped so far, and a change will do that leaves as many straight.</param>
    private int Break(List<Edge> side, CellRect near, bool wantsMore, bool isStubborn)
    {
        List<(double Least, int Lost, List<int> Changed)> tries = [];
        for (int tried = 0; tried < BaysTried; tried++)
        {
            Edge middle = side[_random.Next(0, side.Count)];
            double radius = _random.Range(wantsMore ? SparingBay : LeastBay, _layout.BayDepth);
            double whim = wantsMore ? 0 : _random.Range(0, Whim);
            List<int> changed = Change(middle, radius, isBulge: _random.NextBool());
            if (changed.Count > 0)
            {
                int lost = changed.Sum(cell => _covered[cell] ? -1 : 1);
                tries.Add((whim + (wantsMore ? lost : SimMath.Abs(lost)), lost, changed));
                Flip(changed);
            }
        }

        // The sides it leaves straight and the small masses it cuts off only add to what a try costs, so once one is cheaper than the rest can be, those need not be looked at.
        int before = CountStraight(near);
        double leastCost = double.MaxValue;
        int lostByBest = 0;
        List<int> best = [];
        foreach ((double least, int lost, List<int> changed) in tries.OrderBy(way => way.Least).TakeWhile(way => way.Least < leastCost))
        {
            Flip(changed);
            int after = CountStraight(near);
            bool helps = after < before || (isStubborn && after == before);
            int small = helps ? TooSmallRound(changed) : 0;
            Flip(changed);
            double cost = least + (after * 0.5) + small;
            if (helps && cost < leastCost && !ClosesAWay(changed))
            {
                (leastCost, lostByBest, best) = (cost, lost + small, changed);
            }
        }

        Flip(best);
        return lostByBest;
    }

    /// <summary>How many cells lie in masses beside <paramref name="changed"/> that are too small to stay.</summary>
    private int TooSmallRound(List<int> changed)
    {
        int least = LeastLeft * Fill.FootprintCells * Fill.FootprintCells;
        int small = 0;
        HashSet<int> seen = [];
        foreach (int cell in changed.SelectMany(Beside).Where(cell => _covered[cell] && !seen.Contains(cell)))
        {
            List<int> part = [cell];
            HashSet<int> isIn = [cell];
            bool isLarge = false;
            for (int i = 0; i < part.Count && !isLarge; i++)
            {
                foreach (int next in Beside(part[i]).Where(next => _covered[next] && _terrain.CanStep(part[i], next) && isIn.Add(next)))
                {
                    // What was seen before and comes up again belongs to a large one.
                    isLarge |= seen.Contains(next);
                    part.Add(next);
                }

                isLarge |= part.Count >= least;
            }

            seen.UnionWith(part);
            small += isLarge ? 0 : part.Count;
        }

        return small;
    }

    /// <summary>True when cells among <paramref name="changed"/> would be covered between two bits of open ground that are joined right there now.</summary>
    private bool ClosesAWay(List<int> changed)
    {
        if (changed.TrueForAll(cell => _covered[cell]))
        {
            return false;
        }

        HashSet<int> near = [.. changed.SelectMany(Around), .. changed];
        HashSet<int> open = [.. near.Where(cell => !_covered[cell] && _terrain.IsWalkable(cell))];
        HashSet<int> left = [.. near.Where(cell => _covered[cell] == changed.Contains(cell) && _terrain.IsWalkable(cell))];
        while (left.Count > 0)
        {
            HashSet<int> joined = JoinedTo(left.First(), left);
            // All that was joined to it is still, but for what is covered now.
            if (open.Contains(joined.First()) && JoinedTo(joined.First(), open).Any(cell => left.Contains(cell) && !joined.Contains(cell)))
            {
                return true;
            }

            left.ExceptWith(joined);
        }

        return false;
    }

    private HashSet<int> JoinedTo(int first, HashSet<int> cells)
    {
        HashSet<int> joined = [first];
        Stack<int> left = new(joined);
        while (left.TryPop(out int at))
        {
            foreach (int next in Beside(at))
            {
                if (cells.Contains(next) && _terrain.CanStep(at, next) && joined.Add(next))
                {
                    left.Push(next);
                }
            }
        }

        return joined;
    }

    private void Flip(List<int> cells) => cells.ForEach(cell => _covered[cell] = !_covered[cell]);

    /// <summary>Bites a round bay at <paramref name="middle"/>, or lets the mass bulge there, and keeps it whole. Returns the cells that changed.</summary>
    private List<int> Change(Edge middle, double radius, bool isBulge)
    {
        (int middleX, int middleZ) = TwiceMiddleOf(middle);
        int[] cells = [.. CellsIn(Box(middle, (int)SimMath.Ceiling(radius) + Fill.FootprintCells))];
        bool[] before = Array.ConvertAll(cells, cell => _covered[cell]);
        foreach (int cell in cells)
        {
            if (IsWithin(cell, middleX, middleZ, radius))
            {
                _covered[cell] = isBulge && (_covered[cell] || CanCover(cell));
            }
        }

        // As MakeWhole does for all of it: what no whole piece covers is open, and what is too narrow to show is closed.
        KeepPieces(cells);
        int[] slits = Array.FindAll(cells, cell => !_covered[cell] && CanCover(cell) && !LiesInSquare(cell, _layout.NarrowestGap, isCovered: false));
        Array.ForEach(slits, cell => _covered[cell] = true);
        KeepPieces(cells);
        return [.. cells.Where((cell, i) => _covered[cell] != before[i])];
    }

    private void KeepPieces(int[] cells)
    {
        int[] loose = Array.FindAll(cells, cell => _covered[cell] && !LiesInSquare(cell, Fill.FootprintCells, isCovered: true));
        Array.ForEach(loose, cell => _covered[cell] = false);
    }

    /// <summary>True when <paramref name="cell"/> lies in some square of <paramref name="width"/> cells full of the mass on one level, or else of open ground.</summary>
    private bool LiesInSquare(int cell, int width, bool isCovered)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        for (int firstZ = SimMath.Max(0, z - width + 1); firstZ <= SimMath.Min(z, _cellsZ - width); firstZ++)
        {
            for (int firstX = SimMath.Max(0, x - width + 1); firstX <= SimMath.Min(x, _cellsX - width); firstX++)
            {
                if (IsFull((firstZ * _cellsX) + firstX))
                {
                    return true;
                }
            }
        }

        return false;

        bool IsFull(int first)
        {
            if (isCovered && !_levelSquares![first])
            {
                return false;
            }

            for (int row = first; row < first + (width * _cellsX); row += _cellsX)
            {
                for (int at = row; at < row + width; at++)
                {
                    if (_covered[at] != isCovered || (!isCovered && !_terrain.IsWalkable(at)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>How many edges of the cells <paramref name="near"/> begin a part of the outline that is straight for too long.</summary>
    private int CountStraight(CellRect near)
    {
        int count = 0;
        int most = MostSteps;
        _counts++;
        for (int z = near.MinZ; z < near.EndZ; z++)
        {
            for (int cell = (z * _cellsX) + near.MinX; cell < (z * _cellsX) + near.EndX; cell++)
            {
                for (int way = 0; way < 4 && _covered[cell]; way++)
                {
                    Edge first = new(cell, way);
                    if (!IsOutline(first) || _followed![first.Key] == _counts)
                    {
                        continue;
                    }

                    // Each outline is followed once, and some way on where it comes upon what was followed before or leaves this ground.
                    _along.Clear();
                    int starts = 0;
                    for (Edge? next = first; next is Edge edge && _along.Count < starts + most; next = After(edge))
                    {
                        if (_along.Count == starts && _followed[edge.Key] != _counts && near.Contains(_terrain.XOf(edge.Cell), _terrain.ZOf(edge.Cell)))
                        {
                            _followed[edge.Key] = _counts;
                            starts++;
                        }

                        _along.Add(TwiceMiddleOf(edge));
                    }

                    for (int start = 0; start < starts; start++)
                    {
                        count += StraightSteps(start) > 0 ? 1 : 0;
                    }
                }
            }
        }

        return count;
    }

    /// <summary>True for a cell with the mass on all four sides.</summary>
    private bool IsDeep(int cell)
    {
        for (int way = 0; way < 4; way++)
        {
            int beyond = _beyond![new Edge(cell, way).Key];
            if (beyond < 0 || !_covered[beyond])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>How many edges of the outline are looked at for one side. A slanted one takes up to half as many again as it is long, and one that is straight for longer still is broken up in parts.</summary>
    private int MostSteps => (int)(_layout.LongestStraightSide * 3);

    /// <summary>The part of the outline from <paramref name="first"/> on that is straight for too long; empty when there is none, or <paramref name="first"/> isn't part of it.</summary>
    private List<Edge> StraightFrom(Edge first)
    {
        if (!IsOutline(first))
        {
            return [];
        }

        _along.Clear();
        for (Edge? next = first; next is Edge edge && _along.Count < MostSteps; next = After(edge))
        {
            _along.Add(TwiceMiddleOf(edge));
        }

        List<Edge> side = [];
        int steps = StraightSteps(0);
        for (Edge? next = first; next is Edge edge && side.Count < steps; next = After(edge))
        {
            side.Add(edge);
        }

        return side;
    }

    /// <summary>How the outline goes on, towards the mass first: where two meet at a corner, each keeps to its own. Null where it ends at a cliff or the edge of the Map.</summary>
    private Edge? After(Edge edge)
    {
        Edge next = new(edge.Cell, edge.Ahead);
        if (IsOutline(next))
        {
            return next;
        }

        int ahead = _beyond![next.Key];
        if (ahead < 0)
        {
            return null;
        }

        next = new Edge(ahead, edge.Way);
        if (IsOutline(next))
        {
            return next;
        }

        int aside = _beyond[next.Key];
        next = new Edge(aside, (edge.Way + 3) % 4);
        return aside >= 0 && IsOutline(next) ? next : null;
    }

    /// <summary>True for an edge of the mass towards open ground one steps onto from there. A cliff, a wall and the edge of the Map may be as straight as they are.</summary>
    private bool IsOutline(Edge edge) => _covered[edge.Cell] && _isStep![edge.Key] && !_covered[_beyond![edge.Key]];

    /// <summary>How many edges from number <paramref name="first"/> of those followed are the shortest part that is straight for too long; 0 when none is.</summary>
    private int StraightSteps(int first)
    {
        // Half an edge more at either end.
        float most = 2f * (_layout.LongestStraightSide - 1f);
        int end = SimMath.Min(_along.Count, first + MostSteps);
        for (int last = first + (int)(most * 0.5f); last < end; last++)
        {
            int lineX = _along[last].X - _along[first].X;
            int lineZ = _along[last].Z - _along[first].Z;
            int squared = (lineX * lineX) + (lineZ * lineZ);
            if (squared > most * most && IsStraight(lineX, lineZ, OffLine * OffLine * squared, last))
            {
                return last - first + 1;
            }
        }

        return 0;

        bool IsStraight(int lineX, int lineZ, int mostOff, int last)
        {
            for (int at = first + 1; at < last; at++)
            {
                int off = 2 * ((lineX * (_along[at].Z - _along[first].Z)) - (lineZ * (_along[at].X - _along[first].X)));
                if (off * off > mostOff)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
