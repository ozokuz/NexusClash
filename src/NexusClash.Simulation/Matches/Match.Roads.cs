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

    /// <summary>
    /// True when Units of <paramref name="side"/> can't carry Goods from <paramref name="from"/> to <paramref name="to"/> because no road
    /// joins the two buildings, and its Faction carries on roads only (<see cref="FactionRoadsRecord.CarriesOnRoadsOnly"/>).
    /// </summary>
    public bool LacksRoad(SideId side, EntityId from, EntityId to) =>
        _roads is RoadNetwork roads && side != SideId.Neutral && FactionOf(side).Roads is { CarriesOnRoadsOnly: true }
        && _buildingsById.TryGetValue(from, out BuildingState? source) && _buildingsById.TryGetValue(to, out BuildingState? target)
        && !roads.Joins(source.NavFootprint, target.NavFootprint);

    /// <summary>How fast <paramref name="unit"/> goes where it stands, in metres a second: its own speed, as the road under it or the lack of one changes it.</summary>
    internal float PaceOf(UnitState unit) => _roads == null ? unit.Speed : unit.Speed * GroundSpeed(unit.Side, _roads.At(unit.Position));

    private float GroundSpeed(SideId side, RoadCell road) =>
        road.IsForFeet ? _roads!.Rules.Of(road.IsCrossing ? RoadKind.Dirt : road.Kind).FootSpeed : OffRoadSpeedOf(side);

    private float OffRoadSpeedOf(SideId side) => side == SideId.Neutral ? 1f : _offRoadSpeeds[(int)side];

    private RoadNetwork? CreateRoads() => Mode.Roads is RoadsRecord rules
        ? new RoadNetwork(BuildGrid, Map?.Terrain, rules, _sides.Count, Settings.FogOfWar ? _sides.Count : 0)
        : null;

    /// <summary>The way <paramref name="unit"/> walks: over roads where that is quicker.</summary>
    internal Vector3[] FindPath(UnitState unit, Vector3 from, Vector3 to)
    {
        Vector3[] direct = FindPath(from, to);
        if (_roads is not { Count: > 0 } roads || direct.Length == 0)
        {
            return direct;
        }

        float offRoad = OffRoadSpeedOf(unit.Side);
        Vector3 end = direct[^1];
        float time = WalkTime(unit.Side, from, direct);
        IReadOnlyList<int> over = roads.WalkOver(from, end, time, offRoad);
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
        else if (!TryAddLeg(way, from, OnRoad(over[0])))
        {
            return direct;
        }

        for (int i = 1; i < over.Count - 1; i++)
        {
            if (over[i] - over[i - 1] != over[i + 1] - over[i])
            {
                way.Add(OnRoad(over[i]));
            }
        }

        way.Add(OnRoad(over[^1]));
        return TryAddLeg(way, way[^1], end) && WalkTime(unit.Side, from, way) < time ? [.. way] : direct;
    }

    private Vector3 OnRoad(int cell)
    {
        Vector3 center = _roads!.CenterOf(cell);
        return center with { Y = GroundHeightAt(center) };
    }

    /// <summary>Goes on from the end of <paramref name="way"/> across open ground; false when that leads nowhere.</summary>
    private bool TryAddLeg(List<Vector3> way, Vector3 from, Vector3 to)
    {
        NavPath leg = Pathfinder.FindPath(from, to);
        if (!leg.IsComplete)
        {
            return false;
        }

        way.AddRange(way.Count == 0 ? leg.Corners : leg.Corners.Skip(1));
        return true;
    }

    /// <summary>How long a Unit of <paramref name="side"/> takes along <paramref name="way"/>, in metres at full speed on open ground. Looks at the ground once a metre.</summary>
    private float WalkTime(SideId side, Vector3 from, IReadOnlyList<Vector3> way)
    {
        float time = 0f;
        foreach (Vector3 to in way)
        {
            Vector2 step = new(to.X - from.X, to.Z - from.Z);
            float length = SimMath.Length(step);
            int parts = SimMath.Max(1, (int)SimMath.Ceiling(length));
            for (int i = 0; i < parts; i++)
            {
                time += length / parts / GroundSpeed(side, _roads!.At(Vector3.Lerp(from, to, (i + 0.5f) / parts)));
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

        if (Fog.Enabled)
        {
            // One Team a tick: what somebody saw of a road isn't out of date after a few of them.
            roads.Look(Fog.Teams[(int)(_tick % Fog.Teams.Count)]);
        }

        int batch = SimMath.Max(1, (int)SimMath.Round(roads.Rules.RailBatchSeconds * TickRate.TicksPerSecond));
        if (roads.AreWallsBehind && _tick % batch == 0 && roads.RaiseWalls(CellsUnderUnits()))
        {
            PushRailWalls(roads);
        }
    }

    private void PushRailWalls(RoadNetwork roads)
    {
        List<KeyValuePair<EntityId, NavFootprint>> walls = roads.WallFootprints(GroundHeightAt);
        HashSet<EntityId> standing = [.. walls.Select(wall => wall.Key)];
        foreach (EntityId id in Pathfinder.Footprints.Keys.Where(id => id.Value < 0 && !standing.Contains(id)).ToArray())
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

    /// <summary>A building on <paramref name="ground"/> takes the place of the roads and plans there. Rail-bed kept it from being placed.</summary>
    private void BuildOverRoads(NavFootprint ground)
    {
        if (_roads is not RoadNetwork roads)
        {
            return;
        }

        foreach (int cell in RoadGround.CellsUnder(BuildGrid, ground))
        {
            roads.Set(cell, default);
            foreach (SideId side in _sides)
            {
                CancelPlans(side, [cell]);
            }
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
    private bool ShutsSomethingIn(SideId side, IEnumerable<int> cells)
    {
        HashSet<int> rails = [.. cells];
        foreach ((int cell, RoadPlan plan) in _roads!.PlansOf(side))
        {
            if (plan.Becomes.IsBarrier)
            {
                rails.Add(cell);
            }
        }

        List<NavFootprint> known = [.. KnownSolids(side)];
        List<NavFootprint> before = [.. known];
        for (int cell = 0; cell < _roads.Codes.Length; cell++)
        {
            if (_roads.At(cell).IsBarrier)
            {
                before.Add(CellGround(cell));
            }
        }

        return new Economy.WalkingGround(GroundCorners, before).ShutsIn([.. rails.Order().Select(CellGround)], known);
    }

    private NavFootprint CellGround(int cell) => new(_roads!.CenterOf(cell), new Vector2(BuildGrid.CellSize));

    private void WalkRoads(IStateWalker walker) => _roads?.Walk(walker);
}
