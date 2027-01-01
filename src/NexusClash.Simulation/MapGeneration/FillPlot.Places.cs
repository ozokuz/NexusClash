using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Keeps the places of a Map as fair as they were before anything grew (<see cref="PlaceSetRules.UnfairPerMille"/>): a wood in the way of one Side alone would make its way far longer.</summary>
internal sealed partial class FillPlot
{
    /// <summary>The cells on a ledge, once somebody asked (<see cref="FillLayoutRules.MindsLedges"/>).</summary>
    private bool[]? _isOnLedge;

    /// <summary>Opens the straight way to each place that what grows now has made too far for somebody, for the next <see cref="Cover"/>. False when there was nothing to do.</summary>
    public bool OpenLongWays()
    {
        GroundRect[] pieces = [.. Footprints()];
        long[][] walks = [.. _draft.Sides.Select(side => CellWalk(_draft.HqCell(side), [.. MapFairness.SolidFootprints(_draft, side), .. pieces]))];
        (SideId From, ReservedPlace To)[] tooLong = [.. _draft.Reserved.GroupBy(place => place.Set).SelectMany(set => LongWays([.. set], walks))];
        if (tooLong.Length == 0)
        {
            return false;
        }

        // The trees are gone from here on: only what stood before them is in the way.
        Restart();
        int[] even = [.. _ground.Clear.Select(isClear => isClear ? OpenPrice : Shut)];
        foreach ((SideId from, ReservedPlace to) in tooLong)
        {
            FillGround.Errand[] ends = RampOf(to) is MapRamp ramp
                ? [FillGround.ErrandTo(ramp.BottomLanding(_terrain)), FillGround.ErrandTo(ramp.TopLanding(_terrain))]
                : [FillGround.ErrandTo(to)];
            List<int> way = Route(even, [CornerOf(_draft.HqPosition(from))], corner => Array.Exists(ends, end => IsThere(end, corner)));
            if (way.Count > 0)
            {
                Open(way);
            }
        }

        Remember();
        return true;
    }

    /// <summary>
    /// What it costs to walk to each cell from <paramref name="start"/> round <paramref name="solids"/>, <see cref="long.MaxValue"/> where nobody comes. From cell to cell, not from
    /// corner to corner as in a <see cref="GroundDistanceField"/>: Units do pass between two trees one cell apart, and where a thin wood lets them through decides which way is the shortest.
    /// </summary>
    private long[] CellWalk(int start, List<GroundRect> solids)
    {
        bool[] free = [.. Enumerable.Range(0, _terrain.CellCount).Select(cell => _terrain.IsWalkable(cell))];
        foreach (GroundRect solid in solids)
        {
            foreach (int cell in CellsIn(solid))
            {
                free[cell] = false;
            }
        }

        if (_layout.MindsLedges)
        {
            bool[] isSolid = [.. free.Select((isFree, cell) => !isFree && _terrain.IsWalkable(cell))];
            _isOnLedge ??= [.. Enumerable.Range(0, free.Length).Select(IsOnLedge)];
            for (int cell = 0; cell < free.Length; cell++)
            {
                free[cell] &= !_isOnLedge[cell] || !Around(cell).Any(near => isSolid[near]);
            }
        }

        long[] costs = new long[free.Length];
        Array.Fill(costs, long.MaxValue);
        costs[start] = 0;
        PriorityQueue<int, (long Cost, int Cell)> queue = new();
        queue.Enqueue(start, (0, start));
        while (queue.TryDequeue(out int at, out (long Cost, int) key))
        {
            if (key.Cost != costs[at])
            {
                continue;
            }

            foreach (int beside in Beside(at))
            {
                if (!free[beside] || !_terrain.CanStep(at, beside))
                {
                    continue;
                }

                Walk(beside, GroundDistanceField.StraightCost);
                bool isAlongX = SimMath.Abs(beside - at) == 1;
                foreach (int corner in Beside(beside))
                {
                    if (isAlongX != (SimMath.Abs(corner - beside) == 1) && free[corner] && _terrain.CanStep(beside, corner))
                    {
                        Walk(corner, GroundDistanceField.DiagonalCost);
                    }
                }
            }

            void Walk(int next, int step)
            {
                if (key.Cost + step < costs[next])
                {
                    costs[next] = key.Cost + step;
                    queue.Enqueue(next, (costs[next], next));
                }
            }
        }

        return costs;
    }

