using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// The ground between buildings as Freight and the rule of the open way see it: the corners of the Build grid's cells, with steps
/// between those a Unit can stand on. Buildings, Deposits and the Exchange cover the cells they stand on. One free cell between two
/// of them is a way, and buildings that stand flush close it, as on the navmesh. Costs are integers
/// (<see cref="GroundDistanceField.StraightCost"/> a cell), so they are the same on every machine.
/// </summary>
internal sealed class WalkingGround
{
    private const int Unreachable = GroundDistanceField.Unreachable;

    private readonly GroundCorners _ground;
    private readonly BuildGrid _grid;
    private readonly int _cornersX;
    private readonly bool[] _covered;

    public WalkingGround(GroundCorners ground, IEnumerable<NavFootprint> solids)
    {
        _ground = ground;
        _grid = ground.Grid;
        _cornersX = _grid.CellsX + 1;
        _covered = new bool[_grid.CellsX * _grid.CellsZ];
        foreach (NavFootprint solid in solids)
        {
            foreach (NavFootprint part in solid.Parts())
            {
                SetCovered(CoveredBy(part), true);
            }
        }
    }

    /// <summary>
    /// The way in tenths of a cell from <paramref name="building"/> to the nearest of <paramref name="stores"/>, both by their edges; null
    /// when there is none. A building shut in on all sides is measured from the nearest ground outside that a store can be reached from.
    /// </summary>
    public int? WayBetween(NavFootprint building, IEnumerable<NavFootprint> stores) => WayFrom(DistancesFrom(stores), building);

