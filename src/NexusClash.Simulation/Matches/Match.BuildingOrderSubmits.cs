using System;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>The checks and application of each order for buildings: placement, factories, Deconstruct and Demolish.</summary>
public sealed partial class Match
{
    private OrderOutcome SubmitPlaceBuilding(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (order.Definition is not DefinitionId definition || !Definitions.HasBuilding(definition))
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidBuildingType);
        }

        if (!order.Placement.Rotation.IsDefined())
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        PlacementRejection placement = PlaceSite(issuer, definition, order.Placement, out EntityId created, order.Units);
        return placement == PlacementRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, created, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, OrderRejections.From(placement));
    }

    private OrderOutcome SubmitFactoryOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        EntityId id = order.Target;
        OrderRejection rejection = ValidateOwnBuilding(issuer, id, out BuildingState? building);
        if (rejection == OrderRejection.None)
        {
            rejection = order.Kind switch
            {
                MatchOrderKind.PauseAutomaticFactory or MatchOrderKind.SwitchRecipe =>
                    building!.AutomaticFactory == null ? OrderRejection.NotAFactory : OrderRejection.None,
                _ when building!.ProductionBuilding == null => OrderRejection.NotAProductionBuilding,
                _ => OrderRejection.None,
            };
        }

        if (rejection == OrderRejection.None && !building!.IsOperational)
        {
            rejection = OrderRejection.NotOperational;
        }

        if (rejection == OrderRejection.None)
        {
            rejection = ApplyFactoryOrder(order, building!);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection ApplyFactoryOrder(MatchOrder order, BuildingState building)
    {
        switch (order.Kind)
        {
            case MatchOrderKind.EnqueueUnit:
                if (order.Definition is not DefinitionId unit || !Definitions.HasUnit(unit))
                {
                    return OrderRejection.InvalidUnitType;
                }

                if (!Definitions.GetBuilding(building.Definition).Produces.Contains(unit))
                {
                    return OrderRejection.UnitNotProducedHere;
                }

                if (MayMake(building.Side, unit, place: building.Position) is { IsAllowed: false } locked)
                {
                    return OrderRejections.Of(locked);
                }

                if (building.ProductionBuilding!.Waiting.Count >= Definitions.Rules.MaxWaitingUnits)
                {
                    return OrderRejection.QueueFull;
                }

                EnqueueUnit(building.Id, unit);
                return OrderRejection.None;
            case MatchOrderKind.CancelWaitingUnit:
                return RemoveWaiting(building.Id, order.Value) ? OrderRejection.None : OrderRejection.InvalidWaitingIndex;
            case MatchOrderKind.SwitchRecipe:
                return SwitchRecipe(building, building.AutomaticFactory!, order.Definition);
            default:
                bool paused = order.Value != 0;
                bool current = order.Kind == MatchOrderKind.PauseProductionBuilding ? building.ProductionBuilding!.IsPaused : building.AutomaticFactory!.IsPaused;
                return current != paused && SetFactoryPaused(building.Id, paused) ? OrderRejection.None : OrderRejection.AlreadySet;
        }
    }

    /// <summary>
    /// Whether <paramref name="issuer"/> may give removal order <paramref name="kind"/> on
    /// <paramref name="building"/> now, without giving it: the reason <see cref="Submit"/> would refuse it with.
    /// </summary>
    public OrderRejection CheckRemoval(SideId issuer, MatchOrderKind kind, EntityId building)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, CraneOf(building), out BuildingState? state);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (kind != MatchOrderKind.CancelDeconstruct && IsHatchShut(state!) && CountInside(building) > 0)
        {
            return OrderRejection.HatchShut;
        }

        return kind switch
        {
            MatchOrderKind.Deconstruct => CanDeconstruct(state!),
            MatchOrderKind.CancelDeconstruct => state!.IsDeconstructing ? OrderRejection.None : OrderRejection.NotDeconstructing,
            MatchOrderKind.Demolish => CanDemolish(state!),
            _ => OrderRejection.InvalidOrder,
        };
    }

    private OrderOutcome SubmitRemoval(SideId issuer, MatchOrder order, OrderTag tag)
    {
        EntityId id = CraneOf(order.Target);
        OrderRejection rejection = CheckRemoval(issuer, order.Kind, id);
        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        switch (order.Kind)
        {
            case MatchOrderKind.Deconstruct:
                BeginDeconstruct(id);
                break;
            case MatchOrderKind.CancelDeconstruct:
                CancelDeconstruct(id);
                break;
            default:
                BuildingState demolished = GetBuilding(id);
                Evacuate(demolished);
                demolished.IsDemolished = true;
                demolished.StopCrank();
                DealDamage(id, demolished.Hp, EntityId.None);
                break;
        }

        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>Whether <paramref name="building"/> may start a Deconstruct now: not already, not under attack, and an HQ only while another finished one stands.</summary>
    private OrderRejection CanDeconstruct(BuildingState building)
    {
        if (building.IsDeconstructing)
        {
            return OrderRejection.AlreadyDeconstructing;
        }

        if (building.UnderAttackRemaining > 0f)
        {
            return OrderRejection.UnderAttack;
        }

        if (building.IsShut)
        {
            return OrderRejection.HqIsClosed;
        }

        return IsHq(building) && !HasAnotherStandingHq(building) ? OrderRejection.HqNeedsAnotherHq
            : HoldsWaste(building) ? OrderRejection.HeapNotEmpty
            : KeptForGuests(building);
    }

    /// <summary>Why <paramref name="building"/> has to stand until guests are done with it; none when nobody else's Goods or people are its business.</summary>
    internal OrderRejection KeptForGuests(BuildingState building) =>
        HoldsGuestGoods(building.Id) ? OrderRejection.HoldsGuestGoods
            : HasRoomsForGuests(building.Id) ? OrderRejection.HasGuests
            : OrderRejection.None;

    private OrderRejection CanDemolish(BuildingState building)
    {
        if (IsHq(building))
        {
            return OrderRejection.CannotDemolishHq;
        }

        return building.UnderAttackRemaining > 0f ? OrderRejection.UnderAttack
            : HoldsWaste(building) ? OrderRejection.HeapNotEmpty
            : KeptForGuests(building);
    }

    /// <summary>True when <paramref name="hq"/>'s Side has another live, finished HQ that is not being Deconstructed.</summary>
    private bool HasAnotherStandingHq(BuildingState hq)
    {
        foreach (BuildingState other in _buildings)
        {
            if (other != hq && other.Side == hq.Side && other.IsAlive && IsHq(other) && !other.IsUnderConstruction && !other.IsDeconstructing)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Has <paramref name="set"/> turn something of the issuer's own building on or off, as the Order's value says.</summary>
    private OrderOutcome SubmitBuildingSwitch(SideId issuer, MatchOrder order, OrderTag tag, Func<BuildingState, bool, OrderRejection> set)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && building != null)
        {
            rejection = set(building, order.Value != 0);
        }

        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <remarks>
    /// Answered from what the issuer's Team knows: a building it doesn't know of is refused as an id
    /// nothing has, and an enemy one it remembers as not owned until it sees it gone, so the answer
    /// never tells what the fog hides.
    /// </remarks>
    private OrderRejection ValidateOwnBuilding(SideId issuer, EntityId id, out BuildingState? building)
    {
        if (!Fog.HasDiscovered(issuer, id))
        {
            building = null;
            return OrderRejection.InvalidTarget;
        }

        return TryGetOwnLiveBuilding(issuer, id, out building) ? OrderRejection.None : OrderRejection.NotOwned;
    }

    private bool TryGetOwnLiveBuilding(SideId issuer, EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BuildingState? building) =>
        _buildingsById.TryGetValue(id, out building) && building.IsAlive && building.Side == issuer;
}
