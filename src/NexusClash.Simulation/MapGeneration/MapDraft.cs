using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The Map one generator attempt is building, handed from stage to stage. The outline stage makes
/// <see cref="Terrain"/>; later stages reshape it (<see cref="MapElevation"/>, Obstacles #105),
/// choose one HQ per Side and place Clusters. HQ distance fields are refreshed by <see cref="SetHqs"/>.
/// </summary>
public sealed class MapDraft
{
    private readonly List<GeneratedCluster> _clusters = new();
    private readonly List<GeneratedObstacle> _obstacles = new();
    private readonly List<ReservedPlace> _reserved = new();
    private readonly Dictionary<(int Cells, int ClearCells, bool IsClosed, bool PartsChannels), List<Vector3>> _groundFor = new();
    private int[] _hqCells = [];
    private GroundDistanceField[] _hqFields = [];

    public MapDraft(MapSettings settings, MapGenerationRules rules, MapTerrain terrain)
    {
        Settings = settings;
        Rules = rules;
        Terrain = terrain;
    }

    public MapSettings Settings { get; }
    public MapGenerationRules Rules { get; }
    public MapTerrain Terrain { get; }

    /// <summary>Each Side's HQ cell, in Seat order; empty until <see cref="SetHqs"/>.</summary>
    public IReadOnlyList<int> HqCells => _hqCells;

    /// <summary>The ground distance from each Side's HQ, in Seat order.</summary>
    public IReadOnlyList<GroundDistanceField> HqFields => _hqFields;

    public bool HasHqs => _hqCells.Length > 0;

    /// <summary>The Sides the Map is for, one per HQ, in Seat order.</summary>
    public IReadOnlyList<SideId> Sides => MatchFormats.Sides(Rules.Format);

    public IReadOnlyList<GeneratedCluster> Clusters => _clusters;
    public IReadOnlyList<GeneratedObstacle> Obstacles => _obstacles;

    /// <summary>The places kept free, which nothing else may stand on.</summary>
    public IReadOnlyList<ReservedPlace> Reserved => _reserved;

    /// <summary>The number of the next set of <see cref="Reserved"/> places.</summary>
    public int NextReservedSet { get; private set; }

    /// <summary>The set of the room in the middle while it is kept free (<see cref="MiddleRoomRules"/>); null on a Map that only looks for it at the end.</summary>
    internal int? MiddleSet { get; set; }

    /// <summary>How many of the closed places it should have (<see cref="PlaceSetRules.IsClosed"/>) this try makes room for, in thousandths. The more tries failed, the fewer.</summary>
    public int ClosedPerMille { get; init; } = 1000;

    /// <summary>True when this try is given up at once without room for the closed places that matter most and a ground of each kind there has to be. When all tries were, the Map is made without closed places.</summary>
    public bool NeedsClosed { get; init; }

    /// <summary>How wide its hills are, in percent of what they are otherwise. A try after many without room for closed places has fewer and wider ones, as tall and with as much high ground.</summary>
    public int HillPercent { get; init; } = 100;

    /// <summary>How far round the middle of the Map no hill stands, in metres. The middle is about as far from everybody, so that is where such a try has its best chance of a place that is fair for all.</summary>
    public float OpenMiddle { get; init; }

    /// <summary>Where the HQs go on a Map whose hills were made for them (<see cref="TimedLand"/>); null on others, which look for the best sites.</summary>
    internal int[]? PlannedHqs { get; set; }

    /// <summary>The cells of the dry ways between its hills, which nothing may stand on; null on a Map without such ways.</summary>
    internal bool[]? DryWays { get; set; }

    /// <summary>The dry ground in the middle where those ways meet, on a Map with channels. A place for everybody may stand there: people walk round it from one way to the next. Null on other Maps.</summary>
    internal bool[]? DryMiddle { get; set; }

