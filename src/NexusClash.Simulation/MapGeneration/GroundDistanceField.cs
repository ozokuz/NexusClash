using System;
using System.Collections.Generic;

using System.Numerics;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Ground-path distance from one cell over the ground a Unit can actually walk: the navmesh is
/// baked for a <see cref="MapTerrain.AgentRadius"/> of half a cell, so a Unit's centre can only
/// stand where the whole circle around it is on walkable ground of one continuous height.
/// <para>
/// The field runs over the grid's cell corners. A corner is clear when the four cells around it
/// are walkable, meet at the corner within <see cref="MapTerrain.AgentMaxClimb"/> (so never across
/// a Cliff or a Ramp's side), and it isn't inside a solid footprint (a Deposit or an HQ). Paths
/// take 8-connected steps between clear corners and never cut a corner a straight step couldn't
/// take. A corridor one cell wide therefore has no clear corner and is closed, as it is on the
/// navmesh. A cell's distance is that of its nearest reachable corner.
/// </para>
/// <para>
/// Footprints block exactly what they cover, as their navmesh carve does (no agent radius is
/// added to a carve), and no step between two clear corners crosses a footprint at least a metre
/// across. A gap beside a footprint only opens where a corner falls in it; the rules keep the
/// Deposits of one Cluster at least a Unit's width apart (<see cref="MapGenerationRules.Problem"/>).
/// </para>
/// Costs are integers (10 straight, 14 diagonal) so the field is the same on every machine.
/// </summary>
public sealed class GroundDistanceField
{
    public const int StraightCost = 10;
    public const int DiagonalCost = 14;
    public const int Unreachable = int.MaxValue;

    /// <summary>From a cell corner to the cell's centre, rounded: half a diagonal step.</summary>
    private const int CornerToCentreCost = 7;

    private readonly MapTerrain _terrain;
    private readonly int _cornersX;
    private readonly bool[] _clear;
    private readonly int[] _cost;
    private readonly int[]? _tolls;

    private GroundDistanceField(MapTerrain terrain, bool[] clear, int[] cost, int[]? tolls)
    {
        _tolls = tolls;
        this._terrain = terrain;
        _cornersX = terrain.CellsX + 1;
        this._clear = clear;
        this._cost = cost;
    }

    /// <summary>
    /// The ground distance from <paramref name="sourceCell"/>. A source the Unit's circle can't
    /// stand on (beside a wall, or inside <paramref name="solidFootprints"/>) starts from the
    /// nearest ground it can, as a Unit snaps onto the navmesh.
    /// </summary>
    /// <param name="solidFootprints">World XZ rectangles nothing walks through, such as Deposits and HQs.</param>
    /// <param name="cutsCorners">
    /// Also steps past the point of a wall or Cliff between two clear corners, 0.7 m from the Unit's centre, as the navmesh does. Without it a gap that is only open aslant counts as closed.
    /// </param>
    public static GroundDistanceField From(MapTerrain terrain, int sourceCell, IReadOnlyList<GroundRect>? solidFootprints = null, bool cutsCorners = false)
    {
        int cornersX = terrain.CellsX + 1;
        int cornersZ = terrain.CellsZ + 1;
        bool[] clear = ClearCorners(terrain, solidFootprints);
        bool[] beside = clear;
        if (cutsCorners)
        {
            beside = new bool[clear.Length];
            Array.Fill(beside, true);
            BlockFootprints(beside, cornersX, cornersZ, terrain.Origin, solidFootprints);
        }

        GroundDistanceField field = Empty(terrain, clear, null);
        CostBuckets open = new();
        field.Seed(sourceCell, open);
        field.Spread(open, beside);
        return field;
    }

