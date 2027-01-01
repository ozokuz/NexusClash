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

    /// <summary>How many bays and bulges are tried at each side that is too straight.</summary>
    private const int BaysTried = 10;

    /// <summary>By how many cells a bay may cost more than another and still be taken by chance, so that not all are as small as they can be.</summary>
    private const double Whim = 8;

    /// <summary>How often the sides are looked over: a long one is broken up bit by bit.</summary>
    private const int Looks = 40;

    /// <summary>After how many of them a change will do that only moves a straight part elsewhere, where the next look may get at it.</summary>
    private const int FirstLooks = 3;

    /// <summary>How far off the line between its ends a side may be and still look straight, in half metres: less than the steps of a slanted one, as it follows the grid.</summary>
    private const int OffLine = 3;

    /// <summary>The edge of a covered cell towards open ground, from corner to corner of the grid. The mass lies on the side to which (<paramref name="StepX"/>, <paramref name="StepZ"/>) turns as X turns to Z.</summary>
    private readonly record struct Edge(int X, int Z, int StepX, int StepZ)
    {
        public Edge Turned(int toMass) => toMass == 0
            ? new Edge(X + StepX, Z + StepZ, StepX, StepZ)
            : new Edge(X + StepX, Z + StepZ, -StepZ * toMass, StepX * toMass);

        /// <summary>Where its middle lies, in half cells.</summary>
        public int TwiceX => (2 * X) + StepX;
        public int TwiceZ => (2 * Z) + StepZ;
    }

    private void MakeUneven()
    {
        if (!IsUneven)
        {
            return;
        }

        int missing = 0;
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
                MakeWhole();
                isWhole = true;
                Array.Fill(isNext, true);
            }

            // After the first time only round the sides there was something to do at.
            bool[] isNow = isNext;
            isNext = new bool[_covered.Length];
            for (int cell = 0; cell < _covered.Length; cell++)
            {
                for (int way = 0; way < 4 && isNow[cell] && _covered[cell]; way++)
                {
                    List<Edge> side = StraightFrom(EdgeOf(cell, way));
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

        MakeWhole();
    }

    /// <summary>As far round <paramref name="side"/> as a bay at either end of it reaches, and a part beyond it that is just too long.</summary>
    private CellRect Near(List<Edge> side)
    {
        Edge center = side[side.Count / 2];
        int around = (int)SimMath.Ceiling(_layout.BayDepth + _layout.LongestStraightSide) + Fill.FootprintCells;
        int minX = SimMath.Max(0, (center.TwiceX / 2) - around);
        int minZ = SimMath.Max(0, (center.TwiceZ / 2) - around);
        return new CellRect(minX, minZ, SimMath.Min(_cellsX, (center.TwiceX / 2) + around + 1) - minX, SimMath.Min(_cellsZ, (center.TwiceZ / 2) + around + 1) - minZ);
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
        int before = CountStraight(near);
        List<(double Cost, int Lost, List<int> Changed)> ways = [];
        for (int tried = 0; tried < BaysTried; tried++)
        {
            Edge middle = side[_random.Next(0, side.Count)];
            double radius = _random.Range(LeastBay, _layout.BayDepth);
            double whim = _random.Range(0, Whim);
            bool isBulge = _random.NextBool();
            List<int> changed = Change(middle, radius, isBulge);
            int lost = changed.Sum(cell => _covered[cell] ? -1 : 1);
            int after = changed.Count == 0 ? before : CountStraight(near);
            if (after < before || (isStubborn && after == before && changed.Count > 0))
            {
                ways.Add(((after * 0.5) + whim + (wantsMore ? lost : SimMath.Abs(lost)), lost, changed));
            }

            Flip(changed);
        }

        foreach ((_, int lost, List<int> changed) in ways.OrderBy(way => way.Cost))
        {
            if (!ClosesAWay(changed))
            {
                Flip(changed);
                return lost;
            }
        }

        return 0;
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
        int reach = (int)SimMath.Ceiling(radius) + Fill.FootprintCells;
        List<int> cells = [];
        for (int z = SimMath.Max(0, (middle.TwiceZ / 2) - reach); z <= SimMath.Min(_cellsZ - 1, (middle.TwiceZ / 2) + reach); z++)
        {
            for (int x = SimMath.Max(0, (middle.TwiceX / 2) - reach); x <= SimMath.Min(_cellsX - 1, (middle.TwiceX / 2) + reach); x++)
            {
                cells.Add(_terrain.Index(x, z));
            }
        }

        bool[] before = [.. cells.Select(cell => _covered[cell])];
        foreach (int cell in cells)
        {
            int dx = (2 * _terrain.XOf(cell)) + 1 - middle.TwiceX;
            int dz = (2 * _terrain.ZOf(cell)) + 1 - middle.TwiceZ;
            if ((dx * dx) + (dz * dz) <= 4 * radius * radius)
            {
                _covered[cell] = isBulge && (_covered[cell] || CanCover(cell));
            }
        }

        // As MakeWhole does for all of it: what no whole piece covers is open, and what is too narrow to show is closed.
        KeepPieces(cells);
        foreach (int cell in cells.Where(cell => !_covered[cell] && CanCover(cell) && !LiesInSquare(cell, _layout.NarrowestGap, near => !_covered[near] && _terrain.IsWalkable(near))).ToArray())
        {
            _covered[cell] = true;
        }

        KeepPieces(cells);
        return [.. cells.Where((cell, i) => _covered[cell] != before[i])];
    }

    private void KeepPieces(List<int> cells)
    {
        foreach (int cell in cells.Where(cell => _covered[cell] && !LiesInSquare(cell, Fill.FootprintCells, near => _covered[near], isOnOneLevel: true)).ToArray())
        {
            _covered[cell] = false;
        }
    }

    /// <summary>True when <paramref name="cell"/> lies in some square of <paramref name="width"/> cells full of those chosen.</summary>
    private bool LiesInSquare(int cell, int width, Func<int, bool> isChosen, bool isOnOneLevel = false)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        for (int firstZ = SimMath.Max(0, z - width + 1); firstZ <= SimMath.Min(z, _cellsZ - width); firstZ++)
        {
            for (int firstX = SimMath.Max(0, x - width + 1); firstX <= SimMath.Min(x, _cellsX - width); firstX++)
            {
                int first = _terrain.Index(firstX, firstZ);
                if ((!isOnOneLevel || _levelSquares![first]) && IsFull(first))
                {
                    return true;
                }
            }
        }

        return false;

        bool IsFull(int first)
        {
            for (int at = 0; at < width * width; at++)
            {
                if (!isChosen(first + (at / width * _cellsX) + (at % width)))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>How many edges of the cells <paramref name="near"/> begin a part of the outline that is straight for too long.</summary>
    private int CountStraight(CellRect near)
    {
        int count = 0;
        // Each edge by the corner it begins at and its direction.
        HashSet<int> seen = [];
        List<Edge> along = [];
        foreach (int cell in CellsIn(near))
        {
            for (int way = 0; way < 4 && _covered[cell]; way++)
            {
                if (!IsOutline(EdgeOf(cell, way)) || seen.Contains(KeyOf(EdgeOf(cell, way))))
                {
                    continue;
                }

                // Each outline is followed once, and some way on where it comes upon what was followed before or leaves this ground.
                along.Clear();
                int starts = 0;
                Edge? next = EdgeOf(cell, way);
                while (next is Edge edge && along.Count < starts + MostSteps)
                {
                    if (along.Count == starts && IsNear(edge) && seen.Add(KeyOf(edge)))
                    {
                        starts++;
                    }

                    along.Add(edge);
                    next = After(edge);
                }

                for (int first = 0; first < starts; first++)
                {
                    count += StraightSteps(along, first) > 0 ? 1 : 0;
                }
            }
        }

        return count;

        int KeyOf(Edge edge) => (((edge.Z * _cornersX) + edge.X) * 4) + (edge.StepX == 0 ? 2 + edge.StepZ : 1 + edge.StepX);

        bool IsNear(Edge edge) => edge.X >= near.MinX && edge.Z >= near.MinZ && edge.X <= near.EndX && edge.Z <= near.EndZ;
    }

    /// <summary>One of the four edges of a cell, whether it is part of the outline or not.</summary>
    private Edge EdgeOf(int cell, int way)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        return way switch
        {
            0 => new Edge(x, z, 1, 0),
            1 => new Edge(x + 1, z, 0, 1),
            2 => new Edge(x + 1, z + 1, -1, 0),
            _ => new Edge(x, z + 1, 0, -1),
        };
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

        List<Edge> along = [];
        for (Edge? next = first; next is Edge edge && along.Count < MostSteps; next = After(edge))
        {
            along.Add(edge);
        }

        return along[..StraightSteps(along, 0)];
    }

    /// <summary>How the outline goes on, towards the mass first: where two meet at a corner, each keeps to its own. Null where it ends at a cliff or the edge of the Map.</summary>
    private Edge? After(Edge edge)
    {
        for (int toMass = 1; toMass >= -1; toMass--)
        {
            if (IsOutline(edge.Turned(toMass)))
            {
                return edge.Turned(toMass);
            }
        }

        return null;
    }

    /// <summary>True for an edge of the mass towards open ground one steps onto from there. A cliff, a wall and the edge of the Map may be as straight as they are.</summary>
    private bool IsOutline(Edge edge)
    {
        int x = (edge.TwiceX - edge.StepZ - 1) / 2;
        int z = (edge.TwiceZ + edge.StepX - 1) / 2;
        int beforeX = x + edge.StepZ;
        int beforeZ = z - edge.StepX;
        if (x < 0 || z < 0 || x >= _cellsX || z >= _cellsZ || beforeX < 0 || beforeZ < 0 || beforeX >= _cellsX || beforeZ >= _cellsZ)
        {
            return false;
        }

        int cell = (z * _cellsX) + x;
        int before = (beforeZ * _cellsX) + beforeX;
        return _covered[cell] && !_covered[before] && _terrain.IsWalkable(before) && _terrain.CanStep(cell, before);
    }

    /// <summary>How many edges from number <paramref name="first"/> of <paramref name="along"/> on are the shortest part that is straight for too long; 0 when none is.</summary>
    private int StraightSteps(List<Edge> along, int first)
    {
        // Half an edge more at either end.
        float most = 2f * (_layout.LongestStraightSide - 1f);
        int fromX = along.Count > first ? along[first].TwiceX : 0;
        int fromZ = along.Count > first ? along[first].TwiceZ : 0;
        for (int last = first + 1; last < along.Count && last < first + MostSteps; last++)
        {
            long lineX = along[last].TwiceX - fromX;
            long lineZ = along[last].TwiceZ - fromZ;
            long squared = (lineX * lineX) + (lineZ * lineZ);
            if (squared > most * most && IsStraight(lineX, lineZ, OffLine * OffLine * squared, last))
            {
                return last - first + 1;
            }
        }

        return 0;

        bool IsStraight(long lineX, long lineZ, long mostOff, int last)
        {
            for (int at = first + 1; at < last; at++)
            {
                long off = 2 * ((lineX * (along[at].TwiceZ - fromZ)) - (lineZ * (along[at].TwiceX - fromX)));
                if (off * off > mostOff)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
