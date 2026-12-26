using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Carry Order: a Worker fetches Goods from one building and brings them to another, a handful a trip, until there is nothing left to
/// fetch or no room left for it. Each trip is a <see cref="Haul"/>, reserved at both ends before it sets off. Whatever it holds when it
/// gets the Order goes first, there or to the nearest place that takes it.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitCarry(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out System.Collections.Generic.List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateCarry(issuer, order);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        CarryAsk ask = new(order.CarryFrom, order.Target, order.Definition);
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, StartCarrying(unit, ask));
        }

        return tally.Outcome();
    }

    /// <summary>Why nobody at all can carry what <paramref name="order"/> says: one of the two buildings isn't the issuer's, or no Goods can be brought there.</summary>
    private OrderRejection ValidateCarry(SideId issuer, MatchOrder order)
    {
        if (order.Definition is DefinitionId good && !Definitions.HasGood(good))
        {
            return OrderRejection.InvalidOrder;
        }

        foreach (EntityId end in new[] { order.Target, order.CarryFrom })
        {
            if (!end.IsNone && !TryGetOwnLiveBuilding(issuer, end, out _))
            {
                return Fog.HasDiscovered(issuer, end) ? OrderRejection.NotOwned : OrderRejection.TakesNoGoods;
            }
        }

        return order.Target != order.CarryFrom && _stores?.At(order.Target) is { } at && (at.Site ?? at.Table ?? at.Heap ?? at.InTray ?? at.Bill) != null && !at.IsShut
            ? OrderRejection.None
            : OrderRejection.TakesNoGoods;
    }

    private OrderRejection StartCarrying(UnitState unit, CarryAsk ask)
    {
        if (_stores is not LocalStores stores || unit.Gathering is not GatheringState hands)
        {
            return OrderRejection.CannotCarry;
        }

        // What it had reserved is free for the new trip, and nothing else may change when it can't make one.
        Haul? before = stores.HaulOf(unit.Id);
        stores.Cancel(unit.Id);
        if (FindTrip(stores, unit, ask) is not Haul trip)
        {
            bool lacksRoad = !hands.HasCargo && FindTrip(stores, unit, ask, evenWithoutRoad: true) != null;
            ReserveAgain(stores, before);
            return lacksRoad ? OrderRejection.NoRoad
                : hands.HasCargo ? OrderRejection.NoRoomForCargo
                : stores.At(ask.To) is not null && NeedsNothing(stores, ask) ? OrderRejection.NoRoomForGoods
                : OrderRejection.NothingToCarry;
        }

        BuildingState first = _buildingsById[trip.From.IsNone ? trip.To : trip.From];
        if (!TryPlanWalkTo(unit, first, out Vector3 point, out Vector3[]? path))
        {
            ReserveAgain(stores, before);
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        stores.Ask(unit.Id, ask);
        SetOff(stores, hands, trip);
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>Gives a Unit back what it had reserved, when it goes on with the Order it had.</summary>
    private void ReserveAgain(LocalStores stores, Haul? before)
    {
        if (before is Haul kept)
        {
            stores.Reserve(kept.Carrier, kept.Good, kept.From, kept.To, kept.Amount, kept.ToRole == StoreRole.OutTray, kept.IsFromGround);
        }
    }

    private bool NeedsNothing(LocalStores stores, CarryAsk ask)
    {
        foreach (GoodRecord good in Definitions.Goods)
        {
            if ((ask.Good ?? good.Id) == good.Id && stores.RoomAt(ask.To, good.Id) > 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reserves <paramref name="trip"/> and sends <paramref name="hands"/> on its first leg.</summary>
    private void SetOff(LocalStores stores, GatheringState hands, Haul trip)
    {
        stores.Reserve(trip.Carrier, trip.Good, trip.From, trip.To, trip.Amount, gathered: trip.IsPickedUp, fromGround: trip.IsFromGround, evenNeeded: IsRushed(trip.To));
        hands.Phase = trip.IsPickedUp ? GatheringPhase.BringingGoods : GatheringPhase.FetchingGoods;
        hands.UnloadTimer = 0f;
    }

    /// <summary>The next trip for <paramref name="ask"/>, not reserved yet; null when there is none. Goods are tried in the match's order, so a bill fills up one Good after the other; what goes to a Depot comes from the fullest Out-tray first, but the Bill on an HQ before that. A Faction that needs roads takes only sources a road leads from, unless told otherwise.</summary>
    private Haul? FindTrip(LocalStores stores, UnitState unit, CarryAsk ask, bool evenWithoutRoad = false)
    {
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId cargo } hands)
        {
            EntityId to = (ask.Good ?? cargo) == cargo && IsOpenForGoods(ask.To) && stores.RoomAt(ask.To, cargo) > 0 ? ask.To : NearestTakerOf(stores, unit, cargo);
            return to.IsNone ? null : new Haul(unit.Id, cargo, hands.CargoAmount, EntityId.None, default, to, default);
        }

        if (!IsOpenForGoods(ask.To))
        {
            return null;
        }

        bool clearsTrays = ask is { From.IsNone: true, Good: null } && stores.At(ask.To)?.Depot != null;
        bool paysBill = clearsTrays && stores.BillLacksWhatLies(ask.To);
        if (clearsTrays && !paysBill && FullestTrayTrip(stores, unit, ask.To, evenWithoutRoad) is Haul cleared)
        {
            return cleared;
        }

        foreach (GoodRecord good in Definitions.Goods)
        {
            if ((ask.Good ?? good.Id) != good.Id || stores.RoomAt(ask.To, good.Id) <= 0 || (paysBill && !stores.BillLacks(ask.To, good.Id)))
            {
                continue;
            }

            EntityId from = ask.From.IsNone ? NearestSourceOf(stores, unit, good.Id, ask.To, evenWithoutRoad) : ask.From;
            if (IsOpenForGoods(from) && (evenWithoutRoad || !LacksRoad(unit.Side, from, ask.To)) && stores.FetchableAt(from, good.Id) > 0)
            {
                return new Haul(unit.Id, good.Id, stores.Rules.HandLoad, from, default, ask.To, default);
            }
        }

        // What the Bill lacks lies where nobody can fetch it.
        return paysBill ? FullestTrayTrip(stores, unit, ask.To, evenWithoutRoad) : null;
    }

    private Haul? FullestTrayTrip(LocalStores stores, UnitState unit, EntityId depot, bool evenWithoutRoad) =>
        FindFullestTray(stores, unit, depot, evenWithoutRoad) is (EntityId tray, DefinitionId output) ? new Haul(unit.Id, output, stores.Rules.HandLoad, tray, default, depot, default) : null;

    /// <summary>The Good that comes closest to filling an Out-tray of the Side and that <paramref name="depot"/> has room for, with the building it lies at; null when none has any. So whoever just clears up keeps every factory going.</summary>
    private (EntityId At, DefinitionId Good)? FindFullestTray(LocalStores stores, UnitState unit, EntityId depot, bool evenWithoutRoad)
    {
        (EntityId, DefinitionId)? fullest = null;
        float highest = 0f;
        foreach (BuildingStores at in stores.Buildings)
        {
            if (at.Side != unit.Side || at.OutTray is not GoodsStore tray || !IsOpenForGoods(at.Building)
                || (!evenWithoutRoad && LacksRoad(unit.Side, at.Building, depot)))
            {
                continue;
            }

            for (int good = 0; good < stores.Goods.Count; good++)
            {
                float share = tray.Fetchable(good) / (float)SimMath.Max(1, tray.LimitOf(good));
                if (share > highest && stores.RoomAt(depot, stores.Goods[good]) > 0)
                {
                    (fullest, highest) = ((at.Building, stores.Goods[good]), share);
                }
            }
        }

        return fullest;
    }

    private void TickCarrying(LocalStores stores, UnitState unit)
    {
        if (unit.Gathering is not GatheringState hands)
        {
            return;
        }

        if (stores.HaulOf(unit.Id) is not Haul haul)
        {
            // The building at the other end is gone, and what was reserved with it.
            CarryOn(stores, unit);
            return;
        }

        if (haul.IsFromGround)
        {
            TickFetchingCrate(stores, unit, haul);
            return;
        }

        EntityId end = haul.IsPickedUp ? haul.To : haul.From;
        BuildingState building = _buildingsById[end];
        if (!IsOpenForGoods(end))
        {
            stores.Cancel(unit.Id);
            CarryOn(stores, unit);
            return;
        }

        if (!IsAtBuilding(unit, building))
        {
            if (!TryKeepWalkingTo(unit, building))
            {
                NoteNoWay(stores, unit, end);
                EndCarrying(stores, unit);
            }

            return;
        }

        unit.Mover.Stop(this);
        if (!FinishHandling(unit, hands))
        {
            return;
        }

        if (haul.IsPickedUp)
        {
            PutDownCargo(stores, unit, hands, haul);
            CarryOn(stores, unit);
            return;
        }

        stores.PickUp(unit.Id);
        hands.CargoType = haul.Good;
        hands.CargoAmount = haul.Amount;
        NoteLoadTaken(unit);
        hands.Phase = GatheringPhase.BringingGoods;
        unit.RepathCooldown = 0f;
    }

    /// <summary>Sets off on the next trip of the Order or for its Depot, or ends it.</summary>
    private void CarryOn(LocalStores stores, UnitState unit)
    {
        EntityId depot = stores.DepotOfHauler(unit.Id);
        if (!depot.IsNone && LeaveWhenTooMany(stores, unit, depot))
        {
            return;
        }

        Haul? next = !depot.IsNone ? FindHaulerTrip(stores, unit, depot) : stores.AskOf(unit.Id) is CarryAsk ask ? FindTrip(stores, unit, ask) : null;
        if (next is Haul trip && unit.Gathering is GatheringState hands)
        {
            SetOff(stores, hands, trip);
            unit.Mover.Stop(this);
            unit.RepathCooldown = 0f;
        }
        else
        {
            EndCarrying(stores, unit);
        }
    }

    /// <summary>Ends a Carry Order. A hauler stays one, and waits where it stands until there is something to carry.</summary>
    private void EndCarrying(LocalStores stores, UnitState unit)
    {
        EntityId depot = stores.DepotOfHauler(unit.Id);
        ClearWork(unit);
        if (!depot.IsNone)
        {
            stores.SetHauler(unit.Id, depot);
        }

        unit.Mover.Stop(this);
    }

    /// <summary>Puts as much of its cargo as <paramref name="haul"/> has room for into the store it stands at.</summary>
    private void PutDownCargo(LocalStores stores, UnitState carrier, GatheringState hands, Haul haul)
    {
        stores.PutDown(haul.Carrier);
        hands.CargoAmount -= haul.Amount;
        LeaveScent(haul.To, haul.Good, haul.Amount);
        NoteLoadBrought(carrier, haul);
    }

    /// <summary>Counts the time it takes to load or unload; true once that is over.</summary>
    private bool FinishHandling(UnitState unit, GatheringState hands)
    {
        hands.UnloadTimer += TickRate.TickSeconds;
        if (hands.UnloadTimer < SimMath.Max(0.05f, Definitions.GetUnit(unit.Definition).Gathering?.UnloadSeconds ?? 0f))
        {
            return false;
        }

        hands.UnloadTimer = 0f;
        return true;
    }

    /// <summary>The building <paramref name="unit"/> heads for with its load, or the building or crate it fetches it from; none when it has nothing reserved.</summary>
    internal EntityId EndOfHaul(EntityId unit) => _stores?.HaulOf(unit) is Haul haul ? (haul.IsPickedUp ? haul.To : haul.From) : EntityId.None;

    internal DefinitionId? GoodHauledBy(EntityId unit) => _stores?.HaulOf(unit)?.Good;

    /// <summary>Where a Worker that works by <paramref name="job"/> unloads: where it reserved room, else its Station.</summary>
    internal EntityId DropOffOf(EntityId unit, GatheringState job) => EndOfHaul(unit) is { IsNone: false } place ? place : job.Station;

    /// <summary>Deliver Cargo where Goods lie in stores: to any building of its Side with room for what it carries.</summary>
    private WorkerOrderRejection DeliverToStore(LocalStores stores, EntityId unit, EntityId target)
    {
        if (!_unitsById.TryGetValue(unit, out UnitState? worker) || !worker.IsAlive || worker.Gathering is not GatheringState job)
        {
            return WorkerOrderRejection.CannotGather;
        }

        if (!_buildingsById.TryGetValue(target, out BuildingState? building) || building.Side != worker.Side || !IsOpenForGoods(target))
        {
            return WorkerOrderRejection.InvalidStation;
        }

        if (job is not { HasCargo: true, CargoType: DefinitionId cargo })
        {
            return WorkerOrderRejection.NoCargo;
        }

        if (stores.RoomAt(target, cargo, gathered: true) <= 0)
        {
            return WorkerOrderRejection.NoRoomForCargo;
        }

        if (!TryPlanWalkTo(worker, building, out _, out _))
        {
            return WorkerOrderRejection.StationUnreachable;
        }

        ClearOrders(worker);
        job.Station = target;
        job.IsOneTimeDelivery = true;
        job.Phase = GatheringPhase.MovingToStation;
        worker.RepathCooldown = 0f;
        worker.Mover.Stop(this);
        return WorkerOrderRejection.None;
    }

    /// <summary>
    /// One tick of a Worker with a full load where Goods lie in stores: it reserves room at the nearest place of its Side that takes the
    /// Good, walks there and unloads. Without any place it waits beside its Station until there is one.
    /// </summary>
    private void TickDropOff(LocalStores stores, UnitState worker)
    {
        if (worker.Gathering is not GatheringState job)
        {
            return;
        }

        if (job.Pile.IsNone && !(job.IsOneTimeDelivery ? IsOpenForGoods(job.Station) : IsStationStanding(job.Station)))
        {
            HandleStationLost(worker);
            return;
        }

        if (job is not { HasCargo: true, CargoType: DefinitionId cargo })
        {
            GoOnAfterUnloading(worker, job);
            return;
        }

        if (stores.HaulOf(worker.Id) is not Haul haul || !IsOpenForGoods(haul.To))
        {
            stores.Cancel(worker.Id);
            LookForRoom(stores, worker, cargo);
            return;
        }

        BuildingState building = _buildingsById[haul.To];
        if (!IsAtBuilding(worker, building))
        {
            job.Phase = GatheringPhase.MovingToStation;
            if (!TryKeepWalkingTo(worker, building))
            {
                stores.Cancel(worker.Id);
            }

            return;
        }

        worker.Mover.Stop(this);
        job.Phase = GatheringPhase.Unloading;
        if (FinishHandling(worker, job))
        {
            PutDownCargo(stores, worker, job, haul);
            if (!job.HasCargo)
            {
                GoOnAfterUnloading(worker, job);
            }
        }
    }

    /// <summary>True for a Worker that holds a full load and stands beside its Station, as no place has room for it.</summary>
    private bool WaitsForRoom(UnitState unit) => _stores != null && !(unit.Mover.IsMoving && !unit.Mover.IsSteppingAside)
        && unit.Gathering is { HasCargo: true, Phase: GatheringPhase.MovingToStation } && _stores.HaulOf(unit.Id) == null;

    /// <summary>
    /// Looks once per repath time for the nearest place with room for its cargo, or else its own Station, and reserves it. A one-time delivery
    /// goes only where it was sent. With no room anywhere, one with a Station waits there and any other is done, still holding what it has.
    /// </summary>
    private void LookForRoom(LocalStores stores, UnitState worker, DefinitionId cargo)
    {
        if (worker.RepathCooldown > 0f || worker.Gathering is not GatheringState job)
        {
            return;
        }

        foreach (EntityId to in new[] { job.IsOneTimeDelivery ? job.Station : NearestTakerOf(stores, worker, cargo, from: job.Station), job.Station })
        {
            if (!to.IsNone && stores.RoomAt(to, cargo, gathered: true) > 0 && TryPlanWalkTo(worker, _buildingsById[to], out Vector3 point, out Vector3[]? path))
            {
                stores.Reserve(worker.Id, cargo, EntityId.None, to, job.CargoAmount, gathered: true);
                job.Phase = GatheringPhase.MovingToStation;
                job.UnloadTimer = 0f;
                WalkPlanned(worker, point, path);
                return;
            }
        }

        worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (!job.Pile.IsNone || job.IsOneTimeDelivery)
        {
            StopGatheringPiles(worker);
            return;
        }

        job.Phase = GatheringPhase.MovingToStation;
        BuildingState station = _buildingsById[job.Station];
        if (!worker.Mover.IsMoving && DistanceToEdge(station, worker.Position) > stores.Rules.StationWaitReach && TryPlanWalkTo(worker, station, out Vector3 beside, out Vector3[]? way))
        {
            WalkPlanned(worker, beside, way);
        }
    }

    /// <summary>
    /// True for a building that stands and isn't being taken down or closed for a new Tier: Goods can be brought there and fetched. A broken one works
    /// with none of them, but without what is brought it would never mend; a broken Depot has that in store and stays closed.
    /// </summary>
    private bool IsOpenForGoods(EntityId building) =>
        _buildingsById.TryGetValue(building, out BuildingState? state) && state.IsAlive && !state.IsDeconstructing && !state.IsShut
        && (!state.Conditions.IsBroken || _stores?.At(building)?.Depot == null);

    /// <summary>True for one that Goods of a deal can go to: a broken one is open only for what mends it.</summary>
    private bool IsOpenForDeals(EntityId building) => IsOpenForGoods(building) && _buildingsById[building].IsOperational;

    /// <summary>The place nearest to <paramref name="unit"/> among those of its Side with room for <paramref name="good"/>; the first of equally near ones, none without any. What was gathered for the Station <paramref name="from"/> goes only where a road leads from there, if its Faction needs one, and leaves a Depot the room it keeps for other Goods. A hauler passes over those that haulers found no way to.</summary>
    private EntityId NearestTakerOf(LocalStores stores, UnitState unit, DefinitionId good, EntityId from = default)
    {
        bool isHauler = IsHauler(unit.Id);
        return TryFindNearestStore(stores, unit, building => (from.IsNone ? stores.RoomAt(building, good, gathered: true) : RoomToBring(building, good, gathered: true)) > 0 && !LacksRoad(unit.Side, from, building)
            && (!isHauler || _tick >= stores.At(building)?.UnreachableUntil), out BuildingState? taker) ? taker.Id : EntityId.None;
    }

    /// <summary>The nearest place to fetch <paramref name="good"/> for <paramref name="to"/>. What goes to a Depot, a heap or a Granary comes from trays, for the last two also from a Depot; for a Bill it comes from anywhere, the HQ itself too.</summary>
    private EntityId NearestSourceOf(LocalStores stores, UnitState unit, DefinitionId good, EntityId to, bool evenWithoutRoad) =>
        TryFindNearestStore(stores, unit, building => stores.FetchableAt(building, good) > 0
            && (stores.BillLacks(to, good) || (building != to
                && (stores.At(to), stores.At(building)) is not (({ Depot: not null }, { Depot: not null } or { Heap: not null } or { Larder: not null }) or ({ Heap: not null }, { Heap: not null }) or ({ Larder: not null }, { Larder: not null }))))
            && (evenWithoutRoad || !LacksRoad(unit.Side, building, to)), out BuildingState? source) ? source.Id : EntityId.None;

    private bool TryFindNearestStore(LocalStores stores, UnitState unit, System.Func<EntityId, bool> counts, [NotNullWhen(true)] out BuildingState? nearest)
    {
        nearest = NearestBuilding(unit, building => IsOpenForGoods(building.Id) && counts(building.Id), withWay: false, out _, out _);
        return nearest != null;
    }

    /// <summary>The one of <paramref name="places"/> that is nearest by what <paramref name="metres"/> says, the first of equally near ones; null when it says null, which rules one out, to all.</summary>
    private static T? NearestOf<T>(IEnumerable<T> places, System.Func<T, float?> metres)
        where T : class
    {
        T? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (T place in places)
        {
            if (metres(place) is float distance && distance < closest)
            {
                (nearest, closest) = (place, distance);
            }
        }

        return nearest;
    }

    /// <summary>
    /// The building of its Side nearest to the edge of which <paramref name="unit"/> stands, among those <paramref name="counts"/> says yes to; the first of
    /// equally near ones, null without any. Asked <paramref name="withWay"/>, one it finds no way to doesn't count, and it says the way.
    /// </summary>
    private BuildingState? NearestBuilding(UnitState unit, System.Func<BuildingState, bool> counts, bool withWay, out Vector3 point, out Vector3[]? path, SideId? of = null)
    {
        BuildingState? nearest = null;
        (point, path) = (unit.Position, null);
        float closest = float.PositiveInfinity;
        foreach (BuildingState candidate in _buildings)
        {
            if (candidate.Side != (of ?? unit.Side) || !counts(candidate))
            {
                continue;
            }

            float distance = DistanceToEdge(candidate, unit.Position);
            if (distance >= closest)
            {
                continue;
            }

            if (!withWay)
            {
                (nearest, closest) = (candidate, distance);
            }
            else if (TryPlanWalkTo(unit, candidate, out Vector3 there, out Vector3[]? way))
            {
                (nearest, closest, point, path) = (candidate, distance, there, way);
            }
        }

        return nearest;
    }
}