    /// <summary>
    /// The ground distance from the nearest of what stands on <paramref name="sources"/>, over the corners that <paramref name="clear"/> says are clear. To step on a corner costs its
    /// <paramref name="tolls"/> besides the way, none of them more than <paramref name="largestToll"/>.
    /// </summary>
    internal static GroundDistanceField Around(MapTerrain terrain, IReadOnlyList<NavFootprint> sources, bool[] clear, int[]? tolls = null, int largestToll = 0)
    {
        GroundDistanceField field = Empty(terrain, clear, tolls);
        CostBuckets open = new(DiagonalCost + (2 * largestToll));
        foreach (NavFootprint source in sources)
        {
            bool isSeeded = false;
            foreach (int corner in field.CornersNear(source.Center, source.Size, MapTerrain.CellSize, isReached: false))
            {
                if (clear[corner] && (tolls == null || tolls[corner] == 0))
                {
                    field._cost[corner] = 0;
                    open.Enqueue(corner, 0);
                    isSeeded = true;
                }
            }

            if (!isSeeded && terrain.TryWorldToCell(source.Center, out int x, out int z))
            {
                // All starts cost the same, as the open list needs.
                field.Seed(terrain.Index(x, z), open, isFree: true);
            }
        }

        field.Spread(open, clear);
        return field;
    }

    private static GroundDistanceField Empty(MapTerrain terrain, bool[] clear, int[]? tolls)
    {
        int[] cost = new int[clear.Length];
        Array.Fill(cost, Unreachable);
        return new GroundDistanceField(terrain, clear, cost, tolls);
    }

    /// <summary>Walks on from the corners in <paramref name="open"/> to all that can be reached.</summary>
    /// <param name="beside">Which corners a diagonal step may pass.</param>
    private void Spread(CostBuckets open, bool[] beside)
    {
        int cornersX = _cornersX;
        bool[] clear = _clear;
        int[] cost = _cost;
        int[]? tolls = _tolls;

        // A clear corner never lies on the grid's edge (see ClearCorners), so all eight neighbours exist.
        ReadOnlySpan<int> straight = [-cornersX, -1, 1, cornersX];
        while (open.TryDequeue(out int corner, out int current))
        {
            if (current != cost[corner])
            {
                continue;
            }

            foreach (int step in straight)
            {
                Relax(corner + step, current + StraightCost);
            }

            // A diagonal needs both straight steps beside it clear, or at least free of footprints.
            bool west = beside[corner - 1];
            bool east = beside[corner + 1];
            if (beside[corner - cornersX])
            {
                if (west)
                {
                    Relax(corner - cornersX - 1, current + DiagonalCost + TollBeside(corner - cornersX, corner - 1));
                }

                if (east)
                {
                    Relax(corner - cornersX + 1, current + DiagonalCost + TollBeside(corner - cornersX, corner + 1));
                }
            }

            if (beside[corner + cornersX])
            {
                if (west)
                {
                    Relax(corner + cornersX - 1, current + DiagonalCost + TollBeside(corner + cornersX, corner - 1));
                }

                if (east)
                {
                    Relax(corner + cornersX + 1, current + DiagonalCost + TollBeside(corner + cornersX, corner + 1));
                }
            }
        }

        void Relax(int neighbour, int next)
        {
            next += tolls == null ? 0 : tolls[neighbour];
            if (clear[neighbour] && next < cost[neighbour])
            {
                cost[neighbour] = next;
                open.Enqueue(neighbour, next);
            }
        }
    }

    /// <summary>What a step aslant costs besides the corner it ends on: nobody steps between two pieces that touch, so one of the two corners beside it is cut open as well.</summary>
    private int TollBeside(int one, int other) => _tolls == null ? 0 : SimMath.Min(_tolls[one], _tolls[other]);

    public bool IsReachable(int index) => CostAt(index) != Unreachable;

    /// <summary>
    /// True when a Unit can stand somewhere on cell <paramref name="index"/> at all: one of its
    /// corners is clear. Walkable cells without room (a strip one cell wide, the cells along a
    /// wall) are margin no Unit's centre ever reaches.
    /// </summary>
    public bool HasRoomToStand(int index)
    {
        int x = _terrain.XOf(index);
        int z = _terrain.ZOf(index);
        return _clear[z * _cornersX + x] || _clear[z * _cornersX + x + 1]
            || _clear[(z + 1) * _cornersX + x] || _clear[(z + 1) * _cornersX + x + 1];
    }

