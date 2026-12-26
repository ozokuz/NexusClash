using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Roads;

/// <summary>
/// The searches over a <see cref="RoadNetwork"/>, best first, with what they work in kept between them. Nothing here is match state: a search
/// depends on the roads and what is asked alone, and equal ways are settled by the lower cell.
/// </summary>
internal sealed class RoadSearch
{
    /// <summary>A road is taken only when it saves more than this share of the way, or Units would change their minds over nothing.</summary>
    private const float WorthIt = 0.97f;

    /// <summary>How far from either end a road is looked for, in metres; for Units that are slow elsewhere further.</summary>
    private const float NearRoad = 10f;

    private readonly RoadNetwork _roads;
    private readonly PriorityQueue<int, (float Total, int State)> _open = new();

    // Two for each cell: a crossing is one place for whoever goes along X and another for whoever goes along Z.
    private readonly float[] _cost;
    private readonly int[] _cameFrom;
    private readonly int[] _round;
    private readonly float[] _footCost = new float[RoadCell.Codes];
    private readonly float[] _cartCost = new float[RoadCell.Codes];
    private readonly float _fastestFoot = 1f;
    private readonly float _cheapestCart = float.PositiveInfinity;
    private readonly List<int> _walk = [];
    private int _thisRound;

    public RoadSearch(RoadNetwork roads)
    {
        _roads = roads;
        int states = roads.Codes.Length * 2;
        _cost = new float[states];
        _cameFrom = new int[states];
        _round = new int[states];
        for (int code = 1; code < RoadCell.Codes; code++)
        {
            RoadCell cell = new((byte)code);
            if (cell.Kind == RoadKind.None || (cell.Kind == RoadKind.Track && roads.Rules.Track == null))
            {
                continue;
            }

            RoadKindRecord rules = roads.Rules.Of(cell.Kind);
            // People go over a crossing as over Dirt.
            _footCost[code] = 1f / roads.Rules.Of(cell.IsCrossing ? RoadKind.Dirt : cell.Kind).FootSpeed;
            _cartCost[code] = 1f / rules.CartSpeed;
            _cheapestCart = SimMath.Min(_cheapestCart, _cartCost[code]);
            if (cell.IsForFeet)
            {
                _fastestFoot = SimMath.Max(_fastestFoot, 1f / _footCost[code]);
            }
        }
    }

    public IReadOnlyList<int> FindWalk(Vector3 from, Vector3 to, float direct, float offRoadSpeed, IReadOnlySet<int>? shut)
    {
        _walk.Clear();
        float bound = direct * WorthIt;
        float offRoad = 1f / offRoadSpeed;
        float near = SimMath.Min(NearRoad * offRoad, bound);
        Begin();
        GetOnNear(from, to, near, offRoad, bound, shut);
        int best = -1;
        while (_open.TryDequeue(out int state, out (float Total, int State) priority) && priority.Total < bound)
        {
            int cell = state / 2;
            float cost = _cost[state];
            if (priority.Total > cost + Left(cell, to) + 0.001f)
            {
                continue;
            }

            float done = cost + (Flat(_roads.CenterOf(cell), to) * offRoad);
            if (done < bound)
            {
                (best, bound) = (state, done);
            }

            foreach (RoadSides side in RoadLinks.Sides)
            {
                int next = _roads.NextTo(cell, side);
                if (next >= 0 && _roads.At(next).IsForFeet && shut?.Contains(next) != true)
                {
                    float reached = cost + ((_footCost[_roads.Codes[cell]] + _footCost[_roads.Codes[next]]) * 0.5f);
                    Reach(next * 2, reached, reached + Left(next, to), state);
                }
            }
        }

        if (best >= 0)
        {
            Trace(best, _walk);
        }

        return _walk;
    }

