using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Roads;

/// <summary>
/// The roads of a match by cell of the Build grid, what each Side has planned, and what each Team has seen of them. A road belongs to the
/// ground: anyone may use it. It is a graph too. <see cref="LinksOf"/> says where a cell leads, <see cref="IsJunction"/> where Carts have to
/// take turns, and <see cref="TryFindRoute"/> finds a Cart's way. <see cref="Version"/> moves with every change, so whoever keeps a route
/// knows when to look again.
/// </summary>
public sealed partial class RoadNetwork
{
    private readonly byte[] _codes;
    private readonly RoadSides[] _links;

    /// <summary>The Rail-bed cells that stand in the way already; the others wait for the next batch.</summary>
    private readonly bool[] _walls;

    /// <summary>The roads each Team has seen, by Team index; empty without Fog of war.</summary>
    private readonly byte[][] _seen;

    /// <summary>What each Side has planned, by Seat, in cell order.</summary>
    private readonly SortedDictionary<int, RoadPlan>[] _plans;

    /// <summary>The Workers on it, in Unit id order.</summary>
    private readonly List<RoadJob> _jobs = [];

    /// <summary>Every cell that has or had a road, stands in the way, or that a Team believes has one: nothing else needs a look. Its order decides nothing.</summary>
    private readonly List<int> _touched = [];
    private readonly bool[] _isTouched;

    internal RoadNetwork(BuildGrid grid, MapGeneration.MapTerrain? terrain, RoadsRecord rules, int sides, int teams)
    {
        Grid = grid;
        Cells = new RoadCells(grid, terrain);
        Rules = rules;
        int cells = grid.CellsX * grid.CellsZ;
        _codes = new byte[cells];
        _links = new RoadSides[cells];
        _walls = new bool[cells];
        _isTouched = new bool[cells];
        _labels = new int[cells];
        _seen = new byte[teams][];
        for (int i = 0; i < teams; i++)
        {
            _seen[i] = new byte[cells];
        }

        _plans = new SortedDictionary<int, RoadPlan>[sides];
        _payments = new List<RoadPayment>[sides];
        for (int i = 0; i < sides; i++)
        {
            _plans[i] = [];
            _payments[i] = [];
        }

        _search = new RoadSearch(this);
    }

    public BuildGrid Grid { get; }

    /// <summary>Which cell a road leads to from which.</summary>
    public RoadCells Cells { get; }

    public RoadsRecord Rules { get; }

    /// <summary>Goes up with every road that is laid or torn up, and with a restored Keyframe. Not match state.</summary>
    public int Version { get; private set; } = 1;

    /// <summary>Goes up with <see cref="Version"/> and with what is planned or seen: a view made before may be out of date.</summary>
    internal int ViewVersion { get; private set; } = 1;

    /// <summary>How many cells have a road.</summary>
    public int Count { get; private set; }

    /// <summary>Every road by cell, row by row, as <see cref="RoadCell.Code"/>.</summary>
    public ReadOnlySpan<byte> Codes => _codes;

    /// <summary>The number of cell (<paramref name="x"/>, <paramref name="z"/>) of the Build grid.</summary>
    public int IndexOf(int x, int z) => (z * Grid.CellsX) + x;

    public bool Contains(int x, int z) => x >= 0 && z >= 0 && x < Grid.CellsX && z < Grid.CellsZ;

    /// <summary>The middle of <paramref name="cell"/>, at height 0.</summary>
    public System.Numerics.Vector3 CenterOf(int cell) => Grid.CellCenter(cell % Grid.CellsX, cell / Grid.CellsX);

    public RoadCell At(int cell) => new(_codes[cell]);

    /// <summary>The road under <paramref name="position"/>; none off the grid.</summary>
    public RoadCell At(System.Numerics.Vector3 position) => Grid.TryCellAt(position, out int x, out int z) ? At(IndexOf(x, z)) : default;

    /// <summary>The sides on which one can go on from <paramref name="cell"/>.</summary>
    public RoadSides LinksOf(int cell) => _links[cell];

    /// <summary>The cell next to <paramref name="cell"/> on <paramref name="side"/>; -1 past the edge of the grid and across a Cliff.</summary>
    public int NextTo(int cell, RoadSides side) => Cells.Next(cell, side);

    /// <summary>True where three or more ways meet, or rails and a road: one Cart at a time may be on it.</summary>
    public bool IsJunction(int cell) => At(cell).IsCrossing || System.Numerics.BitOperations.PopCount((uint)_links[cell]) >= 3;