    /// <summary>Ground-path cost to the centre of cell <paramref name="index"/>, via its nearest reachable corner.</summary>
    public int CostAt(int index)
    {
        int x = _terrain.XOf(index);
        int z = _terrain.ZOf(index);
        int best = Unreachable;
        for (int dz = 0; dz <= 1; dz++)
        {
            for (int dx = 0; dx <= 1; dx++)
            {
                best = SimMath.Min(best, _cost[(z + dz) * _cornersX + x + dx]);
            }
        }

        return best == Unreachable ? Unreachable : best + CornerToCentreCost;
    }

    /// <summary>Ground-path distance in metres, or <see cref="float.PositiveInfinity"/> when unreachable.</summary>
    public float MetersAt(int index) => ToMeters(CostAt(index));

    /// <summary>
    /// Ground-path distance to where a Unit can stand within <paramref name="reach"/> of the
    /// edge of a <paramref name="footprint"/> centred on <paramref name="center"/>, as a Worker
    /// walks up to a Deposit; <see cref="float.PositiveInfinity"/> when no such spot is reachable.
    /// </summary>
    public float ApproachMeters(Vector3 center, Vector2 footprint, float reach)
    {
        int best = Unreachable;
        foreach (int corner in CornersNear(center, footprint, reach, isReached: true))
        {
            best = SimMath.Min(best, _cost[corner]);
        }

        return ToMeters(best);
    }

    /// <summary>How many reachable cell corners lie within <paramref name="reach"/> of the edge of a <paramref name="footprint"/> centred on <paramref name="center"/>: how open the way up to it is.</summary>
    public int CountApproaches(Vector3 center, Vector2 footprint, float reach)
    {
        int count = 0;
        foreach (int _ in CornersNear(center, footprint, reach, isReached: true))
        {
            count++;
        }

        return count;
    }

    /// <summary>The corners on the shortest way to where a Unit can stand within <paramref name="reach"/> of one of <paramref name="places"/>, from the start on; none when there is no way.</summary>
    internal List<int> WayTo(IReadOnlyList<NavFootprint> places, float reach)
    {
        int at = -1;
        foreach (NavFootprint place in places)
        {
            foreach (int corner in CornersNear(place.Center, place.Size, reach, isReached: true))
            {
                at = (at < 0 || _cost[corner] < _cost[at]) ? corner : at;
            }
        }

        List<int> way = [];
        ReadOnlySpan<int> steps = [-_cornersX, -1, 1, _cornersX, -_cornersX - 1, -_cornersX + 1, _cornersX - 1, _cornersX + 1];
        while (at >= 0)
        {
            way.Add(at);
            int before = -1;
            int left = _cost[at] - (_tolls?[at] ?? 0);
            for (int i = 0; i < steps.Length && before < 0; i++)
            {
                int from = at + steps[i];
                int one = at + (steps[i] < 0 ? -_cornersX : _cornersX);
                int other = from + (steps[i] < 0 ? _cornersX : -_cornersX);
                bool isOpen = i < 4 || (_clear[one] && _clear[other]);
                before = isOpen && _cost[from] != Unreachable && _cost[from] + (i < 4 ? StraightCost : DiagonalCost + TollBeside(one, other)) == left ? from : -1;
            }

            at = before;
        }

        way.Reverse();
        return way;
    }

    /// <param name="isReached">Only those a way leads to.</param>
    private IEnumerable<int> CornersNear(Vector3 center, Vector2 footprint, float reach, bool isReached)
    {
        foreach (int corner in CornersNear(_terrain, center, footprint, reach))
        {
            if (!isReached || _cost[corner] != Unreachable)
            {
                yield return corner;
            }
        }
    }

