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
        int ticks = SimMath.Max(1, (int)(stores.Rules.HaulerLookSeconds * TickRate.TicksPerSecond));
        foreach (LocalStores.Circle circle in stores.Circles)
        {
            EntityId depot = circle.Depot.Building;
            if (circle.Depot.Side != side || (_tick + depot.Value) % ticks != 0 || !IsOpenForGoods(depot))
            {
                continue;
            }

            List<EntityId> haulers = stores.HaulersOf(depot);
            TakeHaulers(stores, circle.Depot, haulers);
            foreach (EntityId id in haulers)
            {
                UnitState hauler = _unitsById[id];
                if (stores.HaulOf(id) == null && IsUnitIdle(id) && hauler.Gathering is GatheringState hands && FindHaulerTrip(stores, hauler, depot) is Haul trip)
                {
                    hauler.Weapon?.ClearOrder();
                    SetOff(stores, hands, trip);
                    hauler.Mover.Stop(this);
                    hauler.RepathCooldown = 0f;
                }
            }
        }

        profiler?.EndSection(SimulationProfileSection.Hauling);
    }

    /// <summary>Adds the idle Workers nearest to <paramref name="depot"/> in its circle to its <paramref name="haulers"/> until it has as many as its Side wants.</summary>
    private void TakeHaulers(LocalStores stores, BuildingStores depot, List<EntityId> haulers)
    {
        if (haulers.Count >= depot.Haulers || IsBellOn(depot.Side))
        {
            return;
        }

        float reach = stores.Rules.DepotReach;
        List<(float Distance, UnitState Unit)> idle = [];
        foreach (UnitState unit in _units)
        {
            if (unit.Side == depot.Side && unit is { Gathering: not null, Hero: null, Muster: null, CanWork: true, TicksToRest: 0, Hurt: null } && !IsAboutToCharge(unit) && stores.DepotOfHauler(unit.Id).IsNone && IsUnitIdle(unit.Id))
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
                stores.SetHauler(unit.Id, depot.Building);
                haulers.Add(unit.Id);
            }
        }
    }

    /// <summary>The next trip of a hauler of <paramref name="depot"/>, not reserved yet; null when there is none. What it still holds goes first, to its Depot or wherever there is room.</summary>
    private Haul? FindHaulerTrip(LocalStores stores, UnitState hauler, EntityId depot)
    {
        if (hauler.Gathering is { HasCargo: true })
        {
            return FindTrip(stores, hauler, new CarryAsk(EntityId.None, depot, null));
        }

        if (RushedOf(hauler.Side) is BuildingState rushed)
        {
            return RushTrip(stores, hauler, rushed);
        }

        if (!IsOpenForGoods(depot) || stores.Circles.Find(each => each.Depot.Building == depot) is not LocalStores.Circle circle)
        {
            return null;
        }

        ISimulationProfiler? profiler = _profiler;
        profiler?.BeginSection(SimulationProfileSection.Hauling);
        List<GroundPile> crates = CratesIn(stores, circle);
        LocalStores.JobConditions now = new(_tick, FrontNeedsOf(circle.Depot), CartLines, MendsWith, IsOpenForGoods, (from, to) => LacksRoad(hauler.Side, from, to), good => KeptAtHub(circle.Depot, good), good => LivesBy(hauler.Side, good));
        Haul? trip = stores.NextJob(hauler.Id, circle, crates, now);
        if (trip is { IsFromGround: true } fetch && crates.Find(crate => crate.Id == fetch.From) is GroundPile found && !TryPlanWalkTo(hauler, found, out _, out _))
        {
            // One failed search a look is enough: the next look passes over this crate and tries another.
            NoteNoWayToCrate(stores, hauler, circle.Depot, fetch.From);
            crates.Clear();
            trip = stores.NextJob(hauler.Id, circle, crates, now);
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
                return kept + MostLoadOn(_fleet!, line);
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
    private void NoteNoWay(LocalStores stores, UnitState hauler, EntityId end)
    {
        EntityId depot = stores.DepotOfHauler(hauler.Id);
        if (depot.IsNone)
        {
            return;
        }

        if (end != depot && stores.At(end) is BuildingStores at && TryPlanWalkTo(hauler, _buildingsById[depot], out _, out _))
        {
            at.UnreachableUntil = _tick + (long)(stores.Rules.UnreachableSeconds * TickRate.TicksPerSecond);
        }
        else
        {
            stores.Release(hauler.Id);
        }
    }

    /// <summary>A hauler that is done with a trip leaves when its Side wants fewer; true when it did.</summary>
    private bool LeaveWhenTooMany(LocalStores stores, UnitState hauler, EntityId depot)
    {
        if (hauler.Gathering is not { HasCargo: false } || stores.At(depot) is not BuildingStores at || stores.HaulersOf(depot).Count <= at.Haulers)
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
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        if (_stores is not LocalStores stores || stores.At(order.Target) is not { Depot: not null } depot || Definitions.GetBuilding(_buildingsById[order.Target].Definition).Sharing != null)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.NotADepot);
        }

        if (order.Value < 0 || order.Value > stores.Rules.MaxHaulers || order.Value == depot.Haulers)
        {
            return OrderOutcome.Refuse(tag, order.Kind, order.Value == depot.Haulers ? OrderRejection.AlreadySet : OrderRejection.InvalidOrder);
        }

        depot.Haulers = order.Value;
        SendExtraHaulersAway(stores, depot);
        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>Those that wait go first, then those with empty hands. One with a load brings it in before it goes.</summary>
    private void SendExtraHaulersAway(LocalStores stores, BuildingStores depot)
    {
        List<EntityId> haulers = stores.HaulersOf(depot.Building);
        int extra = haulers.Count - depot.Haulers;
        foreach (bool waits in new[] { true, false })
        {
            foreach (EntityId id in haulers)
            {
                UnitState hauler = _unitsById[id];
                if (extra > 0 && hauler.Gathering is { HasCargo: false } && stores.HaulOf(id) == null == waits)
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
        LocalStores? stores = _stores;
        if (rejection == OrderRejection.None)
        {
            bool has = stores != null && stores.FirstCallOf(issuer) == order.Target;
            rejection = stores?.At(order.Target) is not ({ InTray: not null } or { Site: not null } or { Bill: not null }) ? OrderRejection.TakesNoGoods
                : order.Value is not (0 or 1) ? OrderRejection.InvalidOrder
                : has == (order.Value == 1) ? OrderRejection.AlreadySet
                : OrderRejection.None;
        }

        if (stores == null || rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        stores.SetFirstCall(issuer, order.Value == 1 ? order.Target : EntityId.None);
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

        return (depot.Building, depot.Sharing != null ? HaulingState.Shares
            : depot.Haulers == 0 ? HaulingState.NoHaulersWanted
            : !_stores.HasHaulers(depot.Building) ? HaulingState.NoIdleWorkers
            : LacksRoad(building.Side, depot.Building, building.Id) ? HaulingState.NoRoad
            : _tick < at.UnreachableUntil ? HaulingState.NoWayThere
            : HaulingState.Served);
    }
}
