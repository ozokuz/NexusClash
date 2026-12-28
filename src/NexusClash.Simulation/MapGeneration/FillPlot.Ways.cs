using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>The ways, paths and meadows a fill leaves open.</summary>
internal sealed partial class FillPlot
{
    /// <summary>What a step costs on open ground, through easy country and through the thickest. These prices only choose where a way winds, and are no tuning.</summary>
    private const int OpenPrice = 10;
    private const int EasyPrice = 20;
    private const int ThickPrice = 90;

    /// <summary>What a step costs through the clearing of an HQ the way doesn't lead to.</summary>
    private const int StrangerPrice = 200;

    private const int Shut = int.MaxValue;

    /// <summary>How many spots are looked at for each meadow.</summary>
    private const int MeadowSpots = 40;

    /// <summary>The corners somebody can walk to from the first HQ on open ground alone.</summary>
    private bool[]? _joined;

    private bool TryLayWays(int from, int to, float[] clearings)
    {
        Vector3[] hqs = [.. _draft.Sides.Select(_draft.HqPosition)];
        int start = CornerOf(hqs[from]);
        int end = CornerOf(hqs[to]);
        int[] prices = Prices();
        for (int corner = 0; corner < prices.Length; corner++)
        {
            Vector3 at = AtCorner(corner);
            for (int other = 0; other < hqs.Length && prices[corner] != Shut; other++)
            {
                if (other != from && other != to && FlatDistance(hqs[other], at) < clearings[other])
                {
                    prices[corner] = StrangerPrice;
                }
            }
        }

        int[] even = [.. prices.Select(price => price == Shut ? Shut : OpenPrice)];
        long shortest = LengthOf(Route(even, [start], corner => corner == end));
        List<int> first = Route(prices, [start], corner => corner == end);
        if (first.Count == 0)
        {
            return false;
        }

        // A way that winds too far is straightened: the thickest country then costs hardly more than the easiest.
        first = Straightened(first, prices, start, end, shortest);

        // The second keeps away from the first but where both leave an HQ. Where the ground is too narrow for that or the way round too long, as between Cliffs, it goes right beside it,
        // and where a Ramp lies just outside a clearing, as far from the HQ as the largest clearing.
        List<int> second = [];
        foreach ((float apart, float shared) in ((float, float)[])[(_layout.WayApart, 0f), (_layout.WayWidthMax, 0f), (_layout.WayWidthMax, _layout.HqClearing + _layout.HqClearingSpread)])
        {
            int[] apartPrices = AwayFrom(first, prices, apart, at => FlatDistance(at, hqs[from]) < SimMath.Max(shared, clearings[from]) || FlatDistance(at, hqs[to]) < SimMath.Max(shared, clearings[to]));
            second = Straightened(Route(apartPrices, [start], corner => corner == end), apartPrices, start, end, shortest);
            if (second.Count > 0 && LengthOf(second) * 100 <= shortest * _layout.MostDetourPercent)
            {
                break;
            }

            second = [];
        }

        if (second.Count == 0)
        {
            return false;
        }

        foreach (List<int> way in (List<int>[])[first, second])
        {
            Carve(way, _layout.WayWidthMin * 0.5f, _layout.WayWidthMax * 0.5f);
            _ways.Add(new FillWay(_draft.Sides[from], _draft.Sides[to], [.. way.Select(corner => _terrain.OnGround(AtCorner(corner)))]));
        }

        return true;
    }

    /// <summary>These <paramref name="prices"/> with all ground within <paramref name="apart"/> metres of <paramref name="way"/> shut, but for where <paramref name="isShared"/>.</summary>
    private int[] AwayFrom(List<int> way, int[] prices, float apart, Func<Vector3, bool> isShared)
    {
        int[] away = [.. prices];
        int reach = (int)SimMath.Ceiling(apart / MapTerrain.CellSize);
        foreach (int corner in way.Where(corner => !isShared(AtCorner(corner))))
        {
            for (int z = SimMath.Max(0, (corner / _cornersX) - reach); z <= SimMath.Min(_cellsZ, (corner / _cornersX) + reach); z++)
            {
                for (int x = SimMath.Max(0, (corner % _cornersX) - reach); x <= SimMath.Min(_cellsX, (corner % _cornersX) + reach); x++)
                {
                    int dx = x - (corner % _cornersX);
                    int dz = z - (corner / _cornersX);
                    if ((dx * dx) + (dz * dz) < reach * reach)
                    {
                        away[(z * _cornersX) + x] = Shut;
                    }
                }
            }
        }

        return away;
    }

    private List<int> Straightened(List<int> way, int[] prices, int start, int end, long shortest) => LengthOf(way) * 100 <= shortest * _layout.MostDetourPercent ? way
        : Route([.. prices.Select(price => price is Shut or StrangerPrice ? price : OpenPrice + (price / 10))], [start], corner => corner == end);

