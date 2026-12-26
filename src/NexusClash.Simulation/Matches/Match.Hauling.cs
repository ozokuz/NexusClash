using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Haulers: each HQ and Depot takes the idle Workers nearest to it, up to the number its Side set, and they carry Goods in its circle by
/// themselves (<see cref="LocalStores.NextJob"/>), with the same trips as a Carry Order. Hauling is no Order: any Order takes a hauler away
/// at once, and when it is done with that and idle in a circle that lacks haulers it is taken again.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Every so often, each HQ and Depot of <paramref name="side"/> in its own tick, takes the haulers it lacks and gives those that wait a job.
    /// One that comes back from a trip takes the next at once (<see cref="CarryOn"/>).
    /// </summary>
    private void TickHaulers(SideId side)
    {
        if (_stores is not LocalStores stores)
        {
            return;
        }

        ISimulationProfiler? profiler = _profiler;
        profiler?.BeginSection(SimulationProfileSection.Hauling);
        int ticks = SimMath.Max(1, (int)(Mode.Stores!.HaulerLookSeconds * TickRate.TicksPerSecond));
        foreach (LocalStores.Circle circle in stores.Circles)
        {
            EntityId depot = circle.Depot.Building;
            if (circle.Depot.Side != side || (_tick + depot.Value) % ticks != 0 || !IsOpenForGoods(depot))
            {
                continue;
            }

            List<EntityId> haulers = stores.HaulersOf(depot);
            TakeHaulers(circle.Depot, haulers);
            foreach (EntityId id in haulers)
            {
                UnitState hauler = _unitsById[id];
                if (stores.HaulOf(id) == null && IsUnitIdle(id) && FindHaulerTrip(hauler, depot) is Haul trip)
                {
                    hauler.Weapon?.ClearOrder();
                    SetOff(hauler.Gathering!, trip);
                    hauler.Mover.Stop(this);
                    hauler.RepathCooldown = 0f;
                }
            }
        }

        profiler?.EndSection(SimulationProfileSection.Hauling);
    }

    /// <summary>Adds the idle Workers nearest to <paramref name="depot"/> in its circle to its <paramref name="haulers"/> until it has as many as its Side wants.</summary>
    private void TakeHaulers(BuildingStores depot, List<EntityId> haulers)
    {
        if (haulers.Count >= depot.Haulers || IsBellOn(depot.Side))
        {
            return;
        }

        float reach = Mode.Stores!.DepotReach;
        List<(float Distance, UnitState Unit)> idle = [];
        foreach (UnitState unit in _units)
        {
            if (unit.Side == depot.Side && unit is { Gathering: not null, Hero: null, Muster: null, CanWork: true, TicksToRest: 0, Hurt: null } && !IsAboutToCharge(unit) && _stores!.DepotOfHauler(unit.Id).IsNone && IsUnitIdle(unit.Id))
            {
                float distance = Movement.UnitMover.FlatDistance(unit.Position, depot.Position);
                if (distance <= reach)
                {
                    idle.Add((distance, unit));
                }
            }
        }

        idle.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Unit.Id.CompareTo(b.Unit.Id));
        BuildingState place = _buildingsById[depot.Building];
        foreach ((_, UnitState unit) in idle)
        {
            if (haulers.Count >= depot.Haulers)
            {
                return;
            }

            if (TryPlanWalkTo(unit, place, out _, out _))
            {
                _stores!.SetHauler(unit.Id, depot.Building);
                haulers.Add(unit.Id);
            }
        }
    }

    /// <summary>The next trip of a hauler of <paramref name="depot"/>, not reserved yet; null when there is none. What it still holds goes first, to its Depot or wherever there is room.</summary>
    private Haul? FindHaulerTrip(UnitState hauler, EntityId depot)
    {
        if (hauler.Gathering!.HasCargo)
        {
            return FindTrip(hauler, new CarryAsk(EntityId.None, depot, null));
        }

        if (!IsOpenForGoods(depot))
        {
            return null;
        }

        ISimulationProfiler? profiler = _profiler;
        profiler?.BeginSection(SimulationProfileSection.Hauling);
        LocalStores.Circle circle = _stores!.Circles.Find(each => each.Depot.Building == depot)!;
        List<GroundPile> crates = CratesIn(circle);
        Haul? trip = _stores.NextJob(hauler.Id, circle, crates, Mode.Stores!, FrontNeedsOf(circle.Depot), CartLines, MendsWith, _tick, IsOpenForGoods, (from, to) => LacksRoad(hauler.Side, from, to), good => KeptAtHub(circle.Depot, good), good => LivesBy(hauler.Side, good));
        if (trip is { IsFromGround: true } fetch && !TryPlanWalkTo(hauler, crates.Find(crate => crate.Id == fetch.From)!, out _, out _))
        {
            // One failed search a look is enough: the next look passes over this crate and tries another.
            NoteNoWayToCrate(hauler, circle.Depot, fetch.From);
            crates.Clear();
            trip = _stores.NextJob(hauler.Id, circle, crates, Mode.Stores!, FrontNeedsOf(circle.Depot), CartLines, MendsWith, _tick, IsOpenForGoods, (from, to) => LacksRoad(hauler.Side, from, to), good => KeptAtHub(circle.Depot, good), good => LivesBy(hauler.Side, good));
        }

        profiler?.EndSection(SimulationProfileSection.Hauling);
        return trip;
    }

    /// <summary>True when the people of <paramref name="side"/> eat <paramref name="good"/> or are cared for with it.</summary>
    private bool LivesBy(SideId side, DefinitionId good)
    {
        foreach (NeedRecord need in FactionOf(side)?.Needs ?? [])
        {
            foreach (GoodAmount choice in need.Kind is NeedKind.Food or NeedKind.Care ? need.Choices : [])
            {
                if (choice.Good == good)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>How much of <paramref name="good"/> haulers leave in <paramref name="depot"/> when a Granary would take it: what its Side wants to stay there, and a load for the Carts of a line that fetches it.</summary>
    private int KeptAtHub(BuildingStores depot, DefinitionId good)
    {
        int kept = depot.KeepOf(_stores!.IndexOf(good));
        foreach (Carts.CartLine line in _fleet?.Lines ?? [])
        {
            if (line.OtherEnd(depot.Building) is { IsNone: false } end && line.EndFor(good) == end)
            {
                return kept + Mode.Carts!.Capacity;
            }
        }

        return kept;
    }

    /// <summary>True for a Unit that hauls for an HQ or a Depot, also while it waits for something to carry.</summary>
    internal bool IsHauler(EntityId unit) => _stores != null && !_stores.DepotOfHauler(unit).IsNone;

    /// <summary>
    /// <paramref name="hauler"/> found no way to <paramref name="end"/>: haulers leave that building alone for a while. One that can't get to
    /// its own HQ or Depot either is shut in itself. It hauls no more, so that somebody else takes its place and no building is given up for it.
    /// </summary>
    private void NoteNoWay(UnitState hauler, EntityId end)
    {
        EntityId depot = _stores!.DepotOfHauler(hauler.Id);
        if (depot.IsNone)
        {
            return;
        }

        if (end != depot && TryPlanWalkTo(hauler, _buildingsById[depot], out _, out _))
        {
            _stores.At(end)!.UnreachableUntil = _tick + (long)(Mode.Stores!.UnreachableSeconds * TickRate.TicksPerSecond);
        }
        else
        {
            _stores.Release(hauler.Id);
        }
    }

    /// <summary>A hauler that is done with a trip leaves when its Side wants fewer; true when it did.</summary>
    private bool LeaveWhenTooMany(UnitState hauler, EntityId depot)
    {
        if (hauler.Gathering!.HasCargo || _stores!.At(depot) is not BuildingStores at || _stores.HaulersOf(depot).Count <= at.Haulers)
        {
            return false;
        }

        ClearWork(hauler);
        hauler.Mover.Stop(this);
        return true;
    }

    private OrderOutcome SubmitSetHaulers(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out _);
        BuildingStores? depot = _stores?.At(order.Target);
        if (rejection == OrderRejection.None)
        {
            rejection = depot?.Depot == null ? OrderRejection.NotADepot
                : order.Value < 0 || order.Value > Mode.Stores!.MaxHaulers ? OrderRejection.InvalidOrder
                : order.Value == depot.Haulers ? OrderRejection.AlreadySet
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        depot!.Haulers = order.Value;
        SendExtraHaulersAway(depot);
        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>Those that wait go first, then those with empty hands. One with a load brings it in before it goes.</summary>
    private void SendExtraHaulersAway(BuildingStores depot)
    {
        LocalStores stores = _stores!;
        List<EntityId> haulers = stores.HaulersOf(depot.Building);
        int extra = haulers.Count - depot.Haulers;
        foreach (bool waits in new[] { true, false })
        {
            foreach (EntityId id in haulers)
            {
                UnitState hauler = _unitsById[id];
                if (extra > 0 && !hauler.Gathering!.HasCargo && stores.HaulOf(id) == null == waits)
                {
                    ClearWork(hauler);
                    hauler.Mover.Stop(this);
                    extra--;
                }
            }
        }
    }

    private OrderOutcome SubmitSetFirstCall(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out _);
        if (rejection == OrderRejection.None)
        {
            bool has = _stores != null && _stores.FirstCallOf(issuer) == order.Target;
            rejection = _stores?.At(order.Target) is not ({ InTray: not null } or { Site: not null } or { Bill: not null }) ? OrderRejection.TakesNoGoods
                : order.Value is not (0 or 1) ? OrderRejection.InvalidOrder
                : has == (order.Value == 1) ? OrderRejection.AlreadySet
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        _stores!.SetFirstCall(issuer, order.Value == 1 ? order.Target : EntityId.None);
        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary><paramref name="building"/> is gone or takes no Goods any more: nobody has First call then.</summary>
    private void DropFirstCall(BuildingState building)
    {
        if (_stores?.FirstCallOf(building.Side) == building.Id)
        {
            _stores.SetFirstCall(building.Side, EntityId.None);
        }
    }

    /// <summary>Whether somebody hauls for <paramref name="building"/>, and by whom, or why nobody does. Null for one without anything to carry, and for an HQ or a Depot.</summary>
    internal (EntityId Depot, HaulingState State)? HaulingAt(BuildingState building)
    {
        if (_stores?.At(building.Id) is not { Depot: null } at)
        {
            return null;
        }

        if (_stores.CircleOf(building.Id)?.Depot is not BuildingStores depot)
        {
            return (EntityId.None, HaulingState.InNoCircle);
        }

        return (depot.Building, depot.Haulers == 0 ? HaulingState.NoHaulersWanted
            : !_stores.HasHaulers(depot.Building) ? HaulingState.NoIdleWorkers
            : LacksRoad(building.Side, depot.Building, building.Id) ? HaulingState.NoRoad
            : _tick < at.UnreachableUntil ? HaulingState.NoWayThere
            : HaulingState.Served);
    }
}