    /// <summary>True when whoever came to <paramref name="cell"/> heading for <paramref name="heading"/> may leave it on <paramref name="side"/>: anywhere it leads, but straight on over a crossing.</summary>
    public bool CanLeave(int cell, RoadSides heading, RoadSides side) =>
        (_links[cell] & side) != 0 && (!At(cell).IsCrossing || heading == RoadSides.None || side == heading);

    /// <summary>How far from the middle of a cell, to its right, a Cart drives that heads for <paramref name="heading"/>: each cell has two files.</summary>
    public static System.Numerics.Vector3 FileOffset(RoadSides heading, float right) => heading switch
    {
        RoadSides.North => new System.Numerics.Vector3(right, 0f, 0f),
        RoadSides.South => new System.Numerics.Vector3(-right, 0f, 0f),
        RoadSides.East => new System.Numerics.Vector3(0f, 0f, right),
        RoadSides.West => new System.Numerics.Vector3(0f, 0f, -right),
        _ => default,
    };

    /// <summary>What <paramref name="side"/> has planned, in cell order.</summary>
    public IReadOnlyDictionary<int, RoadPlan> PlansOf(SideId side) => side == SideId.Neutral ? System.Collections.Immutable.ImmutableDictionary<int, RoadPlan>.Empty : _plans[(int)side];

    internal void SetPlan(SideId side, int cell, RoadPlan plan)
    {
        _plans[(int)side][cell] = plan;
        ViewVersion++;
    }

    /// <summary>Counts work on a plan, which no view shows.</summary>
    internal void NoteWork(SideId side, int cell, RoadPlan plan) => _plans[(int)side][cell] = plan;

    internal void RemovePlan(SideId side, int cell)
    {
        if (_plans[(int)side].Remove(cell))
        {
            ViewVersion++;
        }
    }

    internal void DropPlansOf(SideId side)
    {
        _plans[(int)side].Clear();
        _payments[(int)side].Clear();
        ViewVersion++;
    }

    /// <summary>Lays <paramref name="road"/> on <paramref name="cell"/>, or tears up what is there for none.</summary>
    internal void Set(int cell, RoadCell road)
    {
        if (_codes[cell] == road.Code)
        {
            return;
        }

        Count += (road.Code != 0 ? 1 : 0) - (_codes[cell] != 0 ? 1 : 0);
        _codes[cell] = road.Code;
        NoteTrack(cell, road);
        Touch(cell);
        LinkAround(cell);
        AreWallsBehind = true;
        Changed();
    }

    private void Changed()
    {
        Version++;
        ViewVersion++;
        _areLabelsOld = true;
    }

    private void Touch(int cell)
    {
        if (!_isTouched[cell])
        {
            _isTouched[cell] = true;
            _touched.Add(cell);
        }
    }

    /// <summary>A link depends on both cells and on where a Rail-bed among them runs on to: nothing more than two cells away changes.</summary>
    private void LinkAround(int cell)
    {
        int cellX = cell % Grid.CellsX;
        int cellZ = cell / Grid.CellsX;
        for (int z = SimMath.Max(0, cellZ - 2); z <= SimMath.Min(Grid.CellsZ - 1, cellZ + 2); z++)
        {
            for (int x = SimMath.Max(0, cellX - 2); x <= SimMath.Min(Grid.CellsX - 1, cellX + 2); x++)
            {
                _links[IndexOf(x, z)] = RoadLinks.Of(_codes, Cells, IndexOf(x, z));
            }
        }
    }

    // Workers.

    internal bool HasJobs => _jobs.Count > 0;

    internal RoadJob? JobOf(EntityId unit)
    {
        int index = _jobs.FindIndex(job => job.Unit == unit);
        return index < 0 ? null : _jobs[index];
    }

    /// <summary>Gives <paramref name="unit"/> its next cell, or its first.</summary>
    internal void SetJob(EntityId unit, int cell)
    {
        int index = _jobs.FindIndex(job => job.Unit == unit);
        if (index >= 0)
        {
            _jobs[index] = new RoadJob(unit, cell);
            return;
        }

        _jobs.Add(new RoadJob(unit, cell));
        _jobs.Sort((a, b) => a.Unit.CompareTo(b.Unit));
    }