    /// <summary>The way from every corner to the nearest of <paramref name="stores"/>, for <see cref="WayFrom"/>.</summary>
    public int[] DistancesFrom(IEnumerable<NavFootprint> stores)
    {
        int[] cost = new int[_cornersX * (_grid.CellsZ + 1)];
        Array.Fill(cost, Unreachable);
        CostBuckets open = new();
        foreach (NavFootprint store in stores)
        {
            foreach (int corner in EdgeCorners(CellsOf(store)))
            {
                if (IsOpen(corner) && cost[corner] != 0)
                {
                    cost[corner] = 0;
                    open.Enqueue(corner, 0);
                }
            }
        }

        while (open.TryDequeue(out int corner, out int current))
        {
            if (current != cost[corner])
            {
                continue;
            }

            // An open corner never lies on the grid's edge, so all eight neighbours exist.
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int next = corner + (dz * _cornersX) + dx;
                    int total = current + (dx != 0 && dz != 0 ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost);
                    if (total < cost[next] && CanStep(corner, dx, dz))
                    {
                        cost[next] = total;
                        open.Enqueue(next, total);
                    }
                }
            }
        }

        return cost;
    }

    /// <summary>The way in tenths of a cell from <paramref name="building"/>, by the <paramref name="distances"/> from its Side's stores; null when there is none.</summary>
    public int? WayFrom(int[] distances, NavFootprint building)
    {
        return StartOf(distances, building) is (int corner, int ring) ? distances[corner] + (ring * GroundDistanceField.StraightCost) : null;
    }

    /// <summary>
    /// True when the way <see cref="WayFrom"/> measures comes within <paramref name="within"/> metres of <paramref name="place"/>. Of several as short it is always the same one, which turns as seldom as it can: a load goes one way.
    /// </summary>
    public bool WayPasses(int[] distances, NavFootprint building, Vector3 place, float within)
    {
        if (StartOf(distances, building) is not (int corner, _))
        {
            return false;
        }

        (int X, int Z) last = default;
        while (true)
        {
            float x = _grid.Origin.X + (corner % _cornersX * BuildGrid.CellSize) - place.X;
            float z = _grid.Origin.Y + (corner / _cornersX * BuildGrid.CellSize) - place.Z;
            if ((x * x) + (z * z) <= within * within)
            {
                return true;
            }

            if (distances[corner] == 0)
            {
                return false;
            }

            last = LeadsOn(distances, corner, last.X, last.Z) ? last : NextStep(distances, corner);
            corner += (last.Z * _cornersX) + last.X;
        }
    }

    /// <summary>True when Units can stand at <paramref name="place"/>, by the corner nearest to it.</summary>
    public bool IsOpenAt(Vector3 place)
    {
        int x = CellAt(place.X - _grid.Origin.X);
        int z = CellAt(place.Z - _grid.Origin.Y);
        return x > 0 && z > 0 && x < _grid.CellsX && z < _grid.CellsZ && IsOpen(x, z);
    }

    private (int X, int Z) NextStep(int[] distances, int corner)
    {
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (LeadsOn(distances, corner, dx, dz))
                {
                    return (dx, dz);
                }
            }
        }

        throw new InvalidOperationException("A way measured from a store leads back to it.");
    }

    /// <summary>True when a step that way is one of a shortest way to a store.</summary>
    private bool LeadsOn(int[] distances, int corner, int dx, int dz)
    {
        if (dx == 0 && dz == 0)
        {
            return false;
        }

        int next = corner + (dz * _cornersX) + dx;
        int step = dx != 0 && dz != 0 ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost;
        return distances[next] != Unreachable && distances[next] + step == distances[corner] && CanStep(corner, dx, dz);
    }

    /// <summary>The corner a way from <paramref name="building"/> starts at, and how far out from its edge that is, in cells; null when there is no way.</summary>
    private (int Corner, int Ring)? StartOf(int[] distances, NavFootprint building)
    {
        CellRect cells = CellsOf(building);
        int most = SimMath.Max(_grid.CellsX, _grid.CellsZ);
        for (int ring = 0; ring < most; ring++)
        {
            int best = -1;
            foreach (int corner in EdgeCorners(cells.Grown(ring)))
            {
                if (distances[corner] != Unreachable && (best < 0 || distances[corner] < distances[best]))
                {
                    best = corner;
                }
            }

            if (best >= 0)
            {
                return (best, ring);
            }
        }

        return null;
    }

    /// <summary>
    /// True when a building on <paramref name="added"/> leaves a way between every two of <paramref name="hqs"/> that have one now.
    /// It closes none, without a search, when somebody could walk all the way round it.
    /// </summary>
    public bool KeepsWaysOpen(NavFootprint added, IReadOnlyList<NavFootprint> hqs)
    {
        if (hqs.Count < 2)
        {
            return true;
        }

        // Not what was covered before: a building may stand on a Deposit, which closed those cells already.
        List<int> closed = CoveredBy(added);
        SetCovered(closed, true);
        bool keeps = CanWalkRound(CellsOf(added)) || KeepsEveryWay(closed, hqs);
        SetCovered(closed, false);
        return keeps;
    }

    /// <summary>How far from a footprint what stands there can matter to <see cref="CanWalkRound(NavFootprint)"/>, in metres.</summary>
    public const float RoundReach = 2f * BuildGrid.CellSize;

    /// <summary>
    /// True when somebody could walk all the way round a building on <paramref name="added"/>, so that it closes no way. This takes no search, and only what
    /// stands within <see cref="RoundReach"/> of it matters.
    /// </summary>
    public bool CanWalkRound(NavFootprint added)
    {
        List<int> closed = CoveredBy(added);
        SetCovered(closed, true);
        bool can = CanWalkRound(CellsOf(added));
        SetCovered(closed, false);
        return can;
    }

    /// <summary>
    /// True when nobody could get any more to one of <paramref name="places"/> that can be got to now, once <paramref name="added"/> is there
    /// too: what is shut in on its own as well as what is shut in together with others.
    /// </summary>
    public bool ShutsIn(IReadOnlyList<NavFootprint> added, IReadOnlyList<NavFootprint> places)
    {
        if (places.Count < 2)
        {
            return false;
        }

        int[] before = DistancesFrom([places[0]]);
        foreach (NavFootprint each in added)
        {
            SetCovered(CoveredBy(each), true);
        }

        int[] after = DistancesFrom([places[0]]);
        for (int i = 1; i < places.Count; i++)
        {
            if (IsReached(before, places[i]) && !IsReached(after, places[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when somebody at <paramref name="places"/> who can get out into the open now couldn't any more with <paramref name="added"/> there too: what <see cref="ThoseShuttingIn"/> would hold back.</summary>
    public bool ShutsAnyIn(NavFootprint added, IReadOnlyList<NavFootprint> places)
    {
        List<int> closed = CoveredBy(added);
        SetCovered(closed, true);
        (int[] parts, List<int> sizes) = PartsOfGround();
        SetCovered(closed, false);
        if (AreAllInLargest(parts, sizes, places))
        {
            return false;
        }

        int[] before = PartsOfGround().Parts;
        Dictionary<int, int> open = LargestLeft(before, parts, sizes);
        return places.Any(place => EdgeCorners(CellsOf(place)).Select(corner => before[corner]).Where(part => part != 0).Distinct()
            .Any(was => !open.TryGetValue(was, out int way) || !EdgeCorners(CellsOf(place)).Any(corner => parts[corner] == way)));
    }

    /// <summary>
    /// Those of the grid's cells <paramref name="added"/> that must stay free, so that everybody at <paramref name="places"/> who can get out
    /// into the open now still can with the others covered. The open is the largest part that is left of the ground they are on.
    /// </summary>
    public HashSet<int> ThoseShuttingIn(IReadOnlyList<int> added, IReadOnlyList<NavFootprint> places)
    {
        HashSet<int> held = [];
        List<int> closed = [.. added.Where(cell => !_covered[cell])];
        int[]? before = null;
        while (closed.Count > 0)
        {
            SetCovered(closed, true);
            (int[] parts, List<int> sizes) = PartsOfGround();
            SetCovered(closed, false);
            if (before == null)
            {
                if (AreAllInLargest(parts, sizes, places))
                {
                    return held;
                }

                before = PartsOfGround().Parts;
            }

            Dictionary<int, int> open = LargestLeft(before, parts, sizes);
            HashSet<int> shut = [];
            HashSet<int> near = [];
            foreach (NavFootprint place in places)
            {
                List<int> edge = [.. EdgeCorners(CellsOf(place))];
                foreach (int was in edge.Select(corner => before[corner]).Where(part => part != 0).Distinct())
                {
                    if (!open.TryGetValue(was, out int way) || !edge.Exists(corner => parts[corner] == way))
                    {
                        shut.UnionWith(edge.Select(corner => parts[corner]).Where(part => part != 0 && part != way));
                        near.UnionWith(edge);
                    }
                }
            }

            if (near.Count == 0)
            {
                return held;
            }

            List<int> opened = closed.FindAll(cell => CornersOf(cell).Any(corner => shut.Contains(parts[corner]) || near.Contains(corner)));
            if (opened.Count == 0)
            {
                opened = closed;
            }

            held.UnionWith(opened);
            closed = closed.FindAll(cell => !held.Contains(cell));
        }

        return held;
    }

    /// <summary>Most of the time nobody is anywhere but in the open, and one look is enough.</summary>
    private bool AreAllInLargest(int[] parts, List<int> sizes, IReadOnlyList<NavFootprint> places)
    {
        int largest = sizes.IndexOf(sizes.Count == 0 ? 0 : sizes.Max()) + 1;
        return places.All(place => EdgeCorners(CellsOf(place)).Any(corner => parts[corner] == largest));
    }

    /// <summary>For each part of the ground there was <paramref name="before"/>, the largest of the <paramref name="parts"/> left of it.</summary>
    private static Dictionary<int, int> LargestLeft(int[] before, int[] parts, List<int> sizes)
    {
        Dictionary<int, int> open = [];
        for (int corner = 0; corner < parts.Length; corner++)
        {
            if (parts[corner] != 0 && (!open.TryGetValue(before[corner], out int best) || sizes[parts[corner] - 1] > sizes[best - 1]))
            {
                open[before[corner]] = parts[corner];
            }
        }

        return open;
    }

    /// <summary>Which part of the ground each corner is in, by numbers from 1 (0: nobody can stand there), and how many corners each has. One can walk everywhere within a part and nowhere else.</summary>
    private (int[] Parts, List<int> Sizes) PartsOfGround()
    {
        int[] parts = new int[_cornersX * (_grid.CellsZ + 1)];
        bool[] isOpen = new bool[parts.Length];
        for (int corner = 0; corner < isOpen.Length; corner++)
        {
            isOpen[corner] = IsOpen(corner);
        }

        List<int> sizes = [];
        Stack<int> open = new();
        for (int first = 0; first < parts.Length; first++)
        {
            if (parts[first] != 0 || !isOpen[first])
            {
                continue;
            }

            int part = sizes.Count + 1;
            int size = 0;
            parts[first] = part;
            open.Push(first);
            while (open.TryPop(out int corner))
            {
                size++;

                // A step across a cell never leads where two along its edges don't. The four cells round an open corner all exist, and two covered ones close the edge between them.
                int southEast = (corner / _cornersX * _grid.CellsX) + (corner % _cornersX);
                int northEast = southEast - _grid.CellsX;
                Visit(corner + 1, _covered[northEast] && _covered[southEast]);
                Visit(corner - 1, _covered[northEast - 1] && _covered[southEast - 1]);
                Visit(corner + _cornersX, _covered[southEast - 1] && _covered[southEast]);
                Visit(corner - _cornersX, _covered[northEast - 1] && _covered[northEast]);
            }

            sizes.Add(size);

            void Visit(int next, bool isClosed)
            {
                if (!isClosed && isOpen[next] && parts[next] == 0)
                {
                    parts[next] = part;
                    open.Push(next);
                }
            }
        }

        return (parts, sizes);
    }

    private int[] CornersOf(int cell)
    {
        int corner = (cell / _grid.CellsX * _cornersX) + (cell % _grid.CellsX);
        return [corner, corner + 1, corner + _cornersX, corner + _cornersX + 1];
    }

    private bool KeepsEveryWay(List<int> closed, IReadOnlyList<NavFootprint> hqs)
    {
        List<HashSet<int>> after = PartsRound(hqs);
        if (after.TrueForAll(parts => parts.Overlaps(after[0])) && after.TrueForAll(parts => parts.Count == 1))
        {
            // One look is enough while everybody is on the same ground.
            return true;
        }

        SetCovered(closed, false);
        List<HashSet<int>> before = PartsRound(hqs);
        SetCovered(closed, true);
        for (int i = 0; i < hqs.Count - 1; i++)
        {
            for (int j = i + 1; j < hqs.Count; j++)
            {
                if (before[i].Overlaps(before[j]) && !after[i].Overlaps(after[j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>For each of <paramref name="places"/> the parts of the ground one can stand on beside it, by the numbers of <see cref="PartsOfGround"/>.</summary>
    private List<HashSet<int>> PartsRound(IReadOnlyList<NavFootprint> places)
    {
        int[] parts = PartsOfGround().Parts;
        return [.. places.Select(place => EdgeCorners(CellsOf(place)).Select(corner => parts[corner]).Where(part => part != 0).ToHashSet())];
    }

    /// <summary>True when a way leads right up to <paramref name="place"/>, by the <paramref name="distances"/> from elsewhere. <see cref="WayFrom"/> also has one for what is shut in, from the ground outside.</summary>
    public bool IsReached(int[] distances, NavFootprint place)
    {
        foreach (int corner in EdgeCorners(CellsOf(place)))
        {
            if (distances[corner] != Unreachable)
            {
                return true;
            }
        }

        return false;
    }

    private bool CanWalkRound(CellRect cells)
    {
        for (int x = cells.X; x < cells.EndX; x++)
        {
            if (!CanWalk(x, cells.Z, 1, 0) || !CanWalk(x, cells.EndZ, 1, 0))
            {
                return false;
            }
        }

        for (int z = cells.Z; z < cells.EndZ; z++)
        {
            if (!CanWalk(cells.X, z, 0, 1) || !CanWalk(cells.EndX, z, 0, 1))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanWalk(int x, int z, int dx, int dz) => IsOpen(x, z) && CanStep((z * _cornersX) + x, dx, dz);

    /// <summary>True when a Unit at open corner <paramref name="corner"/> can step to the neighbour (<paramref name="dx"/>, <paramref name="dz"/>) away.</summary>
    private bool CanStep(int corner, int dx, int dz)
    {
        int x = corner % _cornersX;
        int z = corner / _cornersX;
        if (!IsOpen(x + dx, z + dz))
        {
            return false;
        }

        // Along an edge two cells wide: closed when both are covered. Across a cell: that one and the corners beside it have to be free.
        int left = dx < 0 ? x - 1 : x;
        int top = dz < 0 ? z - 1 : z;
        return dz == 0 ? !(IsCovered(left, z - 1) && IsCovered(left, z))
            : dx == 0 ? !(IsCovered(x - 1, top) && IsCovered(x, top))
            : !IsCovered(left, top) && IsOpen(x + dx, z) && IsOpen(x, z + dz);
    }

    private bool IsOpen(int corner) => IsOpen(corner % _cornersX, corner / _cornersX);

    /// <summary>True when a Unit can stand on the corner: the ground is walkable and the cells round it leave more than a point.</summary>
    private bool IsOpen(int x, int z)
    {
        if (!_ground.IsClear(x, z))
        {
            return false;
        }

        bool northWest = IsCovered(x - 1, z - 1);
        bool northEast = IsCovered(x, z - 1);
        bool southWest = IsCovered(x - 1, z);
        bool southEast = IsCovered(x, z);
        return !(northWest && southEast) && !(northEast && southWest);
    }

    private bool IsCovered(int x, int z) => _covered[(z * _grid.CellsX) + x];

    private void SetCovered(List<int> cells, bool covered)
    {
        foreach (int cell in cells)
        {
            _covered[cell] = covered;
        }
    }

    /// <summary>The free cells that <paramref name="solid"/> would cover.</summary>
    private List<int> CoveredBy(NavFootprint solid)
    {
        List<int> free = [];
        CellRect cells = CellsOf(solid);
        for (int z = cells.Z; z < cells.EndZ; z++)
        {
            for (int x = cells.X; x < cells.EndX; x++)
            {
                if (x >= 0 && z >= 0 && x < _grid.CellsX && z < _grid.CellsZ && !IsCovered(x, z))
                {
                    free.Add((z * _grid.CellsX) + x);
                }
            }
        }

        return free;
    }

    /// <summary>The cells under <paramref name="footprint"/>, which covers whole ones.</summary>
    private CellRect CellsOf(NavFootprint footprint) => new(
        CellAt(footprint.Center.X - (footprint.Size.X * 0.5f) - _grid.Origin.X),
        CellAt(footprint.Center.Z - (footprint.Size.Y * 0.5f) - _grid.Origin.Y),
        CellAt(footprint.Center.X + (footprint.Size.X * 0.5f) - _grid.Origin.X),
        CellAt(footprint.Center.Z + (footprint.Size.Y * 0.5f) - _grid.Origin.Y));

    private static int CellAt(float offset) => (int)SimMath.Floor((offset / BuildGrid.CellSize) + 0.5f);

    /// <summary>The corners along the edge of <paramref name="cells"/> that lie on the grid.</summary>
    private IEnumerable<int> EdgeCorners(CellRect cells)
    {
        for (int z = SimMath.Max(cells.Z, 0); z <= SimMath.Min(cells.EndZ, _grid.CellsZ); z++)
        {
            bool isRow = z == cells.Z || z == cells.EndZ;
            for (int x = cells.X; x <= cells.EndX; x += isRow ? 1 : cells.EndX - cells.X)
            {
                if (x >= 0 && x < _cornersX)
                {
                    yield return (z * _cornersX) + x;
                }
            }
        }
    }

    /// <summary>Whole cells from (<paramref name="X"/>, <paramref name="Z"/>) up to but without the end ones.</summary>
    private readonly record struct CellRect(int X, int Z, int EndX, int EndZ)
    {
        public CellRect Grown(int by) => new(X - by, Z - by, EndX + by, EndZ + by);
    }
}
