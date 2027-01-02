using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Fog;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Roads in a Match mode that has them (<see cref="RoadsRecord"/>): how fast Units go on them and off them, what a building does to a road
/// under it, when Rail-bed starts to stand in the way, and which buildings a Faction can't carry between. In any other mode none of this
/// does anything.
/// </summary>
public sealed partial class Match
{
    private readonly RoadNetwork? _roads;

    /// <summary>How fast the Units of each Side go where no road is, by Seat; what is neutral isn't slowed.</summary>
    private readonly float[] _offRoadSpeeds = [];

    /// <summary>The roads of the match; null in a mode without any.</summary>
    public RoadNetwork? Roads => _roads;

    /// <summary>Lays a finished stretch along X or Z, for nothing: how a test or a screenshot stages a colony.</summary>
    public void StageRoad(RoadKind kind, (int X, int Z) from, (int X, int Z) to)
    {
        RoadNetwork roads = _roads ?? throw new System.InvalidOperationException("This Match mode has no roads.");
        for (int z = SimMath.Min(from.Z, to.Z); z <= SimMath.Max(from.Z, to.Z); z++)
        {
            for (int x = SimMath.Min(from.X, to.X); x <= SimMath.Max(from.X, to.X); x++)
            {
                roads.Set(roads.IndexOf(x, z), RoadCell.Of(kind));
            }
        }
    }

    /// <summary>
    /// True when Units of <paramref name="side"/> can't carry Goods from <paramref name="from"/> to <paramref name="to"/> because no road
    /// joins the two buildings, and its Faction carries on roads only (<see cref="FactionRoadsRecord.CarriesOnRoadsOnly"/>).
    /// </summary>
    public bool LacksRoad(SideId side, EntityId from, EntityId to) =>
        from != to && _roads is RoadNetwork roads && side != SideId.Neutral && FactionOf(side).Roads is { CarriesOnRoadsOnly: true }
        && _buildingsById.TryGetValue(from, out BuildingState? source) && _buildingsById.TryGetValue(to, out BuildingState? target)
        && !roads.Joins(source.NavFootprint, target.NavFootprint);

    /// <summary>
    /// The cheapest road that would join <paramref name="from"/> to <paramref name="to"/>, as far as <paramref name="side"/> knows the ground: the cells where it starts, turns and
    /// ends. It goes round landings, grounds for events and plots, where no road is ever laid. Empty when it knows of none.
    /// </summary>
    public IReadOnlyList<(int X, int Z)> RoadWayBetween(SideId side, BuildingState from, BuildingState to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (_roads is not RoadNetwork roads)
        {
            return [];
        }

        RoadGround ground = RoadGroundOf(roads, side, RoadsAndPlansOf(roads, side), VisibilityState.Explored, PlacesKeptFree());
        List<int> way = ground.WayBetween(DoorCells(from), DoorCells(to));
        List<(int X, int Z)> corners = [];
        for (int i = 0; i < way.Count; i++)
        {
            if (i == 0 || i == way.Count - 1 || way[i] - way[i - 1] != way[i + 1] - way[i])
            {
                corners.Add((way[i] % BuildGrid.CellsX, way[i] / BuildGrid.CellsX));
            }
        }

        return corners;

        IEnumerable<int> DoorCells(BuildingState building) => RoadGround.CellsUnder(BuildGrid, building.NavFootprint, roads.Rules.DoorReach);
    }

    /// <summary>How fast <paramref name="unit"/> goes where it stands, in metres a second: its own speed, as what it carries and the road under it or the lack of one change it.</summary>
    internal float PaceOf(UnitState unit) => IsShorted(unit) ? 0f
        : MoodSpeedOf(unit) * LoadFactorOf(unit) * LightPaceOf(unit) * HurtPaceOf(unit) * SurveyPaceOf(unit.Id) * (_roads is not RoadNetwork roads ? unit.Speed * WaterSpeedAt(unit.Position) : unit.Speed * GroundSpeed(roads, unit.Side, unit.Position));

    private float GroundSpeed(RoadNetwork roads, SideId side, Vector3 place) =>
        roads.At(place) is { IsForFeet: true } road ? roads.Rules.Of(road.IsCrossing ? RoadKind.Dirt : road.Kind).FootSpeed : OffRoadSpeedOf(side) * WaterSpeedAt(place);

    /// <summary>How fast people without a road get on at <paramref name="place"/>, as a share of their pace on firm ground: less on frozen water. Ice that breaks or freezes (#220) is asked for here, and in <see cref="IsOnWater"/>.</summary>
    private float WaterSpeedAt(Vector3 place) => Environment.Water is FrozenWaterRecord water && Map?.Terrain.IsWaterAt(place) == true ? water.SpeedPercent / 100f : 1f;

