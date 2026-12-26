using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who pulls the Carts. A Cart that has something to do takes the nearest idle Worker of its Side, who walks there and has the shafts in hand
/// from then on: the Cart says where he is. Pulling is no Order, as hauling isn't: any Order takes him away at once, and the Cart stands
/// where it is until the next one comes. He also mends it when it is broken, with Goods from a Cart Yard of his Side.
/// </summary>
public sealed partial class Match
{
    /// <summary>How near a Worker has to be to take the shafts, in metres: from the verge into the middle of a road.</summary>
    private const float ShaftReach = 1.6f;

    /// <summary>How long a Cart waits after no Worker could get to it, in ticks.</summary>
    private const int NobodyComesTicks = 10 * TickRate.TicksPerSecond;

    /// <summary>True for a Unit that pulls a Cart or is on its way to one.</summary>
    internal bool IsPuller(EntityId unit) => _fleet?.CartOf(unit) != null;

    /// <summary>True for a Unit with the shafts of a Cart in hand: it goes where the Cart goes, and nothing else moves it.</summary>
    private bool IsHarnessed(UnitState unit) => _fleet?.CartOf(unit.Id) is { IsHarnessed: true };

    /// <summary>True while <paramref name="unit"/> walks because the Cart in its hands moves.</summary>
    internal bool PullsNow(UnitState unit) =>
        _fleet?.CartOf(unit.Id) is { IsHarnessed: true } cart && (cart.IsOnRoad ? cart.CanDrive && cart.Front < cart.Reserved : cart.Position != cart.Spot);

    private void TickPuller(CartFleet fleet, CartState cart)
    {
        if (cart.Puller.IsNone)
        {
            if ((_tick + cart.Id.Value) % CartLookTicks == 0 && (_tick >= cart.LookAgainAt || cart.IsOnRoad) && NeedsPuller(cart) && !IsBellOn(cart.Side))
            {
                TakePuller(fleet, cart);
            }

            return;
        }

        if (!_unitsById.TryGetValue(cart.Puller, out UnitState? puller) || !puller.CanWork || puller.Muster != null || puller.Forced.IsLeap)
        {
            ReleasePuller(cart);
            return;
        }

        if (cart.IsHarnessed)
        {
            return;
        }

        if (UnitMover.FlatDistance(puller.Position, cart.Position) <= ShaftReach)
        {
            puller.Mover.Stop(this);
            cart.IsHarnessed = true;
            cart.LookAgainAt = _tick;
        }
        else if (!puller.Mover.IsMoving && puller.RepathCooldown <= 0f)
        {
            puller.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            if (!TryWalkToCart(puller, cart))
            {
                ReleasePuller(cart);
                cart.LookAgainAt = _tick + NobodyComesTicks;
            }
        }
    }

    private bool TryWalkToCart(UnitState unit, CartState cart) =>
        TrySampleNavMesh(cart.Position, ShaftReach - 0.3f, out Vector3 beside) && unit.Mover.TryMoveTo(this, beside, 0.2f, 1f);

    /// <summary>True when <paramref name="cart"/> has something to do that takes a Worker.</summary>
    private bool NeedsPuller(CartState cart) =>
        cart.IsOnRoad || (cart.IsBroken ? cart.RepairLeft > 0f || YardToMendAt(cart) != null : !cart.Line.IsNone || cart.Load != null || cart.Handling > 0f || IsAbroad(cart));

    private void TakePuller(CartFleet fleet, CartState cart)
    {
        UnitState? nearest = null;
        float closest = fleet.Rules.PullerReach;
        foreach (UnitState unit in _units)
        {
            if (unit.Side != cart.Side)
            {
                continue;
            }

            float distance = UnitMover.FlatDistance(unit.Position, cart.Position);
            if (distance < closest && CanPull(unit) && !IsHauler(unit.Id) && !IsPuller(unit.Id) && IsUnitIdle(unit.Id))
            {
                (nearest, closest) = (unit, distance);
            }
        }

        if (nearest != null)
        {
            Harness(fleet, cart, nearest);
        }
    }

    private bool CanPull(UnitState unit) => unit is { Gathering: not null, Hero: null, Muster: null, Hurt: null, CanWork: true } && !IsAboutToCharge(unit);

    /// <summary><paramref name="unit"/> goes to <paramref name="cart"/> and pulls it from then on, in place of whoever did.</summary>
    private void Harness(CartFleet fleet, CartState cart, UnitState unit)
    {
        ReleasePuller(cart);
        unit.Weapon?.ClearOrder();
        unit.Mover.Stop(this);
        unit.RepathCooldown = 0f;
        fleet.SetPuller(cart, unit.Id);
    }

    /// <summary>Takes the shafts out of the hands of whoever pulls <paramref name="cart"/>; he stands on ground he can walk on then.</summary>
    private void ReleasePuller(CartState cart)
    {
        if (cart.Puller.IsNone)
        {
            return;
        }

        if (_unitsById.TryGetValue(cart.Puller, out UnitState? puller))
        {
            puller.Mover.Stop(this);
            if (cart.IsHarnessed && TrySampleNavMesh(puller.Position, 2f, out Vector3 ground))
            {
                puller.Position = ground with { Y = GroundHeightAt(ground) };
            }
        }

        _fleet!.LetGo(cart);
    }

    /// <summary><paramref name="unit"/> has another Order, or died: it pulls no Cart any more.</summary>
    private void LetCartGo(UnitState unit)
    {
        if (_fleet?.CartOf(unit.Id) is CartState cart)
        {
            ReleasePuller(cart);
        }
    }

    /// <summary>Mends a broken Cart that is off the road. The Goods for it come from the nearest Cart Yard of its Side; without one it stays broken.</summary>
    private void TickMending(CartFleet fleet, CartState cart)
    {
        cart.Activity = CartActivity.Broken;
        if (!cart.IsHarnessed)
        {
            return;
        }

        if (cart.RepairLeft <= 0f)
        {
            if (_tick < cart.LookAgainAt)
            {
                return;
            }

            cart.LookAgainAt = _tick + CartLookTicks;
            if (YardToMendAt(cart) is not BuildingState yard)
            {
                // Nobody stands beside it until there are Goods to mend it.
                ReleasePuller(cart);
                return;
            }

            if (!Goods.TryCharge(cart.Side, new GoodsContext(yard.Id, yard.Position), fleet.Rules.RepairPrice))
            {
                return;
            }

            cart.RepairLeft = fleet.Rules.RepairSeconds;
        }

        cart.RepairLeft -= TickRate.TickSeconds * WorkerSpeedOf(_unitsById[cart.Puller]);
        if (cart.RepairLeft <= 0f)
        {
            cart.RepairLeft = 0f;
            cart.IsBroken = false;
            cart.BreakIn = NextBreak(fleet.Rules);
            cart.LookAgainAt = _tick;
        }
    }

    /// <summary>The nearest finished Cart Yard of its Side with the Goods to mend <paramref name="cart"/>; null without one.</summary>
    internal BuildingState? YardToMendAt(CartState cart)
    {
        BuildingState? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (EntityId id in _fleet!.Yards.Keys)
        {
            BuildingState yard = _buildingsById[id];
            float distance = UnitMover.FlatDistance(yard.Position, cart.Position);
            if (yard.Side == cart.Side && yard.IsOperational && distance < closest
                && Goods.CanAfford(yard.Side, new GoodsContext(id, yard.Position), _fleet.Rules.RepairPrice))
            {
                (nearest, closest) = (yard, distance);
            }
        }

        return nearest;
    }
}
