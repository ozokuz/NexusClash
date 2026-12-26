using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Races: Units are sent to a place on the Map where there is something to be had, and wait there in the order they came. Of those that come
/// in one tick the first Seat's goes first, then the lower entity id. What happens at the front of the queue is up to whatever the
/// place is; it takes a Unit out with <see cref="LeaveRace"/> and everyone with <see cref="EndRace"/>. Another kind of place only has to be added to <see cref="RacePlaceOf"/>.
/// A match that never had a race walks none of this.
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Unit in a race: those that are there in the order they came, then those on their way by Seat and entity id.</summary>
    private readonly List<RaceEntry> _racers = new();

    /// <summary>The ground of <paramref name="place"/> while Units can be sent there; null for anything else.</summary>
    public RacePlace? RacePlaceOf(EntityId place) => TraderPlaceOf(place);

    /// <summary>What Unit <paramref name="unit"/> is racing for; null when nothing.</summary>
    public RaceEntry? RaceOf(EntityId unit)
    {
        int index = _racers.FindIndex(entry => entry.Unit == unit);
        return index < 0 ? null : _racers[index];
    }

    /// <summary>How many <paramref name="side"/> has sent to <paramref name="place"/>, there already or on their way, each counted as what it is worth.</summary>
    public int SentTo(EntityId place, SideId side) =>
        _racers.Where(entry => entry.Place == place && _unitsById.TryGetValue(entry.Unit, out UnitState? unit) && unit.IsAlive && unit.Side == side).Sum(entry => RaceWeightOf(_unitsById[entry.Unit]));

    /// <summary>As how many Workers <paramref name="unit"/> counts in a race; 0 for one that can't take part.</summary>
    private int RaceWeightOf(UnitState unit) => unit.Hero != null ? HeroRules?.RaceWeight ?? 0 : Definitions.GetUnit(unit.Definition).CanRace ? 1 : 0;

    private OrderOutcome SubmitJoinRace(SideId issuer, MatchOrder order, OrderTag tag)
    {
        UnitTally tally = new(tag, order.Kind);
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        RacePlace? place = RacePlaceOf(order.Target);
        if (rejection == OrderRejection.None && (place == null || (_trader?.Id == order.Target && TraderKnownTo(issuer) == null)))
        {
            rejection = OrderRejection.InvalidTarget;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        foreach (UnitState unit in units)
        {
            tally.Add(JoinRace(unit, order.Target, place!.Value));
        }

        return tally.Outcome();
    }

    private OrderRejection JoinRace(UnitState unit, EntityId target, RacePlace place)
    {
        if (RaceWeightOf(unit) == 0)
        {
            return OrderRejection.CannotRace;
        }

        // One that is sent again keeps its turn.
        if (RaceOf(unit.Id)?.Place == target)
        {
            return OrderRejection.None;
        }

        if (!TryFindInteractionPoint(unit, place.Ground.Center, place.Ground.Size, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.DestinationUnreachable;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        _racers.Add(new RaceEntry(unit.Id, target, RaceEntry.UnderWay));
        SortRacers();
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    private bool IsRacing(EntityId unit) => _racers.Count > 0 && RaceOf(unit) != null;

    private void LeaveRace(EntityId unit)
    {
        if (_racers.Count > 0)
        {
            _racers.RemoveAll(entry => entry.Unit == unit);
        }
    }

    /// <summary>Everyone sent to <paramref name="place"/> stops: there is nothing more to be had.</summary>
    private void EndRace(EntityId place)
    {
        foreach (RaceEntry entry in _racers.Where(entry => entry.Place == place).ToArray())
        {
            LeaveRace(entry.Unit);
            if (_unitsById.TryGetValue(entry.Unit, out UnitState? unit) && unit.IsAlive)
            {
                unit.Mover.Stop(this);
            }
        }
    }

    /// <summary>The live Unit whose turn it is at <paramref name="place"/>; null while nobody is there.</summary>
    private UnitState? NextInLineAt(EntityId place)
    {
        _racers.RemoveAll(entry => !_unitsById.TryGetValue(entry.Unit, out UnitState? unit) || !unit.IsAlive);
        int index = _racers.FindIndex(entry => entry.Place == place && entry.HasArrived);
        return index < 0 ? null : _unitsById[_racers[index].Unit];
    }

    /// <summary>One tick of a Unit in a race: it walks on and takes its place in the queue once it is near enough.</summary>
    private void TickRace(UnitState unit)
    {
        if (_racers.Count == 0 || RaceOf(unit.Id) is not RaceEntry entry)
        {
            return;
        }

        if (RacePlaceOf(entry.Place) is not RacePlace place)
        {
            LeaveRace(unit.Id);
            unit.Mover.Stop(this);
            return;
        }

        if (entry.HasArrived)
        {
            return;
        }

        if (IsWithinReach(unit, ClosestEdgePoint(place.Ground.Center, place.Ground.Size, unit.Position), place.Reach))
        {
            // It goes on to the edge, so that whoever comes next has room behind it.
            _racers[_racers.IndexOf(entry)] = entry with { ArrivedAt = _tick };
            SortRacers();
            return;
        }

        if (unit.Mover.IsMoving || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (TryFindInteractionPoint(unit, place.Ground.Center, place.Ground.Size, InteractionReachOf(unit), out Vector3 point, out Vector3[]? path))
        {
            WalkPlanned(unit, point, path);
        }
        else
        {
            LeaveRace(unit.Id);
        }
    }

    private void SortRacers() => _racers.Sort((a, b) =>
    {
        int byTime = a.ArrivedAt.CompareTo(b.ArrivedAt);
        int bySeat = byTime != 0 ? byTime : SideNumberOf(a.Unit).CompareTo(SideNumberOf(b.Unit));
        return bySeat != 0 ? bySeat : a.Unit.CompareTo(b.Unit);
    });

    private int SideNumberOf(EntityId unit) => _unitsById.TryGetValue(unit, out UnitState? state) ? (int)state.Side : int.MaxValue;

    private void WalkRaces(IStateWalker walker) => WalkList<RaceEntry>(walker, _racers, entry => RaceEntry.Walk(walker, entry));
}
