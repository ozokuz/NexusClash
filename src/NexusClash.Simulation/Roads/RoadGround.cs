using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Roads;

/// <summary>What one cell of a drawn road would become.</summary>
public enum RoadAnswer
{
    /// <summary>The road can be laid there.</summary>
    Free = 0,

    /// <summary>The same or a better road lies there or will.</summary>
    AlreadyThere = 1,

    /// <summary>Something stands there, or nobody can walk there.</summary>
    Blocked = 2,

    /// <summary>The Side doesn't know the ground there.</summary>
    Unknown = 3,

    /// <summary>Rails and roads only meet straight on: not in a turn, at a fork or lengthwise.</summary>
    NotStraight = 4,
}

/// <summary>One cell of a drawn road: what would lie there, and whether it can.</summary>
public readonly record struct DraftCell(int Cell, RoadCell Becomes, RoadAnswer Answer);

/// <summary>
/// The ground somebody draws a road on, as far as they know it. The match makes one from what a Side's Team knows, and the preview under the
/// cursor makes the same from a view, so both give the same answers.
/// </summary>
public sealed class RoadGround
{
    private readonly RoadCells _cells;
    private readonly MapTerrain? _terrain;
    private readonly bool[] _covered;
    private readonly byte[] _codes;
    private readonly Func<int, bool> _isKnown;

    /// <param name="grid">The Build grid.</param>
    /// <param name="cells">Which of its cells lie next to each other.</param>
    /// <param name="terrain">The ground of the Map; null for flat ground.</param>
    /// <param name="solids">What stands on it.</param>
    /// <param name="codes">The roads on it by cell, with those the Side has planned over them. Not changed.</param>
    /// <param name="isKnown">Whether the Side knows the ground of a cell.</param>
    public RoadGround(BuildGrid grid, RoadCells cells, MapTerrain? terrain, IEnumerable<NavFootprint> solids, byte[] codes, Func<int, bool> isKnown)
    {
        ArgumentNullException.ThrowIfNull(solids);
        _cells = cells;
        _terrain = terrain;
        _codes = codes;
        _isKnown = isKnown;
        _covered = new bool[grid.CellsX * grid.CellsZ];
        foreach (NavFootprint solid in solids)
        {
            foreach (int cell in solid.Parts().SelectMany(part => CellsUnder(grid, part)))
            {
                _covered[cell] = true;
            }
        }
    }

