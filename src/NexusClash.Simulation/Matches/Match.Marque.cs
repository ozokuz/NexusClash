using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Letters of Marque (<see cref="TakeCarts"/>): fighters hold up an enemy Cart as raiders do, and whoever has done so for long enough has it. It is a Cart of their Side from then on: it leaves its
/// line and its deal, keeps its load, and goes by road to the Depot of its new Side that it reaches the quickest, pulled by the fighter and slower than a Worker pulls it. Without a road to one it
/// stands where it is. Whose it was sees it all the way.
/// </summary>
public sealed partial class Match
{
    /// <summary>How long one look shows a taken Cart to whose it was: until the next look and a little more.</summary>
    private const float TakenCartShownSeconds = 1.5f;

    private readonly List<TakenCart> _takenCarts = [];

    /// <summary>True for a Cart on its way home with whoever took it.</summary>
    internal bool IsTaken(EntityId cart) => _takenCarts.Count > 0 && _takenCarts.Exists(taken => taken.Cart == cart);

    private OrderOutcome SubmitTakeCart(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = ValidateTakenCart(issuer, order.Target);
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
        }

        UnitTally tally = new(tag, order.Kind);
        foreach (UnitState unit in units)
        {
            AcceptReplacing(tally, unit, StartTakingCart(unit, _fleet!.Find(order.Target)!));
        }

        return tally.Outcome();
    }

    private OrderRejection ValidateTakenCart(SideId issuer, EntityId target)
    {
        if (LearnedEffect<TakeCarts>(issuer) == null)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (_fleet?.Find(target) is not CartState cart)
        {
            return OrderRejection.InvalidTarget;
        }

        return AreAllies(cart.Side, issuer) ? OrderRejection.FriendlyTarget
            : !Fog.IsVisibleTo(issuer, target) ? OrderRejection.TargetNotVisible
            : IsAtPeace(target) ? OrderRejection.InFreePort
            : IsShelteredAt(cart.Position) ? OrderRejection.KeptApartThere
            : cart.IsBroken ? OrderRejection.CannotTakeCart
            : OrderRejection.None;
    }

    private OrderRejection StartTakingCart(UnitState unit, CartState cart)
    {
        if (unit.Stealing is not StealingState theft)
        {
            return OrderRejection.CannotSteal;
        }

        if (!TryPlanWalkToCart(unit, cart, out Vector3 point, out Vector3[]? path))
        {
            return OrderRejection.TargetUnreachable;
        }

        ClearOrders(unit);
        theft.Building = cart.Id;
        theft.Phase = StealingPhase.MovingToTake;
        WalkPlanned(unit, point, path);
        return OrderRejection.None;
    }

    /// <summary>One tick of a fighter who is after a Cart. One out of sight is looked for where it was last seen, so its steps tell nothing.</summary>
    private void TickTakingCart(UnitState unit, StealingState theft)
    {
        if (!Fog.IsVisibleTo(unit.Side, theft.Building) || _fleet?.Find(theft.Building) is not CartState cart)
        {
            if (!unit.Mover.IsMoving)
            {
                EndStealing(unit, theft);
            }

            return;
        }

        if (AreAllies(cart.Side, unit.Side) || cart.IsBroken || IsAtPeace(cart.Id) || IsShelteredAt(cart.Position) || LearnedEffect<TakeCarts>(unit.Side) is not TakeCarts rule)
        {
            EndStealing(unit, theft);
            return;
        }

        if (UnitMover.FlatDistance(unit.Position, cart.Position) > CartRobReach)
        {
            theft.Phase = StealingPhase.MovingToTake;
            if (!TryKeepGoingTo(unit, theft.Building))
            {
                EndStealing(unit, theft);
            }

            return;
        }

        if (theft.Phase != StealingPhase.Taking)
        {
            unit.Mover.Stop(this);
            if (!cart.IsHeldUp)
            {
                NoteRobbery(cart.Id);
                NoteHarmOnRoad(unit.Side, cart.Side);
            }

            theft.Phase = StealingPhase.Taking;
            theft.Seconds = 0f;
        }

        theft.Seconds = SimMath.Min(theft.Seconds + TickRate.TickSeconds, unit.SecondsSinceLastDamage);
        if (theft.Seconds >= rule.Seconds)
        {
            EndStealing(unit, theft);
            TakeCart(_fleet, cart, unit);
        }
    }

    /// <summary><paramref name="cart"/> is of the Side of <paramref name="unit"/> from now on, with what is on it, and the Unit pulls it.</summary>
    private void TakeCart(CartFleet fleet, CartState cart, UnitState unit)
    {
        SideId victim = cart.Side;
        NoteLostOnTheWay(cart, cart.Amount, unit.Side);
        NoteCartLost(cart, unit.Side, isTaken: true);
        ForfeitPassage(unit.Id, victim);
        fleet.Stores.Cancel(cart.Id);
        ReleasePuller(fleet, cart);
        if (!cart.At.IsNone)
        {
            PullOver(fleet, cart);
        }

        cart.Handling = cart.RepairLeft = cart.Filling = 0f;
        cart.Line = cart.Goal = EntityId.None;
        cart.NeedsRoute = true;
        cart.HasTurned = false;
        cart.LookAgainAt = _tick;
        cart.Side = unit.Side;
        _takenCarts.RemoveAll(taken => taken.Cart == cart.Id);
        _takenCarts.Add(new TakenCart(cart.Id, victim));
        Harness(fleet, cart, unit);
        _tickEvents.Add(new CartTaken(_tick, victim, cart.Position, cart.Id, unit.Side));
    }

    /// <summary>Those on their way home go as fast as a fighter pulls, and whose they were sees them. One that stands in a yard of its new Side is a Cart like any other.</summary>
    private void TickTakenCarts(CartFleet fleet)
    {
        for (int i = _takenCarts.Count - 1; i >= 0; i--)
        {
            TakenCart taken = _takenCarts[i];
            if (fleet.Find(taken.Cart) is not CartState cart || (!cart.At.IsNone && !IsAbroad(cart)))
            {
                _takenCarts.RemoveAt(i);
                continue;
            }

            bool isPulledByFighter = _unitsById.TryGetValue(cart.Puller, out UnitState? puller) && puller.Gathering == null;
            cart.MostSpeed = isPulledByFighter && LearnedEffect<TakeCarts>(cart.Side) is TakeCarts rule ? fleet.Rules.Speed * rule.SpeedPercent / 100f : float.PositiveInfinity;
            if (_tick % TickRate.TicksPerSecond == 0)
            {
                Fog.Reveal(taken.From, cart.Id, TakenCartShownSeconds);
            }
        }
    }

    /// <summary>How much a raider of <paramref name="side"/> takes at <paramref name="building"/> at once, when it is <paramref name="usual"/> elsewhere.</summary>
    private int ArmfulAt(BuildingState building, SideId side, int usual) =>
        Definitions.GetBuilding(building.Definition).Shelf != null && LearnedEffect<TakeCarts>(side) is TakeCarts rule ? SimMath.Max(usual, rule.ShelfArmful) : usual;
}