    /// <summary>True when any frozen water lies under the rectangle that reaches so far from <paramref name="center"/>. Nothing is built there.</summary>
    private bool IsOnWater(Vector3 center, float halfX, float halfZ) => Map?.Terrain.TouchesWater(center, halfX, halfZ) == true;

    private float OffRoadSpeedOf(SideId side) => side == SideId.Neutral ? 1f : _offRoadSpeeds[(int)side];

    private RoadNetwork? CreateRoads() => Mode.Roads is RoadsRecord rules
        ? new RoadNetwork(BuildGrid, Map?.Terrain, rules, _sides.Count, Settings.FogOfWar ? _sides.Count : 0)
        : null;

    /// <summary>The way <paramref name="unit"/> walks: over roads where that is quicker.</summary>
    internal Vector3[] FindPath(UnitState unit, Vector3 from, Vector3 to)
    {
        ushort closed = ClosedTo(unit);
        Vector3[] direct = FindPath(from, to, closed);
        if (_roads is not { Count: > 0 } roads || direct.Length == 0)
        {
            return direct;
        }

        float offRoad = OffRoadSpeedOf(unit.Side);
        Vector3 end = direct[^1];
        float time = WalkTime(roads, unit.Side, from, direct);
        IReadOnlyList<int> over = roads.WalkOver(from, end, time, offRoad, ShutCellsFor(closed));
        if (over.Count < 2)
        {
            return direct;
        }

        List<Vector3> way = [];
        // Who stands on the first cell already goes on from there, not back to its middle.
        bool isOnRoad = roads.Grid.TryCellAt(from, out int x, out int z) && roads.IndexOf(x, z) == over[0];
        if (isOnRoad)
        {
            way.Add(from);
        }
        else if (!TryAddLeg(way, from, OnRoad(roads, over[0]), closed))
        {
            return direct;
        }

        for (int i = 1; i < over.Count - 1; i++)
        {
            if (over[i] - over[i - 1] != over[i + 1] - over[i])
            {
                way.Add(OnRoad(roads, over[i]));
            }
        }

        way.Add(OnRoad(roads, over[^1]));
        return TryAddLeg(way, way[^1], end, closed) && WalkTime(roads, unit.Side, from, way) < time ? [.. way] : direct;
    }

    private Vector3 OnRoad(RoadNetwork roads, int cell)
    {
        Vector3 center = roads.CenterOf(cell);
        return center with { Y = GroundHeightAt(center) };
    }

    /// <summary>Goes on from the end of <paramref name="way"/> across open ground; false when that leads nowhere.</summary>
    private bool TryAddLeg(List<Vector3> way, Vector3 from, Vector3 to, ushort closed)
    {
        NavPath leg = Pathfinder.FindPath(from, to, closed);
        if (!leg.IsComplete)
        {
            return false;
        }

        way.AddRange(way.Count == 0 ? leg.Corners : leg.Corners.Skip(1));
        return true;
    }

    /// <summary>How long a Unit of <paramref name="side"/> takes along <paramref name="way"/>, in metres at full speed on open ground. Looks at the ground once a metre.</summary>
    private float WalkTime(RoadNetwork roads, SideId side, Vector3 from, IReadOnlyList<Vector3> way)
    {
        float time = 0f;
        foreach (Vector3 to in way)
        {
            Vector2 step = new(to.X - from.X, to.Z - from.Z);
            float length = SimMath.Length(step);
            int parts = SimMath.Max(1, (int)SimMath.Ceiling(length));
            for (int i = 0; i < parts; i++)
            {
                time += length / parts / GroundSpeed(roads, side, Vector3.Lerp(from, to, (i + 0.5f) / parts));
            }

            from = to;
        }

        return time;
    }

    /// <summary>The roads' part of a tick, before its one change of the navmesh: a Team looks at the roads it sees, and now and then new Rail-bed starts to stand in the way.</summary>
    private void TickRoads()
    {
        if (_roads is not RoadNetwork roads)
        {
            return;
        }

        TickTracks(roads);
        if (Fog.Enabled)
        {
            // One Team a tick: what somebody saw of a road isn't out of date after a few of them.
            roads.Look(Fog.Teams[(int)(_tick % Fog.Teams.Count)]);
        }

        int batch = SimMath.Max(1, (int)SimMath.Round(roads.Rules.RailBatchSeconds * TickRate.TicksPerSecond));
        if (roads.AreWallsBehind && _tick % batch == 0 && roads.RaiseWalls(CellsUnderUnits(), rising => WallsThatShutIn(roads, rising)))
        {
            PushRailWalls(roads);
        }
    }