    /// <summary>The solid things a Map comes with.</summary>
    public static IEnumerable<NavFootprint> ObstaclesOf(GeneratedMap? map)
    {
        foreach (GeneratedObstacle obstacle in map?.Obstacles ?? [])
        {
            yield return new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z));
        }
    }

    /// <summary>The cells of the grid that <paramref name="solid"/>, which isn't turned, covers any part of.</summary>
    public static IEnumerable<int> CellsUnder(BuildGrid grid, NavFootprint solid, float around = 0f)
    {
        const float slack = 0.01f;
        Vector2 half = (solid.Size * 0.5f) + new Vector2(around - slack);
        int minX = SimMath.Max(0, CellAt(solid.Center.X - half.X - grid.Origin.X));
        int maxX = SimMath.Min(grid.CellsX - 1, CellAt(solid.Center.X + half.X - grid.Origin.X));
        int minZ = SimMath.Max(0, CellAt(solid.Center.Z - half.Y - grid.Origin.Y));
        int maxZ = SimMath.Min(grid.CellsZ - 1, CellAt(solid.Center.Z + half.Y - grid.Origin.Y));
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                yield return (z * grid.CellsX) + x;
            }
        }
    }

    /// <summary>The cells from <paramref name="from"/> to <paramref name="to"/> with one turn between them: first along X when <paramref name="xFirst"/>, else along Z.</summary>
    public static List<int> CellsBetween(BuildGrid grid, (int X, int Z) from, (int X, int Z) to, bool xFirst)
    {
        List<int> cells = [];
        (int x, int z) = from;
        cells.Add((z * grid.CellsX) + x);
        for (int leg = 0; leg < 2; leg++)
        {
            bool alongX = (leg == 0) == xFirst;
            while (alongX ? x != to.X : z != to.Z)
            {
                x += alongX ? to.X.CompareTo(x) : 0;
                z += alongX ? 0 : to.Z.CompareTo(z);
                cells.Add((z * grid.CellsX) + x);
            }
        }

        return cells;
    }

    /// <summary>What a road of <paramref name="kind"/> along <paramref name="cells"/>, each beside the one before, would lay on each of them.</summary>
    public List<DraftCell> Draft(RoadKind kind, IReadOnlyList<int> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        List<DraftCell> draft = [];
        for (int i = 0; i < cells.Count; i++)
        {
            RoadSides from = i > 0 ? SideTo(cells[i], cells[i - 1]) : RoadSides.None;
            RoadSides to = i < cells.Count - 1 ? SideTo(cells[i], cells[i + 1]) : RoadSides.None;
            draft.Add(DraftOf(kind, cells[i], from, to));
        }

        return draft;
    }

    /// <summary>Why nothing of <paramref name="draft"/> can be laid; none when some of it can.</summary>
    public static OrderRejection RefusalOf(List<DraftCell> draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.Exists(cell => cell.Answer == RoadAnswer.Free) ? OrderRejection.None
            : draft.Exists(cell => cell.Answer == RoadAnswer.AlreadyThere) ? OrderRejection.RoadIsThere
            : draft.Exists(cell => cell.Answer == RoadAnswer.Unknown) ? OrderRejection.RoadOutOfSight
            : OrderRejection.NoRoomForRoad;
    }

    /// <summary>True when nothing stands on <paramref name="cell"/> and Units can walk there.</summary>
    public bool IsFree(int cell) => !_covered[cell] && (_terrain == null || _terrain.IsWalkable(cell));

    /// <summary>
    /// The cells of a road for feet that joins one of <paramref name="from"/> to one of <paramref name="to"/>, each beside the one before, with as few new cells as can be:
    /// what lies there already costs nothing. Empty when none leads there over ground the Side knows. It goes round Rail-bed rather than across.
    /// </summary>
    public List<int> WayBetween(IEnumerable<int> from, IEnumerable<int> to)
    {
        ArgumentNullException.ThrowIfNull(from);
        HashSet<int> ends = [.. to.Where(IsForFeet)];
        int[] before = new int[_codes.Length];
        int[] cost = new int[_codes.Length];
        Array.Fill(cost, int.MaxValue);
        PriorityQueue<int, (int Cost, int Order)> open = new();
        int order = 0;
        foreach (int cell in from.Where(IsForFeet))
        {
            Reach(cell, cell, _codes[cell] == 0 ? 1 : 0);
        }

        while (ends.Count > 0 && open.TryDequeue(out int cell, out (int Cost, int Order) at))
        {
            if (at.Cost > cost[cell])
            {
                continue;
            }

            if (ends.Contains(cell))
            {
                List<int> way = [cell];
                while (before[way[^1]] != way[^1])
                {
                    way.Add(before[way[^1]]);
                }

                way.Reverse();
                return way;
            }

            // Straight on first, so that a way has few corners.
            RoadSides ahead = before[cell] == cell ? RoadSides.None : SideTo(before[cell], cell);
            Go(cell, ahead);
            foreach (RoadSides side in (RoadSides[])[RoadSides.North, RoadSides.East, RoadSides.South, RoadSides.West])
            {
                if (side != ahead)
                {
                    Go(cell, side);
                }
            }
        }

        return [];

        void Go(int cell, RoadSides side)
        {
            int next = _cells.Next(cell, side);
            if (next >= 0 && IsForFeet(next))
            {
                Reach(next, cell, cost[cell] + (_codes[next] == 0 ? 1 : 0));
            }
        }

        void Reach(int cell, int last, int price)
        {
            if (price < cost[cell])
            {
                cost[cell] = price;
                before[cell] = last;
                open.Enqueue(cell, (price, order++));
            }
        }
    }

    private bool IsForFeet(int cell) => _isKnown(cell) && IsFree(cell) && (_codes[cell] == 0 || new RoadCell(_codes[cell]).IsForFeet);

    private DraftCell DraftOf(RoadKind kind, int cell, RoadSides from, RoadSides to)
    {
        RoadCell here = new(_codes[cell]);
        if (!_isKnown(cell))
        {
            return new DraftCell(cell, here, RoadAnswer.Unknown);
        }

        if (!IsFree(cell))
        {
            return new DraftCell(cell, here, RoadAnswer.Blocked);
        }

        // Rails go over a Track as over open ground, but nobody builds a crossing for one.
        if (here.Kind == RoadKind.None || (here.Kind == RoadKind.Track && kind == RoadKind.RailBed))
        {
            return new DraftCell(cell, RoadCell.Of(kind), RoadAnswer.Free);
        }

        RoadSides way = from | to;
        bool isRail = kind == RoadKind.RailBed;
        if (here.IsCrossing)
        {
            bool alongIt = way == RoadSides.None || (way & (here.RailsAlongX == isRail ? RoadSides.AlongZ : RoadSides.AlongX)) == 0;
            return new DraftCell(cell, here, alongIt ? RoadAnswer.AlreadyThere : RoadAnswer.NotStraight);
        }

        if (!isRail && here.Kind != RoadKind.RailBed)
        {
            return here.IsWorseThan(kind)
                ? new DraftCell(cell, RoadCell.Of(kind), RoadAnswer.Free)
                : new DraftCell(cell, here, RoadAnswer.AlreadyThere);
        }

        if (isRail && here.Kind == RoadKind.RailBed)
        {
            return new DraftCell(cell, here, RoadAnswer.AlreadyThere);
        }

        if (kind == RoadKind.Track)
        {
            return new DraftCell(cell, here, RoadAnswer.NotStraight);
        }

        return Cross(cell, here, isRail, from, to);
    }

    /// <summary>A road that meets a Rail-bed, or the other way round: a crossing where the two go straight past each other.</summary>
    private DraftCell Cross(int cell, RoadCell here, bool isRail, RoadSides from, RoadSides to)
    {
        RoadSides across = isRail ? RoadLinks.RoadsBeside(_codes, _cells, cell) : RoadLinks.RailsBeside(_codes, _cells, cell);
        RoadSides way = from | to;
        if (way == RoadSides.None && !isRail)
        {
            // One click on a Rail-bed asks for a crossing there.
            way = (across & RoadSides.AlongX) != 0 ? RoadSides.AlongZ : RoadSides.AlongX;
        }

        bool goesOn = !isRail || (from != RoadSides.None && to != RoadSides.None);
        bool isStraight = (way & RoadSides.AlongX) == 0 || (way & RoadSides.AlongZ) == 0;
        bool alongX = (way & RoadSides.AlongX) != 0;
        bool isClear = (across & (alongX ? RoadSides.AlongX : RoadSides.AlongZ)) == 0;
        return goesOn && isStraight && isClear && way != RoadSides.None
            ? new DraftCell(cell, RoadCell.Crossing(railsAlongX: alongX == isRail), RoadAnswer.Free)
            : new DraftCell(cell, here, RoadAnswer.NotStraight);
    }

    private static RoadSides SideTo(int cell, int next) => next - cell == 1 ? RoadSides.East
        : next - cell == -1 ? RoadSides.West
        : next > cell ? RoadSides.South
        : RoadSides.North;

    private static int CellAt(float offset) => (int)SimMath.Floor(offset / BuildGrid.CellSize);
}