    /// <summary>True when some of a footprint round <paramref name="center"/> lies on a dry way, or on ground that the clock closes unless it <paramref name="mayClose"/>. What only a Storm closes is good enough, but nothing stays where closing ground burns unless the channels <paramref name="part"/> round it.</summary>
    internal bool IsUnfitToStay(Vector3 center, float halfX, float halfZ, bool mayClose = false, bool part = false)
    {
        if (Rules.TimedLand is not TimedLandRules timed)
        {
            return false;
        }

        // Nothing that is to stay stands on an island that can fall.
        if (timed.Land.Islands != null && Terrain.IsAreaClosed(center, halfX, halfZ, (1 << IslandsRecord.MostMarked) - 1))
        {
            return true;
        }

        if (timed.Burns && !part && Terrain.IsAreaClosed(center, halfX, halfZ, timed.Ever))
        {
            return true;
        }

        if (!mayClose && Terrain.IsAreaClosed(center, halfX, halfZ, timed.Ever & timed.ByClock))
        {
            return true;
        }

        for (float z = center.Z - halfZ + (MapTerrain.CellSize * 0.5f); z < center.Z + halfZ; z += MapTerrain.CellSize)
        {
            for (float x = center.X - halfX + (MapTerrain.CellSize * 0.5f); x < center.X + halfX; x += MapTerrain.CellSize)
            {
                if (Terrain.TryWorldToCell(new Vector3(x, 0f, z), out int cellX, out int cellZ) && Terrain.Index(cellX, cellZ) is var cell && DryWays?[cell] == true && DryMiddle?[cell] != true)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>How many of the kinds of places there should be had no room with these HQs.</summary>
    public int MissingPlaces { get; set; }

    /// <summary>How far this Map falls short of the <see cref="Reserved"/> places it should have. One that does is only taken when no try brings a better one.</summary>
    public PlaceShortage Shortage { get; set; }

    /// <summary>
    /// Optional override of each cell's Elevation level (0 = base, higher = High ground), for
    /// authored test drafts. Null in generation, where <see cref="CellElevation"/> reads
    /// <see cref="MapTerrain.LevelAt(int)"/>.
    /// </summary>
    public Func<int, int>? CellElevationProvider { get; set; }

    /// <summary>Elevation level of <paramref name="cell"/>: the terrain's, unless <see cref="CellElevationProvider"/> overrides it.</summary>
    public int CellElevation(int cell) => CellElevationProvider?.Invoke(cell) ?? Terrain.LevelAt(cell);

    /// <summary>
    /// The centre of <paramref name="side"/>'s HQ footprint on the ground, snapped to the Build grid
    /// (ADR 0014): the footprint covers whole cells round its HQ cell, so an HQ an even number of
    /// cells wide is centred on the HQ cell's near corner, which still lies in that cell.
    /// </summary>
    public Vector3 HqPosition(SideId side)
    {
        int cell = HqCell(side);
        int widthCells = SimMath.Max(1, (int)SimMath.Round(Rules.HqFootprint.X / MapTerrain.CellSize));
        int depthCells = SimMath.Max(1, (int)SimMath.Round(Rules.HqFootprint.Y / MapTerrain.CellSize));
        Vector3 center = Terrain.CellCenter(cell);
        center.X -= (1 - (widthCells % 2)) * MapTerrain.CellSize * 0.5f;
        center.Z -= (1 - (depthCells % 2)) * MapTerrain.CellSize * 0.5f;
        center.Y = Terrain.CellHeight(cell);
        return center;
    }

    public int HqCell(SideId side) => _hqCells[(int)side];

    public GroundDistanceField FieldFor(SideId side) => _hqFields[(int)side];

    /// <summary>Sets every Side's HQ cell, in Seat order, and computes the ground distance from each.</summary>
    public void SetHqs(params int[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _hqCells = (int[])cells.Clone();
        MeasureFromHqs();
    }

    /// <summary>Recomputes the HQ distance fields after a stage changed walkability.</summary>
    public void RefreshHqFields()
    {
        _groundFor.Clear();
        MeasureFromHqs();
    }

    /// <summary>The spots whose ground could hold a place of <paramref name="rules"/>, whoever and whatever stands there. They are looked for once, however often the HQs move.</summary>
    internal IReadOnlyList<Vector3> GroundFor(PlaceSetRules rules, Func<List<Vector3>> find)
    {
        (int, int, bool, bool) kind = (rules.Cells, rules.ClearCells, rules.IsClosed, rules.PartsChannels);
        if (!_groundFor.TryGetValue(kind, out List<Vector3>? spots))
        {
            spots = find();
            _groundFor[kind] = spots;
        }

        return spots;
    }

    private void MeasureFromHqs()
    {
        _hqFields = new GroundDistanceField[_hqCells.Length];
        for (int i = 0; i < _hqCells.Length; i++)
        {
            _hqFields[i] = GroundDistanceField.From(Terrain, _hqCells[i]);
        }
    }

    /// <summary>Keeps the places of one more set free.</summary>
    internal void Reserve(IReadOnlyList<ReservedPlace> set)
    {
        _reserved.AddRange(set);
        NextReservedSet++;
    }

    /// <summary>Gives the places of set <paramref name="set"/> back.</summary>
    internal void Release(int set) => _reserved.RemoveAll(place => place.Set == set);

    /// <summary>Gives all places back, for a Map whose HQs move.</summary>
    internal void ReleaseAll() => _reserved.Clear();

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would share ground with a place that is kept free.</summary>
    internal bool IsReserved(Vector3 center, float halfX, float halfZ)
    {
        foreach (ReservedPlace place in _reserved)
        {
            if (place.Overlaps(center, halfX + place.WayRound, halfZ + place.WayRound))
            {
                return true;
            }
        }

        return false;
    }

    public void AddCluster(GeneratedCluster cluster) => _clusters.Add(cluster);
    public void AddObstacle(GeneratedObstacle obstacle) => _obstacles.Add(obstacle);
}