    /// <summary>
    /// Those of <paramref name="rising"/> that would shut in a Unit, a building or a Deposit, whoever's it is and whether or not the Side that
    /// drew them knew of it. They stay open to walk over until that is no longer so.
    /// </summary>
    private HashSet<int> WallsThatShutIn(RoadNetwork roads, List<int> rising)
    {
        List<NavFootprint> places = [.. BuildingsAndUnits(), .. _deposits.Where(deposit => !deposit.IsDepleted).Select(FootprintOf)];
        return new Economy.WalkingGround(GroundCorners, Pathfinder.Footprints.Values).ThoseShuttingIn(rising, places);
    }

    private void PushRailWalls(RoadNetwork roads)
    {
        List<KeyValuePair<EntityId, NavFootprint>> walls = roads.WallFootprints(GroundHeightAt);
        HashSet<EntityId> standing = [.. walls.Select(wall => wall.Key)];
        foreach (EntityId id in Pathfinder.Footprints.Keys.Where(id => id.Value < 0 && !IsCoverId(id) && !standing.Contains(id)).ToArray())
        {
            Pathfinder.RemoveFootprint(id);
        }

        foreach ((EntityId id, NavFootprint wall) in walls)
        {
            Pathfinder.SetFootprint(id, wall);
        }
    }

    private HashSet<int> CellsUnderUnits()
    {
        HashSet<int> cells = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !IsHarnessed(unit))
            {
                cells.UnionWith(RoadGround.CellsUnder(BuildGrid, new NavFootprint(unit.Position, new Vector2(2f * unit.Radius))));
            }
        }

        return cells;
    }

    /// <summary>A building on <paramref name="ground"/> takes the place of the roads and plans there, but not of those that lead through its middle. Rail-bed kept it from being placed.</summary>
    private void BuildOverRoads(NavFootprint ground)
    {
        if (_roads is not RoadNetwork roads)
        {
            return;
        }

        List<int> cells = [.. ground.Parts().SelectMany(part => RoadGround.CellsUnder(BuildGrid, part))];
        foreach (int cell in cells)
        {
            roads.Set(cell, default);
            _brokenBeams.Remove(cell);
        }

        // Plans in the fog stay, or their loss would tell that somebody built there: a Worker finds out.
        foreach (SideId side in _sides.Where(side => roads.PlansOf(side).Count > 0))
        {
            CancelPlans(roads, side, cells.FindAll(cell => Fog.IsVisible(side, roads.CenterOf(cell))));
        }
    }

    /// <summary>True when Rail-bed lies on any part of the footprint.</summary>
    private bool OverlapsRailBed(Vector3 center, float halfX, float halfZ)
    {
        if (_roads is not { Count: > 0 } roads)
        {
            return false;
        }

        foreach (int cell in RoadGround.CellsUnder(BuildGrid, new NavFootprint(center, new Vector2(2f * halfX, 2f * halfZ))))
        {
            if (roads.At(cell).Kind == RoadKind.RailBed)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a road lies on any part of <paramref name="ground"/>.</summary>
    private bool HasRoadOn(NavFootprint ground) =>
        _roads is { Count: > 0 } roads && RoadGround.CellsUnder(BuildGrid, ground).Any(cell => roads.At(cell).Kind != RoadKind.None);

    /// <summary>
    /// True when Rail-bed on <paramref name="cells"/> would shut a building or a Deposit off from the rest, as far as <paramref name="side"/>
    /// knows. The Rail-bed that lies there and that it has planned counts too.
    /// </summary>
    private bool ShutsSomethingIn(RoadNetwork roads, SideId side, IEnumerable<int> cells)
    {
        HashSet<int> rails = [.. cells];
        foreach ((int cell, RoadPlan plan) in roads.PlansOf(side))
        {
            if (plan.Becomes.IsBarrier)
            {
                rails.Add(cell);
            }
        }

        List<NavFootprint> known = [.. KnownSolids(side)];
        List<NavFootprint> before = [.. known];
        for (int cell = 0; cell < roads.Codes.Length; cell++)
        {
            if (new RoadCell(KnownRoads(roads, side)[cell]).IsBarrier)
            {
                before.Add(CellGround(roads, cell));
            }
        }

        return new Economy.WalkingGround(GroundCorners, before).ShutsIn([.. rails.Order().Select(cell => CellGround(roads, cell))], known);
    }

    private NavFootprint CellGround(RoadNetwork roads, int cell) => new(roads.CenterOf(cell), new Vector2(BuildGrid.CellSize));

    private void WalkRoads(IStateWalker walker) => _roads?.Walk(walker);
}