    /// <summary>The cell corners within <paramref name="reach"/> of the edge of a <paramref name="footprint"/> centred on <paramref name="center"/>, those on it too.</summary>
    internal static IEnumerable<int> CornersNear(MapTerrain terrain, Vector3 center, Vector2 footprint, float reach)
    {
        Vector2 origin = terrain.Origin;
        Vector2 half = footprint * 0.5f;
        float range = SimMath.Max(half.X, half.Y) + reach;
        int minX = SimMath.Max(0, (int)SimMath.Floor((center.X - range - origin.X) / MapTerrain.CellSize));
        int maxX = SimMath.Min(terrain.CellsX, (int)SimMath.Ceiling((center.X + range - origin.X) / MapTerrain.CellSize));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((center.Z - range - origin.Y) / MapTerrain.CellSize));
        int maxZ = SimMath.Min(terrain.CellsZ, (int)SimMath.Ceiling((center.Z + range - origin.Y) / MapTerrain.CellSize));
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float gapX = SimMath.Max(0f, SimMath.Abs(origin.X + x * MapTerrain.CellSize - center.X) - half.X);
                float gapZ = SimMath.Max(0f, SimMath.Abs(origin.Y + z * MapTerrain.CellSize - center.Z) - half.Y);
                if (gapX * gapX + gapZ * gapZ <= reach * reach)
                {
                    yield return (z * (terrain.CellsX + 1)) + x;
                }
            }
        }
    }

    /// <summary>
    /// True when every spot a Unit could reach in <paramref name="earlier"/> and can still stand
    /// on is still reachable here: whatever was added since only took ground away where it stands,
    /// without cutting off ground beyond it.
    /// </summary>
    public bool StillReachesEverywhere(GroundDistanceField earlier)
    {
        for (int corner = 0; corner < _cost.Length; corner++)
        {
            if (_clear[corner] && earlier._cost[corner] != Unreachable && _cost[corner] == Unreachable)
            {
                return false;
            }
        }

        return true;
    }

    private static float ToMeters(int cost)
    {
        return cost == Unreachable ? float.PositiveInfinity : cost * MapTerrain.CellSize / StraightCost;
    }

    /// <summary>
    /// Seeds the corners of <paramref name="sourceCell"/>, or of the nearest cell by ground with a
    /// clear corner when the source has none.
    /// </summary>
    /// <param name="isFree">The way from the source to there costs nothing.</param>
    private void Seed(int sourceCell, CostBuckets open, bool isFree = false)
    {
        if (!_terrain.IsWalkable(sourceCell))
        {
            return;
        }

        // Nearly always there is room right there.
        if (SeedCorners(sourceCell, isFree ? 0 : CornerToCentreCost, open))
        {
            return;
        }

        int[] walked = new int[_terrain.CellCount];
        Array.Fill(walked, Unreachable);
        PriorityQueue<int, int> cells = new();
        walked[sourceCell] = 0;
        cells.Enqueue(sourceCell, 0);
        while (cells.TryDequeue(out int cell, out int current))
        {
            if (current != walked[cell])
            {
                continue;
            }

            if (SeedCorners(cell, isFree ? 0 : current + CornerToCentreCost, open))
            {
                return;
            }

            int x = _terrain.XOf(cell);
            int z = _terrain.ZOf(cell);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !_terrain.InGrid(x + dx, z + dz))
                    {
                        continue;
                    }

                    int n = _terrain.Index(x + dx, z + dz);
                    if (!_terrain.CanStep(cell, n))
                    {
                        continue;
                    }

                    int next = current + (dx != 0 && dz != 0 ? DiagonalCost : StraightCost);
                    if (next < walked[n])
                    {
                        walked[n] = next;
                        cells.Enqueue(n, next);
                    }
                }
            }
        }
    }

    private bool SeedCorners(int cell, int startCost, CostBuckets open)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        bool seeded = false;
        for (int dz = 0; dz <= 1; dz++)
        {
            for (int dx = 0; dx <= 1; dx++)
            {
                int corner = (z + dz) * _cornersX + x + dx;
                if (_clear[corner] && startCost < _cost[corner])
                {
                    _cost[corner] = startCost;
                    open.Enqueue(corner, startCost);
                    seeded = true;
                }
            }
        }

        return seeded;
    }

    /// <summary>Which corners of the grid stay clear with <paramref name="solidFootprints"/> on the ground.</summary>
    internal static bool[] ClearCorners(MapTerrain terrain, IReadOnlyList<GroundRect>? solidFootprints)
    {
        bool[] clear = terrain.ClearCorners.ToArray();
        BlockFootprints(clear, terrain.CellsX + 1, terrain.CellsZ + 1, terrain.Origin, solidFootprints);
        return clear;
    }

    /// <summary>Which corners are clear; one on the grid's edge never is, as it has no cells beyond it.</summary>
    internal static bool[] CornersOf(MapTerrain terrain)
    {
        int cornersX = terrain.CellsX + 1;
        int cornersZ = terrain.CellsZ + 1;
        bool[] clear = new bool[cornersX * cornersZ];
        Vector2 origin = terrain.Origin;
        for (int z = 1; z < cornersZ - 1; z++)
        {
            for (int x = 1; x < cornersX - 1; x++)
            {
                Vector3 point = new(origin.X + x * MapTerrain.CellSize, 0f, origin.Y + z * MapTerrain.CellSize);
                clear[z * cornersX + x] = IsGroundClear(terrain, x, z, point);
            }
        }

        return clear;
    }

    private static void BlockFootprints(bool[] clear, int cornersX, int cornersZ, Vector2 origin, IReadOnlyList<GroundRect>? footprints)
    {
        foreach (GroundRect footprint in footprints ?? [])
        {
            BlockFootprint(clear, cornersX, cornersZ, origin, footprint);
        }
    }

    /// <summary>The four cells around corner (x, z) are walkable and meet there within a Unit's climb.</summary>
    internal static bool IsGroundClear(MapTerrain terrain, int x, int z, Vector3 point)
    {
        float low = float.MaxValue;
        float high = float.MinValue;
        for (int dz = -1; dz <= 0; dz++)
        {
            for (int dx = -1; dx <= 0; dx++)
            {
                int cell = terrain.Index(x + dx, z + dz);
                if (!terrain.IsWalkable(cell))
                {
                    return false;
                }

                float height = terrain.SurfaceHeight(cell, point);
                low = SimMath.Min(low, height);
                high = SimMath.Max(high, height);
            }
        }

        return high - low <= MapTerrain.AgentMaxClimb;
    }

    /// <summary>Clears every corner strictly inside <paramref name="footprint"/>.</summary>
    private static void BlockFootprint(bool[] clear, int cornersX, int cornersZ, Vector2 origin, GroundRect footprint)
    {
        int minX = SimMath.Max(0, (int)SimMath.Floor((footprint.Position.X - origin.X) / MapTerrain.CellSize));
        int maxX = SimMath.Min(cornersX - 1, (int)SimMath.Ceiling((footprint.End.X - origin.X) / MapTerrain.CellSize));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((footprint.Position.Y - origin.Y) / MapTerrain.CellSize));
        int maxZ = SimMath.Min(cornersZ - 1, (int)SimMath.Ceiling((footprint.End.Y - origin.Y) / MapTerrain.CellSize));
        for (int z = minZ; z <= maxZ; z++)
        {
            float worldZ = origin.Y + z * MapTerrain.CellSize;
            if (worldZ <= footprint.Position.Y || worldZ >= footprint.End.Y)
            {
                continue;
            }

            for (int x = minX; x <= maxX; x++)
            {
                float worldX = origin.X + x * MapTerrain.CellSize;
                if (worldX > footprint.Position.X && worldX < footprint.End.X)
                {
                    clear[z * cornersX + x] = false;
                }
            }
        }
    }
}