    /// <summary>What a step to each corner of the grid costs: much beside a wall or a Deposit, so that a way keeps off them where it can.</summary>
    private int[] Prices()
    {
        int[] prices = new int[_ground.Clear.Length];
        for (int corner = 0; corner < prices.Length; corner++)
        {
            int cell = _terrain.Index(SimMath.Min(corner % _cornersX, _cellsX - 1), SimMath.Min(corner / _cornersX, _cellsZ - 1));
            prices[corner] = !_ground.Clear[corner] ? Shut : Steps(corner).Count() < 8 ? ThickPrice : IsOpen(corner) ? OpenPrice : EasyPrice + (int)((ThickPrice - EasyPrice) * _drift[cell]);
        }

        return prices;
    }

    /// <summary>True when nothing grows on any of the four cells round <paramref name="corner"/>, so that somebody can stand there.</summary>
    private bool IsOpen(int corner)
    {
        int x = corner % _cornersX;
        int z = corner / _cornersX;
        return x > 0 && z > 0 && x < _cellsX && z < _cellsZ
            && _open[_terrain.Index(x - 1, z - 1)] && _open[_terrain.Index(x, z - 1)] && _open[_terrain.Index(x - 1, z)] && _open[_terrain.Index(x, z)];
    }

    /// <summary>The cheapest way from any of <paramref name="starts"/> to the first corner that <paramref name="isGoal"/>, both included; empty when there is none.</summary>
    private List<int> Route(int[] prices, IEnumerable<int> starts, Func<int, bool> isGoal)
    {
        long[] costs = new long[prices.Length];
        Array.Fill(costs, long.MaxValue);
        int[] before = new int[prices.Length];
        Array.Fill(before, -1);
        PriorityQueue<int, (long Cost, int Corner)> queue = new();
        foreach (int start in starts)
        {
            costs[start] = 0;
            queue.Enqueue(start, (0, start));
        }

        while (queue.TryDequeue(out int at, out (long Cost, int) key))
        {
            if (key.Cost != costs[at])
            {
                continue;
            }

            if (isGoal(at))
            {
                List<int> way = [];
                for (int corner = at; corner >= 0; corner = before[corner])
                {
                    way.Add(corner);
                }

                way.Reverse();
                return way;
            }

            foreach ((int next, bool isDiagonal) in Steps(at))
            {
                if (prices[next] == Shut)
                {
                    continue;
                }

                long cost = key.Cost + ((long)prices[next] * (isDiagonal ? GroundDistanceField.DiagonalCost : GroundDistanceField.StraightCost));
                if (cost < costs[next])
                {
                    costs[next] = cost;
                    before[next] = at;
                    queue.Enqueue(next, (cost, next));
                }
            }
        }

        return [];
    }

