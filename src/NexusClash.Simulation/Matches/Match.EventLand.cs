using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Map events of open country do to the ground: they fell buildings, eat roads, wash things away, spoil fields and leave Deposits. The owner loses it to nobody, and no HQ is ever touched.</summary>
public sealed partial class Match
{
    /// <summary>How far from the wanted place a new Deposit may be, in cells.</summary>
    private const int DepositSearchCells = 14;

    void IEventHost.StrikeBuildings(Vector3 at, float radius, int damage)
    {
        foreach (BuildingState building in _buildings.Where(building => IsInItsWay(building) && DistanceToEdge(building, at) <= radius).ToArray())
        {
            DealDamage(building.Id, damage, EntityId.None);
        }
    }

    /// <summary>True for what an event may damage.</summary>
    private bool IsInItsWay(BuildingState building) => building.IsAlive && building.Side != SideId.Neutral && !IsHq(building);

    bool IEventHost.PutDeposit(DefinitionId good, Vector3 near, int yield)
    {
        Vector2 half = Settings.ClusterDepositFootprint * 0.5f;
        IEnumerable<(int X, int Z)> around = Enumerable.Range(-DepositSearchCells, (2 * DepositSearchCells) + 1).SelectMany(x => Enumerable.Range(-DepositSearchCells, (2 * DepositSearchCells) + 1).Select(z => (x, z)));
        Lazy<WalkingGround> ground = new(() => new WalkingGround(GroundCorners, AllSolids()));
        NavFootprint[] hqs = [.. _buildings.Where(building => building.IsAlive && IsHq(building)).Select(building => building.NavFootprint)];
        foreach ((int x, int z) in around.OrderBy(cell => (cell.X * cell.X) + (cell.Z * cell.Z)).ThenBy(cell => cell.X).ThenBy(cell => cell.Z))
        {
            Vector3 spot = BuildGrid.SnapFootprint(near + new Vector3(x * BuildGrid.CellSize, 0f, z * BuildGrid.CellSize), Settings.ClusterDepositFootprint);
            if (IsFreeForDeposit(spot, half) && ground.Value.KeepsWaysOpen(new NavFootprint(spot, Settings.ClusterDepositFootprint), hqs))
            {
                CreateDeposit(good, spot with { Y = GroundHeightAt(spot) }, yield > 0 ? yield : DepositYieldOf(good));
                return true;
            }
        }

        return false;
    }

    private bool IsFreeForDeposit(Vector3 spot, Vector2 half)
    {
        Vector2 size = 2f * half;
        return ((IEventHost)this).IsOnMap(spot) && !OverlapsBuilding(spot, half.X, half.Y, _ => true) && !DepositsTouching(spot, half.X, half.Y).Any(deposit => Overlaps(FootprintOf(deposit), spot, half.X, half.Y))
            && !HasRoadOn(new NavFootprint(spot, size)) && !_eventGrounds.Exists(ground => ground.Overlaps(spot, half.X, half.Y))
            && !_glades.Exists(glade => glade.Screen.CellAt(spot) >= 0)
            && TrySampleNavMesh(spot, BuildGrid.CellSize, out Vector3 open) && SimMath.Abs(open.Y - GroundHeightAt(spot)) < 1f
            && !_units.Exists(unit => unit.IsAlive && SimMath.Abs(unit.Position.X - spot.X) < half.X + unit.Radius && SimMath.Abs(unit.Position.Z - spot.Z) < half.Y + unit.Radius);
    }

    int IEventHost.RefillDeposits(DefinitionId good, Vector3 at, float radius, int perMille)
    {
        int count = 0;
        foreach (DepositState deposit in _deposits.Near(at, radius))
        {
            if (deposit.PlaceGood != good || UnitMover.FlatDistance(deposit.Position, at) > radius || (deposit.IsDepleted && !IsPlaceFree(FootprintOf(deposit))))
            {
                continue;
            }

            bool wasGone = deposit.IsDepleted;
            if (wasGone && !HasDepositTurn)
            {
                // It comes back by itself instead, in one of the next ticks; one that never does stays gone.
                deposit.HurryReturn();
                count++;
                continue;
            }

            deposit.Refill(deposit.MaxYield * perMille / 1000);
            if (wasGone)
            {
                EnterNavmesh(deposit);
            }

            count++;
        }

        return count;
    }

    IReadOnlyList<Vector3> IEventHost.BusiestRoad(int cells)
    {
        if (_fleet is not CartFleet fleet)
        {
            return [];
        }

        // Every way that Carts take now, and those of the lines whose Carts stand in a yard.
        SortedDictionary<int, int> busy = [];
        foreach (CartState cart in fleet.Carts)
        {
            foreach (int cell in cart.Route)
            {
                busy[cell] = busy.GetValueOrDefault(cell) + 1;
            }
        }

        foreach (CartLine line in fleet.Lines)
        {
            foreach (int cell in CartWay(fleet, ClosedTo(line.Side), line.From, line.To) ?? [])
            {
                busy[cell] = busy.GetValueOrDefault(cell) + 1;
            }
        }

        int[] open = [.. busy.Keys.Where(cell => fleet.Roads.At(cell).Kind != RoadKind.None)];
        if (open.Length == 0)
        {
            return [];
        }

        // From the busiest cell on at both ends, always over the busier of the next cells.
        List<int> piece = [open.MaxBy(cell => busy[cell])];
        bool grew = true;
        while (grew && piece.Count < cells)
        {
            grew = false;
            foreach (bool isFront in new[] { false, true })
            {
                int next = piece.Count < cells ? NextBusy(fleet.Roads, busy, piece, piece[isFront ? 0 : ^1]) : -1;
                if (next >= 0)
                {
                    piece.Insert(isFront ? 0 : piece.Count, next);
                    grew = true;
                }
            }
        }

        return [.. piece.Select(cell => ((IEventHost)this).OnGround(fleet.Roads.CenterOf(cell)))];
    }

