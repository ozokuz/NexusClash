using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// How people at work live with ground that closes (Match.TimedGround.cs). They leave it in time by themselves, wait on the nearest open ground, and go back to what they did once there is time for the way
/// there and back. Whoever was sent somewhere by an Order, or stands somewhere without work and can fight, stays: that is the player's bet.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often somebody looks at the clock of the ground, in ticks.</summary>
    private const int GroundLookTicks = 15;

    /// <summary>How much longer a way is than the straight line or the empty ground says, as buildings and Deposits are in it.</summary>
    private const float WayRoundShare = 1.3f;

    /// <summary>True for somebody who leaves ground before it closes.</summary>
    internal bool MindsGround(UnitState unit) =>
        unit is { Hero: null, Refuge: null, NeedTrip: null, Neutral: null } && unit.Side != SideId.Neutral && unit.Inside.IsNone && (unit.Gathering != null || unit.Builder != null || !ServedBy(unit).IsNone)
        && !IsHarnessed(unit) && !IsOnWayToBed(unit) && !IsAwayForItself(unit) && !IsSent(JobOf(unit));

    /// <summary>Now and then, whether <paramref name="unit"/> has to go ashore, or may go back to work.</summary>
    private void LookAtGround(UnitState unit)
    {
        if (!HasTimedGround || (_tick + unit.Id.Value) % GroundLookTicks != 0)
        {
            return;
        }

        if (unit.Ashore is AshoreState ashore)
        {
            WaitAshore(unit, ashore.Work);
        }
        else if (MindsGround(unit) && (MustLeaveGround(unit) || (unit.Mover.IsMoving && Map!.Terrain.MarkAt(unit.Mover.Destination) != 0 && !HasTimeAt(unit, unit.Mover.Destination))))
        {
            GoAshore(unit, RememberWork(unit));
        }
    }

    /// <summary><paramref name="unit"/> puts down what it does, for <paramref name="work"/> to give it back, and goes to ground that stays open.</summary>
    private void GoAshore(UnitState unit, InterruptedWork work)
    {
        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        unit.Ashore = new AshoreState(work);
        WalkAshore(unit);
    }

    private void WalkAshore(UnitState unit)
    {
        if (WayAshore(unit) is Vector3 place && FindPath(unit.Position, place, ClosedTo(unit)) is { Length: > 0 } path)
        {
            WalkPlanned(unit, place, path);
        }
    }

    /// <summary>Where <paramref name="unit"/> goes before the ground under it closes, or before what fills it comes; null when that never does, or is closed.</summary>
    internal Vector3? WayAshore(UnitState unit) => MarkThatCloses(unit) is int mark ? ShorePlaceFor(unit, GroundAhead.ClosedOnceClosed(mark)) : null;

    private int? MarkThatCloses(UnitState unit) => HasTimedGround && Map!.Terrain.MarkAt(unit.Position) is not 0 and int mark && GroundAhead.ClosesIn(mark) is not GroundForecast.Never and int ticks && (ticks > 0 || IsAheadOfFlow(unit.Position)) ? mark : null;

    private void WaitAshore(UnitState unit, InterruptedWork work)
    {
        if (MustLeaveGround(unit))
        {
            if (!unit.Mover.IsMoving)
            {
                WalkAshore(unit);
            }
        }
        else if (work.Orders.Count == 0 && work.Served.IsNone)
        {
            unit.Ashore = null;
        }
        else if (CanGoBackTo(unit, work))
        {
            unit.Ashore = null;
            TakeUp(unit, work);
        }
    }

    /// <summary>True once <paramref name="unit"/> has only the time left that the way to open ground takes, with some to spare.</summary>
    internal bool MustLeaveGround(UnitState unit) => MarkThatCloses(unit) is int mark && GroundAhead is var ahead
        && TickRate.SecondsOf(ahead.ClosesIn(mark)) <= SecondsToWalk(unit, ShoreWhile(ahead.ClosedOnceClosed(mark)).MetresFrom(unit.Position) * WayRoundShare) + Environment.TimedGround!.SpareSeconds;

    /// <summary>True when <paramref name="unit"/> can go to <paramref name="place"/>, do something there and be back on open ground in time. To a place that never closes it goes unless the way there may close under it.</summary>
    private bool HasTimeAt(UnitState unit, Vector3 place)
    {
        int spare = 2 * Environment.TimedGround!.SpareSeconds;
        GroundForecast ahead = GroundAhead;
        int mark = Map!.Terrain.MarkAt(place);
        if (mark == 0)
        {
            for (int other = 1; other <= MapTerrain.MostMarks; other++)
            {
                if (ahead.ClosesIn(other) is not (0 or GroundForecast.Never) and int soon && TickRate.SecondsOf(soon) < spare)
                {
                    return false;
                }
            }

            return true;
        }

        int left = ahead.ClosesIn(mark);
        float way = UnitMover.FlatDistance(unit.Position, place) + (left is 0 or GroundForecast.Never ? 0f : ShoreWhile(ahead.ClosedOnceClosed(mark)).MetresFrom(place));
        return left == GroundForecast.Never || (left > 0 && TickRate.SecondsOf(left) >= SecondsToWalk(unit, way * WayRoundShare) + spare);
    }

    private bool CanGoBackTo(UnitState unit, InterruptedWork work)
    {
        if (work.Orders.Count == 0)
        {
            return HasTimeAt(unit, PlaceOf(work.Served) ?? unit.Position);
        }

        QueuedOrder next = work.Orders[0];
        return HasTimeAt(unit, PlaceOf(next.Target) ?? next.Point)
            && (next.Kind != UnitOrderKind.AssignWorker || !_buildingsById.TryGetValue(next.Target, out BuildingState? station) || !WaitsForGround(unit, station));
    }

    /// <summary>
    /// True when the clock of the ground leaves <paramref name="unit"/> time for <paramref name="order"/>: to get there, do something and be back, and to cross what closes on the way. A Bot gives no other Orders
    /// (ADR 0053); a player may.
    /// </summary>
    internal bool HasTimeFor(UnitState unit, MatchOrder order)
    {
        if (!HasTimedGround)
        {
            return true;
        }

        if (MustLeaveGround(unit))
        {
            return false;
        }

        bool isWalk = order.Kind is MatchOrderKind.Move or MatchOrderKind.AttackMove;
        Vector3? place = isWalk ? order.Point : PlaceOf(order.Target) ?? (_unitsById.TryGetValue(order.Target, out UnitState? other) ? other.Position : null);
        return place is not Vector3 to || (!isWalk && Map!.Terrain.MarkAt(to) == 0 && !WaitsAt(unit, order)) || HasTimeAt(unit, to);
    }

    private bool WaitsAt(UnitState unit, MatchOrder order) =>
        unit.Ashore != null && order.Kind == MatchOrderKind.AssignWorker && _buildingsById.TryGetValue(order.Target, out BuildingState? station) && WaitsForGround(unit, station);

    private Vector3? PlaceOf(EntityId id) => _buildingsById.TryGetValue(id, out BuildingState? building) ? building.Position
        : _deposits.TryGet(id, out DepositState? deposit) ? deposit.Position
        : _fleet?.Find(id)?.Position;

    /// <summary>True when Deposits that <paramref name="worker"/> could go to from <paramref name="station"/> lie only where there is no time for it now.</summary>
    private bool WaitsForGround(UnitState worker, BuildingState station)
    {
        if (!HasTimedGround)
        {
            return false;
        }

        BuildingRecord record = Definitions.GetBuilding(station.Definition);
        bool waits = false;
        foreach (DepositState deposit in _deposits.Near(station.Position, Definitions.Rules.StationReachOf(record, Environment)))
        {
            if (!deposit.IsLeftAlone && IsInStationReach(station.Position, deposit) && record.GathersAt(deposit.Good) && IsGatherableBy(worker.Side, deposit))
            {
                if (HasTimeAt(worker, deposit.Position))
                {
                    return false;
                }

                waits = true;
            }
        }

        return waits;
    }

    /// <summary>Has <paramref name="worker"/> wait for the ground round <paramref name="station"/> when only that keeps it from working there; false when something else does.</summary>
    private bool TryWaitForGround(UnitState worker, BuildingState station)
    {
        if (!WaitsForGround(worker, station))
        {
            return false;
        }

        List<QueuedOrder> orders = [new QueuedOrder(UnitOrderKind.AssignWorker, worker.Position, station.Id, Definitions.Rules.MoveStoppingDistance), .. worker.Queue.Entries];
        GoAshore(worker, new InterruptedWork(orders));
        return true;
    }
}
