using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Convoys (<see cref="ConvoyRecord"/>): a line whose loaded Carts leave together when the clock says so, and come back together once all have
/// unloaded. They go as fast as on a good road wherever a road is, but no faster than the slowest fighter who walks along.
/// </summary>
public sealed partial class Match
{
    /// <summary>For how long the Carts of a convoy still leave after its time came: each looks once in that.</summary>
    private const int DepartureTicks = 2 * CartLookTicks;

    /// <summary>How often a fighter looks where its Cart is.</summary>
    private const int EscortLookTicks = 30;

    /// <summary>How many cells ahead of its Cart a fighter heads for, so that it doesn't fall behind while it walks.</summary>
    private const int EscortLead = 3;

    /// <summary>The escorts this tick began with, as one that keeps up gets its Order anew.</summary>
    private readonly List<KeyValuePair<EntityId, EntityId>> _escortsNow = [];

    /// <summary>The Carts of the convoy that is looked at.</summary>
    private readonly List<CartState> _convoyNow = [];

    /// <summary>In how many seconds the convoy of <paramref name="line"/> leaves; 0 for one that is none.</summary>
    internal int SecondsToDeparture(CartLine line)
    {
        long every = (long)line.DepartEvery * TickRate.TicksPerSecond;
        return every == 0 ? 0 : (int)((every - (_tick % every)) / TickRate.TicksPerSecond);
    }

    private OrderRejection SetConvoy(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        if (fleet.LineOf(order.Target) is not CartLine line || line.Side != issuer)
        {
            return OrderRejection.NoSuchLine;
        }

        if (fleet.Rules.Convoy is not ConvoyRecord rules || (order.Value != 0 && !rules.Departures.Contains(order.Value)))
        {
            return OrderRejection.InvalidOrder;
        }

        if (order.Value != 0 && MayMake(issuer, BuildRights.Convoy, place: _buildingsById.TryGetValue(line.From, out BuildingState? from) ? from.Position : null) is { IsAllowed: false } locked)
        {
            return OrderRejections.Of(locked);
        }

        if (order.Value == line.DepartEvery)
        {
            return OrderRejection.AlreadySet;
        }

        if (order.Value != 0 && line.Wanted > rules.MaxCarts)
        {
            return OrderRejection.ConvoyTooLong;
        }

        line.DepartEvery = order.Value;
        return OrderRejection.None;
    }

    private OrderRejection EscortConvoy(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        EntityId id = fleet.Find(order.Target) is CartState cart ? cart.Line : order.Target;
        if (fleet.LineOf(id) is not CartLine { IsConvoy: true } line || line.Side != issuer)
        {
            return OrderRejection.NotAConvoy;
        }

        units.RemoveAll(unit => unit.Weapon is not { PicksTargets: true } || unit.Gathering != null);
        foreach (UnitState unit in units)
        {
            ClearOrders(unit);
            unit.Queue.Clear();
            unit.Mover.Stop(this);
            fleet.SetEscort(unit.Id, line.Id);
        }

        return units.Count == 0 ? OrderRejection.CannotAttack : OrderRejection.None;
    }

    /// <summary>True when <paramref name="cart"/>, which could leave, has to wait at the end of its line for the clock or for the others.</summary>
    private bool WaitsForConvoy(CartFleet fleet, CartState cart)
    {
        if (fleet.LineOf(cart.Line) is not CartLine { IsConvoy: true } line)
        {
            return false;
        }

        if (cart.At == line.From)
        {
            return _tick % ((long)line.DepartEvery * TickRate.TicksPerSecond) >= DepartureTicks;
        }

        if (cart.At != line.To)
        {
            return false;
        }

        foreach (CartState other in fleet.Carts)
        {
            // Whoever can't come, or finds no room, keeps nobody waiting.
            if (other.Line == line.Id && other != cart && other.CanDrive
                && (other.Goal == line.To || (other.At == line.To && (other.Handling > 0f || (other.Load?.Good == line.Good && other.Activity != CartActivity.WaitsForRoom)))))
            {
                return true;
            }
        }

        return false;
    }

    private void TickConvoys(CartFleet fleet)
    {
        if (fleet.Rules.Convoy is not ConvoyRecord rules)
        {
            return;
        }

        bool hasConvoys = false;
        foreach (CartLine line in fleet.Lines)
        {
            hasConvoys |= line.IsConvoy;
        }

        foreach (CartState cart in fleet.Carts)
        {
            bool isInConvoy = hasConvoys && fleet.LineOf(cart.Line) is { IsConvoy: true };
            (cart.LeastRoadSpeed, cart.MostSpeed) = (isInConvoy ? rules.RoadSpeed : 0f, float.PositiveInfinity);
        }

        if (fleet.Escorts.Count == 0)
        {
            return;
        }

        _escortsNow.Clear();
        _escortsNow.AddRange(fleet.Escorts);

        foreach ((EntityId id, EntityId line) in _escortsNow)
        {
            if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive || fleet.LineOf(line) is not { IsConvoy: true })
            {
                fleet.EndEscort(id);
                continue;
            }

            _convoyNow.Clear();
            foreach (CartState cart in fleet.Carts)
            {
                if (cart.Line == line)
                {
                    cart.MostSpeed = SimMath.Min(cart.MostSpeed, unit.Speed);
                    _convoyNow.Add(cart);
                }
            }

            if (_convoyNow.Count > 0 && (_tick + id.Value) % EscortLookTicks == 0)
            {
                KeepUp(fleet, unit, _convoyNow[id.Value % _convoyNow.Count], rules.EscortReach);
            }
        }
    }

    /// <summary>Sends <paramref name="unit"/> after <paramref name="cart"/> when it got too far from it, unless it fights: it is an Attack-move, so it stops for whoever comes near.</summary>
    private void KeepUp(CartFleet fleet, UnitState unit, CartState cart, float reach)
    {
        Vector3 to = cart.IsOnRoad ? fleet.Roads.CenterOf(cart.Route[SimMath.Min(cart.Route.Count - 1, (SimMath.Max(0, cart.Front) / 2) + EscortLead)]) : cart.Position;
        if (unit.Weapon is not { Target.IsLive: false } || UnitMover.FlatDistance(unit.Position, to) <= reach || !TrySampleNavMesh(to, reach, out Vector3 ground))
        {
            return;
        }

        EntityId line = fleet.Escorts[unit.Id];
        Vector3[] way = FindPath(unit, unit.Position, ground);
        if (way.Length > 0)
        {
            StartAttackMove(unit.Id, ground, way, Definitions.Rules.CombatStoppingDistance);
            fleet.SetEscort(unit.Id, line);
        }
    }
}