    internal void EndJob(EntityId unit)
    {
        if (_jobs.Count > 0)
        {
            _jobs.RemoveAll(job => job.Unit == unit);
        }
    }

    /// <summary>
    /// The planned cell of <paramref name="side"/> nearest <paramref name="from"/>, no further than <paramref name="reach"/> from
    /// <paramref name="around"/>: one nobody works on before one that somebody does. -1 without any. The first of equally near ones.
    /// </summary>
    internal int NextPlanned(SideId side, System.Numerics.Vector3 from, System.Numerics.Vector3 around, float reach)
    {
        int best = -1;
        float closest = float.PositiveInfinity;
        foreach (int cell in _plans[(int)side].Keys)
        {
            System.Numerics.Vector3 center = CenterOf(cell);
            if (Flat(center - around) > reach * reach)
            {
                continue;
            }

            // Taken cells come after every free one in reach.
            float distance = Flat(center - from) + (_jobs.Exists(job => job.Cell == cell) ? 1e6f : 0f);
            if (distance < closest)
            {
                (best, closest) = (cell, distance);
            }
        }

        return best;
    }

    private static float Flat(System.Numerics.Vector3 offset) => (offset.X * offset.X) + (offset.Z * offset.Z);

    // State.

    /// <summary>The roads in cell order, which of them stand in the way, what each Team has seen, the plans by Seat, what was paid for them and the Workers on them.</summary>
    internal void Walk(IStateWalker walker)
    {
        WalkBytes(walker, _codes);
        WalkWalls(walker);
        foreach (byte[] seen in _seen)
        {
            WalkBytes(walker, seen);
        }

        foreach (SortedDictionary<int, RoadPlan> plans in _plans)
        {
            WalkPlans(walker, plans);
        }

        WalkPayments(walker);
        WalkTracks(walker);
        Match.WalkList(walker, _jobs, job => RoadJob.Walk(walker, job));
        if (walker.IsReading)
        {
            Restored();
        }
    }

    private void Restored()
    {
        Count = 0;
        _touched.Clear();
        Array.Clear(_isTouched);
        for (int cell = 0; cell < _codes.Length; cell++)
        {
            Count += _codes[cell] != 0 ? 1 : 0;
            _links[cell] = RoadLinks.Of(_codes, Cells, cell);
            if (_codes[cell] != 0 || _walls[cell] || Array.Exists(_seen, seen => seen[cell] != 0))
            {
                Touch(cell);
            }
        }

        AreWallsBehind = true;
        Changed();
    }

    /// <summary>The cells that aren't 0, in order: roads are few on a large Map.</summary>
    private static void WalkBytes(IStateWalker walker, byte[] values)
    {
        if (walker.IsReading)
        {
            Array.Clear(values);
            for (int cell = -1; ;)
            {
                walker.Walk(ref cell);
                if (cell < 0)
                {
                    return;
                }

                int read = 0;
                walker.Walk(ref read);
                values[cell] = (byte)read;
            }
        }

        int start = 0;
        while (values.AsSpan(start).IndexOfAnyExcept((byte)0) is >= 0 and int offset)
        {
            int cell = start + offset;
            int value = values[cell];
            walker.Walk(ref cell);
            walker.Walk(ref value);
            start = cell + 1;
        }

        int end = -1;
        walker.Walk(ref end);
    }

    private void WalkWalls(IStateWalker walker)
    {
        if (walker.IsReading)
        {
            Array.Clear(_walls);
            for (int cell = -1; ;)
            {
                walker.Walk(ref cell);
                if (cell < 0)
                {
                    return;
                }

                _walls[cell] = true;
            }
        }

        int start = 0;
        while (_walls.AsSpan(start).IndexOf(true) is >= 0 and int offset)
        {
            int cell = start + offset;
            walker.Walk(ref cell);
            start = cell + 1;
        }

        int end = -1;
        walker.Walk(ref end);
    }

    private static void WalkPlans(IStateWalker walker, SortedDictionary<int, RoadPlan> plans)
    {
        int count = plans.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            plans.Clear();
            for (int i = 0; i < count; i++)
            {
                int cell = 0;
                walker.Walk(ref cell);
                plans[cell] = RoadPlan.Walk(walker, default);
            }

            return;
        }

        foreach ((int cell, RoadPlan plan) in plans)
        {
            int at = cell;
            walker.Walk(ref at);
            RoadPlan.Walk(walker, plan);
        }
    }
}