    /// <summary>Opens the search at every road within <paramref name="near"/> of <paramref name="from"/>.</summary>
    private void GetOnNear(Vector3 from, Vector3 to, float near, float offRoad, float bound, IReadOnlySet<int>? shut)
    {
        _roads.Grid.TryCellAt(from, out int atX, out int atZ);
        int reach = (int)SimMath.Ceiling(near);
        int cellsX = _roads.Grid.CellsX;
        ReadOnlySpan<byte> codes = _roads.Codes;
        int minX = SimMath.Clamp(atX - reach, 0, cellsX - 1);
        int maxX = SimMath.Clamp(atX + reach, 0, cellsX - 1);
        for (int z = SimMath.Max(0, atZ - reach); z <= SimMath.Min(_roads.Grid.CellsZ - 1, atZ + reach); z++)
        {
            ReadOnlySpan<byte> row = codes.Slice((z * cellsX) + minX, maxX - minX + 1);
            int offset = 0;
            while (row[offset..].IndexOfAnyExcept((byte)0) is >= 0 and int skip)
            {
                int cell = (z * cellsX) + minX + offset + skip;
                offset += skip + 1;
                if (!_roads.At(cell).IsForFeet || shut?.Contains(cell) == true)
                {
                    continue;
                }

                float cost = Flat(from, _roads.CenterOf(cell)) * (z == atZ && cell % cellsX == atX ? _footCost[codes[cell]] : offRoad);
                float total = cost + Left(cell, to);
                if (total < bound)
                {
                    Reach(cell * 2, cost, total, -1);
                }
            }
        }
    }

    /// <summary>The least the rest of a walk from <paramref name="cell"/> can take.</summary>
    private float Left(int cell, Vector3 to) => Flat(_roads.CenterOf(cell), to) / _fastestFoot;

    public bool TryFindCartRoute(IReadOnlyList<int> from, IReadOnlyList<int> to, List<int> route, int avoid, IReadOnlySet<int>? shut)
    {
        if (to.Count == 0)
        {
            return false;
        }

        // The rest of the way is guessed from the middle of the targets, less how far they lie from it.
        Vector3 middle = Vector3.Zero;
        foreach (int cell in to)
        {
            middle += _roads.CenterOf(cell);
        }

        middle /= to.Count;
        float spread = 0f;
        foreach (int cell in to)
        {
            spread = SimMath.Max(spread, Flat(_roads.CenterOf(cell), middle));
        }

        Begin();
        foreach (int cell in from)
        {
            if (_roads.Codes[cell] != 0 && shut?.Contains(cell) != true)
            {
                Reach(cell * 2, 0f, Rest(cell), -1);
                if (_roads.At(cell).IsCrossing)
                {
                    Reach((cell * 2) + 1, 0f, Rest(cell), -1);
                }
            }
        }

        while (_open.TryDequeue(out int state, out (float Total, int State) priority))
        {
            int cell = state / 2;
            float cost = _cost[state];
            if (priority.Total > cost + Rest(cell) + 0.001f)
            {
                continue;
            }

            if (Contains(to, cell))
            {
                Trace(state, route);
                return true;
            }

            RoadSides ways = _roads.LinksOf(cell);
            if (_roads.At(cell).IsCrossing)
            {
                ways &= state % 2 == 0 ? RoadSides.AlongX : RoadSides.AlongZ;
            }

            foreach (RoadSides side in RoadLinks.Sides)
            {
                if ((ways & side) == 0)
                {
                    continue;
                }

                int next = _roads.NextTo(cell, side);
                if (next == avoid || shut?.Contains(next) == true)
                {
                    continue;
                }

                float reached = cost + ((_cartCost[_roads.Codes[cell]] + _cartCost[_roads.Codes[next]]) * 0.5f);
                int lane = _roads.At(next).IsCrossing && (side & RoadSides.AlongZ) != 0 ? 1 : 0;
                Reach((next * 2) + lane, reached, reached + Rest(next), state);
            }
        }

        return false;

        float Rest(int cell) => SimMath.Max(0f, Flat(_roads.CenterOf(cell), middle) - spread) * _cheapestCart;
    }

    private static bool Contains(IReadOnlyList<int> cells, int cell)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i] == cell)
            {
                return true;
            }
        }

        return false;
    }

    private void Begin()
    {
        _open.Clear();
        _thisRound++;
    }

    private void Reach(int state, float cost, float total, int from)
    {
        if (_round[state] == _thisRound && _cost[state] <= cost)
        {
            return;
        }

        _round[state] = _thisRound;
        _cost[state] = cost;
        _cameFrom[state] = from;
        _open.Enqueue(state, (total, state));
    }

    private void Trace(int state, List<int> cells)
    {
        for (; state >= 0; state = _cameFrom[state])
        {
            cells.Add(state / 2);
        }

        cells.Reverse();
    }

    private static float Flat(Vector3 a, Vector3 b) => SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));
}