    /// <summary>True for a cell beside one on another level that no step leads to.</summary>
    private bool IsOnLedge(int cell) => _terrain.IsWalkable(cell)
        && Around(cell).Any(near => _terrain.IsWalkable(near) && !_terrain.CanStep(cell, near) && !Beside(cell).Any(between => _terrain.CanStep(cell, between) && _terrain.CanStep(between, near)));

    /// <summary>The up to eight cells round <paramref name="cell"/>.</summary>
    private IEnumerable<int> Around(int cell)
    {
        (int x, int z) = (_terrain.XOf(cell), _terrain.ZOf(cell));
        for (int near = 0; near < 9; near++)
        {
            (int nearX, int nearZ) = (x + (near % 3) - 1, z + (near / 3) - 1);
            if (near != 4 && nearX >= 0 && nearZ >= 0 && nearX < _cellsX && nearZ < _cellsZ)
            {
                yield return _terrain.Index(nearX, nearZ);
            }
        }
    }

    private IEnumerable<int> CellsIn(GroundRect rect)
    {
        Vector2 middle = rect.Position + (rect.Size * 0.5f);
        _terrain.CellRange(new Vector3(middle.X, 0f, middle.Y), rect.Size.X * 0.5f, rect.Size.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(_cellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(_cellsX - 1, maxX); x++)
            {
                yield return _terrain.Index(x, z);
            }
        }
    }

    /// <summary>The Ramp that <paramref name="place"/> closes, if it is one: nobody gets into that, so one goes to the nearer end.</summary>
    private MapRamp? RampOf(ReservedPlace place) =>
        place.Use == _draft.Rules.ClosedRamp?.Use && _terrain.TryWorldToCell(place.Position, out int x, out int z) ? _terrain.Ramps.First(ramp => ramp.Contains(x, z)) : null;

    /// <summary>Where one stands at <paramref name="place"/>: on the cells round it, or before either end of a closed Ramp.</summary>
    private IEnumerable<int> CellsAt(ReservedPlace place) => RampOf(place) is MapRamp ramp
        ? [CellOf(ramp.BottomLanding(_terrain)), CellOf(ramp.TopLanding(_terrain))]
        : CellsIn(GroundRect.Around(place.Position, place.Size + new Vector2(2f * MapTerrain.CellSize)));

    private int CellOf(Vector3 position) => _terrain.TryWorldToCell(position, out int x, out int z) ? _terrain.Index(x, z) : 0;

    /// <summary>Who has further to a place of <paramref name="set"/> than its rules allow, beside the shortest way of all it has to match.</summary>
    private IEnumerable<(SideId From, ReservedPlace To)> LongWays(ReservedPlace[] set, long[][] walks)
    {
        int unfair = _draft.Rules.ClosedRamp is { } closed && closed.Use == set[0].Use
            ? closed.UnfairPerMille
            : _draft.Rules.Reserved.First(rules => rules.Use == set[0].Use && rules.Sharing == set[0].Sharing).UnfairPerMille;
        (SideId From, ReservedPlace To, long Cost)[] ways =
        [
            .. from place in set
               let cells = CellsAt(place).ToArray()
               from team in place.For.GroupBy(side => MatchFormats.TeamOf(_draft.Rules.Format, side))
               select team.Select(side => (side, place, cells.Min(cell => walks[(int)side][cell]))).MinBy(way => way.Item3),
        ];
        long least = ways.Min(way => way.Cost);
        return ways.Where(way => way.Cost == long.MaxValue || way.Cost * (1000 - unfair) > least * 1000).Select(way => (way.From, way.To));
    }
}