    /// <summary>The corners a Unit can step to from <paramref name="corner"/> before anything grows.</summary>
    private IEnumerable<(int Corner, bool IsDiagonal)> Steps(int corner)
    {
        bool[] clear = _ground.Clear;
        int x = corner % _cornersX;
        int z = corner / _cornersX;
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dz == 0) || x + dx < 0 || z + dz < 0 || x + dx > _cellsX || z + dz > _cellsZ)
                {
                    continue;
                }

                int next = corner + (dz * _cornersX) + dx;
                bool isDiagonal = dx != 0 && dz != 0;
                if (clear[next] && (!isDiagonal || (clear[corner + dx] && clear[corner + (dz * _cornersX)])))
                {
                    yield return (next, isDiagonal);
                }
            }
        }
    }

    private long LengthOf(List<int> way)
    {
        long length = 0;
        for (int i = 1; i < way.Count; i++)
        {
            int step = SimMath.Abs(way[i] - way[i - 1]);
            length += step == 1 || step == _cornersX ? GroundDistanceField.StraightCost : GroundDistanceField.DiagonalCost;
        }

        return length;
    }

    /// <summary>Opens the ground along <paramref name="way"/>, here a little wider and there a little narrower.</summary>
    private void Carve(List<int> way, float least, float most)
    {
        int reach = (int)SimMath.Ceiling(most / MapTerrain.CellSize);
        foreach (int corner in way)
        {
            int cornerX = corner % _cornersX;
            int cornerZ = corner / _cornersX;
            for (int z = SimMath.Max(0, cornerZ - reach); z < SimMath.Min(_cellsZ, cornerZ + reach); z++)
            {
                for (int x = SimMath.Max(0, cornerX - reach); x < SimMath.Min(_cellsX, cornerX + reach); x++)
                {
                    double dx = x + 0.5 - cornerX;
                    double dz = z + 0.5 - cornerZ;
                    int cell = _terrain.Index(x, z);
                    double wide = least + ((most - least) * _ragged[cell]);
                    _open[cell] |= (dx * dx) + (dz * dz) <= wide * wide;
                }
            }
        }
    }

    /// <summary>Marks what can be reached from <paramref name="corner"/> on open ground.</summary>
    private void Spread(int corner)
    {
        _joined ??= new bool[_ground.Clear.Length];
        if (_joined[corner])
        {
            return;
        }

        Stack<int> left = new([corner]);
        _joined[corner] = true;
        while (left.TryPop(out int at))
        {
            foreach ((int next, _) in Steps(at))
            {
                if (!_joined[next] && IsOpen(next))
                {
                    _joined[next] = true;
                    left.Push(next);
                }
            }
        }
    }

    /// <summary>Opens a path from the ways to <paramref name="errand"/> unless one leads there. False when the ground has none.</summary>
    private bool TryLeadTo(FillGround.Errand errand)
    {
        if (IsReached(errand))
        {
            return true;
        }

        // From there to the ways, as that search is the shorter one.
        List<int> starts = [];
        for (int corner = 0; corner < _joined!.Length; corner++)
        {
            if (_ground.Clear[corner] && IsThere(errand, corner))
            {
                starts.Add(corner);
            }
        }

        List<int> path = Route(Prices(), starts, corner => _joined[corner]);
        if (path.Count == 0)
        {
            return false;
        }

        Open(path);
        return true;
    }

    private bool IsReached(FillGround.Errand errand)
    {
        int reach = (int)SimMath.Ceiling(((SimMath.Max(errand.Size.X, errand.Size.Y) * 0.5f) + errand.Reach) / MapTerrain.CellSize) + 1;
        int middle = CornerOf(errand.Center);
        for (int z = SimMath.Max(0, (middle / _cornersX) - reach); z <= SimMath.Min(_cellsZ, (middle / _cornersX) + reach); z++)
        {
            for (int x = SimMath.Max(0, (middle % _cornersX) - reach); x <= SimMath.Min(_cellsX, (middle % _cornersX) + reach); x++)
            {
                int corner = (z * _cornersX) + x;
                if (_joined![corner] && IsThere(errand, corner))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when somebody at <paramref name="corner"/> is near enough for <paramref name="errand"/>.</summary>
    private bool IsThere(FillGround.Errand errand, int corner)
    {
        Vector3 at = AtCorner(corner);
        float offX = SimMath.Abs(at.X - errand.Center.X);
        float offZ = SimMath.Abs(at.Z - errand.Center.Z);
        float gapX = SimMath.Max(0f, offX - (errand.Size.X * 0.5f));
        float gapZ = SimMath.Max(0f, offZ - (errand.Size.Y * 0.5f));
        return (!errand.IsFaced || offX <= errand.Size.X / 3f || offZ <= errand.Size.Y / 3f) && (gapX * gapX) + (gapZ * gapZ) <= errand.Reach * errand.Reach;
    }

    private void Open(List<int> path)
    {
        Carve(path, _layout.PathWidth * 0.5f, _layout.PathWidth * 0.5f);
        path.ForEach(corner => _joined![corner] = false);
        Spread(path[0]);
    }

    /// <summary>One larger meadow and a few small ones, each about as far from every Team as the ground allows, and away from the HQs and each other.</summary>
    private List<Vector3> LayMeadows(float[] clearings)
    {
        List<Vector3> meadows = [];
        int count = 2 + (_terrain.CellCount / _layout.CellsPerMeadow);
        for (int i = 0; i < count; i++)
        {
            float radius = i == 0 ? _layout.LargeMeadow : _layout.SmallMeadow;
            (int Unfair, Vector3 At)? best = null;
            for (int spots = 0; spots < MeadowSpots; spots++)
            {
                int cell = _random.Next(0, _terrain.CellCount);
                Vector3 at = _terrain.CellCenter(cell);
                if (_open[cell] || !_terrain.IsWalkable(cell) || _terrain.IsRamp(cell) || _terrain.FlatDistanceMeters(cell) < radius * 0.6f
                    || meadows.Exists(other => FlatDistance(other, at) < radius + _layout.LargeMeadow + _layout.WayWidthMax)
                    || _draft.Sides.Where((side, n) => FlatDistance(_draft.HqPosition(side), at) < clearings[n] + radius + _layout.WayWidthMin).Any())
                {
                    continue;
                }

                int[] ways = [.. _draft.Sides.GroupBy(side => MatchFormats.TeamOf(_draft.Rules.Format, side)).Select(team => team.Min(side => _draft.FieldFor(side).CostAt(cell))).Order()];
                int unfair = ways[^1] == GroundDistanceField.Unreachable ? int.MaxValue : ways[1] - ways[0];
                if (unfair != int.MaxValue && (best == null || unfair < best.Value.Unfair))
                {
                    best = (unfair, at);
                }
            }

            if (best is { } found)
            {
                OpenRound(found.At, radius, isRagged: true);
                meadows.Add(_terrain.OnGround(found.At));
            }
        }

        return meadows;
    }
}