    private static int NextBusy(RoadNetwork roads, SortedDictionary<int, int> busy, List<int> piece, int at)
    {
        int next = -1;
        foreach (RoadSides side in RoadLinks.Sides)
        {
            int beside = (roads.LinksOf(at) & side) != 0 ? roads.NextTo(at, side) : -1;
            next = beside >= 0 && busy.ContainsKey(beside) && !piece.Contains(beside) && (next < 0 || busy[beside] > busy[next]) ? beside : next;
        }

        return next;
    }

    int IEventHost.EatRoad(IReadOnlyList<Vector3> cells)
    {
        if (_roads is not RoadNetwork roads)
        {
            return 0;
        }

        int eaten = 0;
        foreach (CartState cart in new List<CartState>(_fleet?.Carts ?? []))
        {
            if (cart.Place == CartPlace.Road && cells.Any(cell => UnitMover.FlatDistance(cell, cart.Position) <= BuildGrid.CellSize))
            {
                // What it swallows is gone, not spilled.
                SwallowCart(_fleet!, cart, GoodsFlow.TakenByEvent);
                eaten++;
            }
        }

        TearUp(roads, [.. cells.Select(cell => BuildGrid.TryCellAt(cell, out int x, out int z) ? roads.IndexOf(x, z) : -1).Where(cell => cell >= 0)]);
        return eaten;
    }

    private void TearUp(RoadNetwork roads, IReadOnlyList<int> cells)
    {
        foreach (int cell in cells)
        {
            if (roads.At(cell).Kind != RoadKind.None)
            {
                roads.Set(cell, default);
                _brokenBeams.Remove(cell);
            }
        }
    }

    void IEventHost.Flood(IReadOnlyList<Vector3> points, float radius, int damage, int seconds)
    {
        bool IsWet(Vector3 place) => points.Any(point => UnitMover.FlatDistance(place, point) <= radius);
        foreach (GroundPile pile in _piles)
        {
            if (IsWet(pile.Position))
            {
                _stores?.Note(GoodsFlow.WashedAway, [new GoodAmount(pile.Good, pile.Amount)]);
                pile.Take(pile.Amount);
            }
        }

        if (_roads is RoadNetwork roads)
        {
            TearUp(roads, [.. points.SelectMany(point => RoadGround.CellsUnder(BuildGrid, new NavFootprint(point, new Vector2(2f * radius)))).Distinct().Where(cell => IsWet(roads.CenterOf(cell)))]);
        }

        foreach (BuildingState building in _buildings.Where(building => IsInItsWay(building) && points.Any(point => DistanceToEdge(building, point) <= radius)).ToArray())
        {
            if (IsField(building))
            {
                ((IEventHost)this).SpoilField(building.Id, seconds);
            }

            if (SimMath.Min(damage, building.Hp - 1) is > 0 and int dealt)
            {
                DealDamage(building.Id, dealt, EntityId.None);
            }
        }
    }

    void IEventHost.SpoilField(EntityId building, int seconds) => _long!.Spoil(building, _tick + TicksOf(seconds));

    private bool IsField(BuildingState building) => building.IsAlive && !building.IsUnderConstruction && Definitions.GetBuilding(building.Definition).Field != null;

    IReadOnlyList<(EntityId Building, SideId Side, Vector3 Place)> IEventHost.FieldsThatGrow =>
        [.. _buildings.Where(building => IsField(building) && !IsHeldUp(building)).OrderBy(building => building.Id.Value).Select(building => (building.Id, building.Side, building.Position))];

    IReadOnlyList<(EntityId Deposit, Vector3 Place)> IEventHost.DepositsOf(DefinitionId good) => [.. _deposits.Where(deposit => deposit.PlaceGood == good && !deposit.IsDepleted).Select(deposit => (deposit.Id, deposit.Position))];

    void IEventHost.StripDeposit(EntityId deposit)
    {
        if (_deposits.TryGet(deposit, out DepositState? stripped))
        {
            Extract(stripped, stripped.RemainingYield);
        }
    }

    void IEventHost.SlowPeople(IReadOnlyList<Vector3> way, float radius, float factor, float seconds)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Side != SideId.Neutral && unit.Inside.IsNone && !unit.Forced.IsFlight && IsNearWay(way, unit.Position, radius))
            {
                unit.Conditions.Give(new UnitCondition(UnitConditionKind.MoveSpeed, seconds, factor), unit.Side);
            }
        }
    }

    private static bool IsNearWay(IReadOnlyList<Vector3> way, Vector3 place, float radius)
    {
        for (int i = 0; i + 1 < way.Count; i++)
        {
            Vector2 from = new(way[i].X, way[i].Z);
            Vector2 leg = new Vector2(way[i + 1].X, way[i + 1].Z) - from;
            Vector2 at = new Vector2(place.X, place.Z) - from;
            float along = SimMath.Clamp(Vector2.Dot(at, leg) / SimMath.Max(0.01f, SimMath.LengthSquared(leg)), 0f, 1f);
            if (SimMath.LengthSquared(at - (leg * along)) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    bool IEventHost.IsOnMap(Vector3 point)
    {
        Vector2 half = (Map?.Size ?? Settings.MapSize) * 0.5f;
        return SimMath.Abs(point.X) < half.X - 1f && SimMath.Abs(point.Z) < half.Y - 1f;
    }

    Vector3 IEventHost.OnGround(Vector3 point) => point with { Y = GroundHeightAt(point) };
}
