using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Orders about lines, Carts, Cart Yards, keeps and signs. A line may be drawn before there is a road or a Cart for it: it waits, and its
/// Carts say what is missing.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitCartOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (_fleet is not CartFleet fleet)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder, order.Units.Count);
        }

        EntityId created = EntityId.None;
        OrderRejection rejection = order.Kind switch
        {
            MatchOrderKind.DrawLine => DrawLine(fleet, issuer, order, out created),
            MatchOrderKind.SetLineCarts or MatchOrderKind.SetLineReturn or MatchOrderKind.SetLineGood or MatchOrderKind.RemoveLine => ChangeLine(fleet, issuer, order),
            MatchOrderKind.SetConvoy => SetConvoy(fleet, issuer, order),
            MatchOrderKind.EscortConvoy => EscortConvoy(fleet, issuer, order),
            MatchOrderKind.SetKeep => SetKeep(fleet, issuer, order),
            MatchOrderKind.SetRightOfWay => SetRightOfWay(fleet, issuer, order),
            MatchOrderKind.SetCartQueue => SetCartQueue(fleet, issuer, order),
            MatchOrderKind.PullCart => PullCart(fleet, issuer, order),
            _ => OrderRejection.InvalidOrder,
        };
        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, created, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
    }

    private OrderRejection DrawLine(CartFleet fleet, SideId issuer, MatchOrder order, out EntityId created)
    {
        created = EntityId.None;
        EntityId to = new(order.Value);
        OrderRejection rejection = ValidateLineEnd(issuer, order.Target);
        rejection = rejection == OrderRejection.None ? ValidateLineEnd(issuer, to) : rejection;
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (order.Target == to)
        {
            return OrderRejection.SameLineEnds;
        }

        if (order.Definition is not DefinitionId good || !Definitions.HasGood(good))
        {
            return OrderRejection.InvalidOrder;
        }

        if (HasLine(fleet, issuer, order.Target, to, good))
        {
            return OrderRejection.LineIsThere;
        }

        int count = 0;
        foreach (CartLine line in fleet.Lines)
        {
            count += line.Side == issuer ? 1 : 0;
        }

        if (count >= fleet.Rules.MaxLines)
        {
            return OrderRejection.TooManyLines;
        }

        created = AllocateId();
        fleet.Add(new CartLine(created, issuer, order.Target, to, good, wanted: 1));
        return OrderRejection.None;
    }

    private static bool HasLine(CartFleet fleet, SideId side, EntityId from, EntityId to, DefinitionId good)
    {
        foreach (CartLine line in fleet.Lines)
        {
            if (line.Side == side && line.From == from && line.To == to && line.Good == good)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Draws a line for <paramref name="side"/> without asking whether it may: how a test or a screenshot stages one.</summary>
    public EntityId AddLine(SideId side, EntityId from, EntityId to, DefinitionId good, DefinitionId? back, int carts)
    {
        CartFleet fleet = _fleet ?? throw new System.InvalidOperationException("No Carts in this Match mode.");
        CartLine line = new(AllocateId(), side, from, to, good, carts) { ReturnGood = back };
        fleet.Add(line);
        return line.Id;
    }

    private OrderRejection ValidateLineEnd(SideId issuer, EntityId id)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, id, out BuildingState? building);
        return rejection != OrderRejection.None ? rejection
            : building is not { IsUnderConstruction: false } || _stores?.At(id)?.Depot == null ? OrderRejection.NotADepot
            : OrderRejection.None;
    }

    private OrderRejection ChangeLine(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        // Another Side's line is answered as an id nothing has: nobody learns of it.
        if (fleet.LineOf(order.Target) is not CartLine line || line.Side != issuer)
        {
            return OrderRejection.NoSuchLine;
        }

        switch (order.Kind)
        {
            case MatchOrderKind.RemoveLine:
                fleet.Remove(line);
                return OrderRejection.None;
            case MatchOrderKind.SetLineCarts when order.Value < 0 || order.Value > fleet.Rules.MaxPerSide:
                return OrderRejection.InvalidOrder;
            case MatchOrderKind.SetLineCarts when line.IsConvoy && order.Value > fleet.Rules.Convoy?.MaxCarts:
                return OrderRejection.ConvoyTooLong;
            case MatchOrderKind.SetLineReturn when order.Definition is DefinitionId good && (!Definitions.HasGood(good) || good == line.Good):
                return OrderRejection.InvalidOrder;
            case MatchOrderKind.SetLineGood when order.Definition is not DefinitionId other || !Definitions.HasGood(other) || other == line.ReturnGood:
                return OrderRejection.InvalidOrder;
            case MatchOrderKind.SetLineGood when order.Definition == line.Good:
            case MatchOrderKind.SetLineCarts when order.Value == line.Wanted:
            case MatchOrderKind.SetLineReturn when order.Definition == line.ReturnGood:
                return OrderRejection.AlreadySet;
            case MatchOrderKind.SetLineGood when order.Definition is DefinitionId wanted && HasLine(fleet, issuer, line.From, line.To, wanted):
                return OrderRejection.LineIsThere;
            case MatchOrderKind.SetLineGood when order.Definition is DefinitionId wanted:
                line.Good = wanted;
                return OrderRejection.None;
            case MatchOrderKind.SetLineCarts:
                line.Wanted = order.Value;
                return OrderRejection.None;
            default:
                line.ReturnGood = order.Definition;
                return OrderRejection.None;
        }
    }

    private OrderRejection SetKeep(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateLineEnd(issuer, order.Target);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (fleet.Stores.At(order.Target) is not { Depot: GoodsStore store } depot || order.Definition is not DefinitionId good || !Definitions.HasGood(good) || order.Value < 0 || order.Value > store.Room)
        {
            return OrderRejection.InvalidOrder;
        }

        int index = fleet.Stores.IndexOf(good);
        if (depot.KeepOf(index) == order.Value)
        {
            return OrderRejection.AlreadySet;
        }

        depot.SetKeep(index, order.Value, fleet.Stores.Goods.Count);
        return OrderRejection.None;
    }

    /// <summary>A sign says which way goes first over a crossing; anyone who sees it may put one up or take it down, as anyone may drive there.</summary>
    private OrderRejection SetRightOfWay(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        if (!fleet.Roads.Contains(order.Placement.GridX, order.Placement.GridZ) || order.Value is < 0 or > 2)
        {
            return OrderRejection.InvalidOrder;
        }

        int cell = fleet.Roads.IndexOf(order.Placement.GridX, order.Placement.GridZ);
        if ((Fog.Enabled && !Fog.IsVisible(issuer, fleet.Roads.CenterOf(cell))) || !fleet.Roads.IsJunction(cell))
        {
            return OrderRejection.NoCrossingThere;
        }

        RoadSides axis = order.RightOfWay;
        if (fleet.Traffic.PriorityAt(cell) == axis)
        {
            return OrderRejection.AlreadySet;
        }

        fleet.SetSign(cell, axis);
        return OrderRejection.None;
    }

    private OrderRejection SetCartQueue(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        if (fleet.YardOf(order.Target) is not CartYardState yard)
        {
            return OrderRejection.NotACartYard;
        }

        if (order.Value < 0)
        {
            return OrderRejection.InvalidOrder;
        }

        if (order.Value == yard.Wanted)
        {
            return OrderRejection.AlreadySet;
        }

        if (order.Value > yard.Wanted && fleet.CountOf(issuer, OwnerOfBuilding) - yard.Wanted + order.Value > fleet.Rules.MaxPerSide)
        {
            return OrderRejection.TooManyCarts;
        }

        yard.Wanted = order.Value;
        SizeTrays(building);
        return OrderRejection.None;
    }

    private OrderRejection PullCart(CartFleet fleet, SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (fleet.Find(order.Target) is not CartState cart || !Fog.IsVisibleTo(issuer, cart.Id))
        {
            return OrderRejection.InvalidTarget;
        }

        if (cart.Side != issuer)
        {
            return OrderRejection.NotOwned;
        }

        if (HasBeast(cart.Id))
        {
            return OrderRejection.AlreadySet;
        }

        UnitState? nearest = null;
        foreach (UnitState unit in units)
        {
            if (CanPull(unit) && (nearest == null || Movement.UnitMover.FlatDistance(unit.Position, cart.Position) < Movement.UnitMover.FlatDistance(nearest.Position, cart.Position)))
            {
                nearest = unit;
            }
        }

        if (nearest == null)
        {
            return OrderRejection.CannotPull;
        }

        if (nearest.Id == cart.Puller)
        {
            return OrderRejection.AlreadySet;
        }

        ClearOrders(nearest);
        nearest.Queue.Clear();
        Harness(fleet, cart, nearest);
        return OrderRejection.None;
    }
}
