using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Rush Order (<see cref="RushOrders"/>): for a while all haulers, Carts and idle Workers of a Side bring one building what it lacks and do nothing else. They take that from wherever it lies,
/// also what other buildings want to use themselves. Whoever has something in hand or on its Cart brings that where it belongs first. Nobody who has another Order is called away.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often a Side looks for idle hands during a rush.</summary>
    private const int RushLookTicks = 15;

    private RushState[]? _rushStates;

    private RushState[] _rushes => _rushStates ??= [.. _sides.Select(_ => new RushState())];

    private RushState? RushOf(SideId side) => HasKnowHow && side != SideId.Neutral ? _rushes[SeatOf(side)] : null;

    /// <summary>The building that <paramref name="side"/> serves alone now and that takes Goods; null without one.</summary>
    private BuildingState? RushedOf(SideId side) =>
        RushOf(side) is { TicksLeft: > 0 } rush && _buildingsById.TryGetValue(rush.Target, out BuildingState? building) && IsOpenForGoods(building.Id) ? building : null;

    private bool IsRushed(EntityId building) => _buildingsById.TryGetValue(building, out BuildingState? state) && RushedOf(state.Side) == state;

    /// <summary>For how much longer its Side serves <paramref name="building"/> alone, in seconds; null when it doesn't.</summary>
    internal int? SecondsOfRush(BuildingState building) =>
        RushOf(building.Side) is { TicksLeft: > 0 } rush && rush.Target == building.Id ? (int)SimMath.Ceiling(TickRate.SecondsOf(rush.TicksLeft)) : null;

    /// <summary>True when <paramref name="side"/> has had its Rush Order in this Weather cycle.</summary>
    internal bool HasRushed(SideId side) =>
        RushOf(side) is { Cycle: > 0 } rush && EffectsFor<RushOrders>(side).FirstOrDefault() is RushOrders rule && rush.Cycle == CycleNow(rule.CycleSeconds);

    /// <summary>The number of the Weather cycle that is on, from 1; where no Storm comes one lasts <paramref name="seconds"/>.</summary>
    private int CycleNow(int seconds) => _weather?.Number ?? 1 + (int)(_tick / TicksOf(seconds));

    private OrderRejection StartRush(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (EffectsFor<RushOrders>(issuer).FirstOrDefault() is not RushOrders rule || RushOf(issuer) is not RushState rush)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (HasRushed(issuer))
        {
            return OrderRejection.AlreadyRushed;
        }

        if (_stores?.At(building!.Id)?.Taker == null)
        {
            return OrderRejection.TakesNoGoods;
        }

        (rush.Target, rush.TicksLeft, rush.Cycle) = (building!.Id, (int)TicksOf(rule.Seconds), CycleNow(rule.CycleSeconds));
        foreach (Haul haul in _stores.Hauls.ToArray())
        {
            // They turn round at once, and look for their next trip in the next tick.
            if (!haul.IsPickedUp && haul.To != building.Id && _unitsById.TryGetValue(haul.Carrier, out UnitState? hauler) && hauler.Side == issuer && IsHauler(hauler.Id))
            {
                _stores.Cancel(hauler.Id);
            }
        }

        return OrderRejection.None;
    }

    private void TickRush(SideId side)
    {
        if (RushOf(side) is not { TicksLeft: > 0 } rush || _stores is not LocalStores stores)
        {
            return;
        }

        rush.TicksLeft--;
        if (stores.At(rush.Target) is not BuildingStores at || at.Side != side || at.Taker == null)
        {
            rush.TicksLeft = 0;
        }

        if (RushedOf(side) is not BuildingState target || _tick % RushLookTicks != 0 || IsBellOn(side))
        {
            return;
        }

        // Haulers look by themselves (FindHaulerTrip), and each Cart that could bring something needs somebody to pull it.
        List<UnitState> idle = [.. _units.Where(unit => unit.Side == side && CanPull(unit) && unit.TicksToRest == 0 && !IsHauler(unit.Id) && IsUnitIdle(unit.Id))];
        int pullers = _fleet == null ? 0 : _fleet.Carts.Count(cart => cart.Side == side && cart.Puller.IsNone && NeedsPuller(_fleet, cart));
        foreach (UnitState unit in idle.Take(SimMath.Max(0, idle.Count - pullers)))
        {
            if (RushTrip(stores, unit, target) is Haul trip)
            {
                unit.Weapon?.ClearOrder();
                SetOff(stores, unit.Gathering!, trip);
                unit.Mover.Stop(this);
                unit.RepathCooldown = 0f;
            }
            else if (target.IsUnderConstruction)
            {
                Build(unit.Id, target.Id);
            }
        }
    }

    /// <summary>What <paramref name="unit"/> brings <paramref name="target"/> next, not reserved yet: the nearest of what it lacks, and out of the In-trays of others only what lies nowhere else. Null when there is nothing.</summary>
    private Haul? RushTrip(LocalStores stores, UnitState unit, BuildingState target)
    {
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId cargo } hands)
        {
            EntityId to = stores.RoomAt(target.Id, cargo) > 0 ? target.Id : NearestTakerOf(stores, unit, cargo);
            return to.IsNone ? null : new Haul(unit.Id, cargo, hands.CargoAmount, EntityId.None, default, to, default);
        }

        Haul? best = null;
        (bool IsTaken, float Distance) least = (true, float.PositiveInfinity);
        foreach (GoodRecord good in Definitions.Goods)
        {
            if (stores.RoomAt(target.Id, good.Id) <= 0)
            {
                continue;
            }

            foreach (BuildingStores from in stores.Buildings)
            {
                if (from.Side != unit.Side || from.Building == target.Id || stores.UsableIn(from.Building, good.Id) <= 0 || !IsOpenForGoods(from.Building) || LacksRoad(unit.Side, from.Building, target.Id)
                    || (IsHauler(unit.Id) && _tick < from.UnreachableUntil))
                {
                    continue;
                }

                (bool, float) order = (stores.FetchableAt(from.Building, good.Id) == 0, UnitMover.FlatDistance(unit.Position, from.Position));
                if (order.CompareTo(least) < 0)
                {
                    (best, least) = (new Haul(unit.Id, good.Id, stores.Rules.HandLoad, from.Building, default, target.Id, default), order);
                }
            }
        }

        return best;
    }

    /// <summary>Where Carts bring what <paramref name="target"/> lacks: to itself when a road leads there, else to the HQ or Depot that serves it. None when it stands in no circle either.</summary>
    private EntityId CartEndOf(CartFleet fleet, BuildingState target) =>
        fleet.Roads.DoorsOf(target.NavFootprint).Count > 0 ? target.Id : fleet.Stores.CircleOf(target.Id)?.Depot.Building ?? EntityId.None;

    /// <summary>How much of <paramref name="good"/> Carts should still bring to <paramref name="end"/> for <paramref name="target"/>.</summary>
    private static int LacksForRush(LocalStores stores, BuildingState target, EntityId end, DefinitionId good)
    {
        int lacks = stores.RoomAt(target.Id, good);
        if (lacks > 0 && end != target.Id && stores.At(end)?.Depot is GoodsStore hub)
        {
            int index = stores.IndexOf(good);
            lacks = SimMath.Min(hub.RoomFor(index), lacks - hub.Usable(index) - hub.Coming(index));
        }

        return lacks;
    }

    /// <summary>A Good that lies at <paramref name="from"/> and that Carts should bring to <paramref name="end"/>, with how much; null for none.</summary>
    private GoodAmount? RushLoadAt(CartFleet fleet, EntityId from, BuildingState target, EntityId end)
    {
        foreach (GoodRecord good in from == end ? [] : Definitions.Goods)
        {
            int amount = SimMath.Min(SimMath.Min(fleet.Stores.FetchableAt(from, good.Id), LacksForRush(fleet.Stores, target, end, good.Id)), fleet.Rules.Capacity);
            if (amount > 0)
            {
                return new GoodAmount(good.Id, amount);
            }
        }

        return null;
    }

    private bool HasRushForCarts(CartFleet fleet, SideId side) =>
        RushedOf(side) is BuildingState target && CartEndOf(fleet, target) is { IsNone: false } end
        && fleet.Stores.Circles.Exists(circle => circle.Depot.Side == side && IsOpenForGoods(circle.Depot.Building) && RushLoadAt(fleet, circle.Depot.Building, target, end) != null);

    /// <summary>True when what is on <paramref name="cart"/> goes to <paramref name="target"/>: it was loaded for that, or there is room for it.</summary>
    private bool BringsToRush(CartFleet fleet, CartState cart, BuildingState target) =>
        cart.Load is GoodAmount load && CartEndOf(fleet, target) is { IsNone: false } end
        && ((fleet.Stores.HaulOf(cart.Id) is Haul haul && haul.To == end) || LacksForRush(fleet.Stores, target, end, load.Good) > 0);

    /// <summary>Puts down or takes on what it can for <paramref name="target"/> where <paramref name="cart"/> stands; true while it has to stay for that.</summary>
    private bool TryHandleForRush(CartFleet fleet, CartState cart, BuildingState target)
    {
        LocalStores stores = fleet.Stores;
        EntityId end = CartEndOf(fleet, target);
        if (cart.Load is GoodAmount load)
        {
            if (cart.At != end || !BringsToRush(fleet, cart, target))
            {
                return false;
            }

            if (stores.HaulOf(cart.Id) is not Haul haul || haul.To != end)
            {
                stores.Reserve(cart.Id, load.Good, EntityId.None, end, load.Amount);
            }
        }
        else if (end.IsNone || RushLoadAt(fleet, cart.At, target, end) is not GoodAmount next || stores.Reserve(cart.Id, next.Good, cart.At, end, next.Amount) == 0)
        {
            return false;
        }

        BeginHandling(fleet, cart);
        return true;
    }

    private EntityId NextGoalFor(CartFleet fleet, CartState cart, BuildingState target)
    {
        EntityId end = CartEndOf(fleet, target);
        if (cart.Load is GoodAmount load)
        {
            if (fleet.Stores.HaulOf(cart.Id) is not Haul haul || haul.To != end)
            {
                fleet.Stores.Reserve(cart.Id, load.Good, EntityId.None, end, load.Amount);
            }

            return end;
        }

        return end.IsNone ? EntityId.None : NearestDepotWhere(fleet, cart, at => RushLoadAt(fleet, at.Building, target, end) != null);
    }
}
