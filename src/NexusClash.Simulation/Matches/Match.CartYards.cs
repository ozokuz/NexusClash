using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Matches;

/// <summary>Which Carts drive on which lines, and what the Cart Yards make. Both look every now and then, not each tick.</summary>
public sealed partial class Match
{
    private void TickLines(CartFleet fleet)
    {
        if (_tick % SimMath.Max(1, (long)(fleet.Rules.CycleSeconds * TickRate.TicksPerSecond)) == 0)
        {
            foreach (CartLine line in fleet.Lines)
            {
                line.BeginCycle();
            }
        }

        if (_tick % CartLookTicks != 0)
        {
            return;
        }

        fleet.ForgetWaits(_tick);
        foreach (CartLine line in fleet.Lines)
        {
            int count = fleet.CountOn(line);
            for (; count > line.Wanted && TakeOff(fleet, line); count--)
            {
            }

            for (; count < line.Wanted && NearestFreeCart(fleet, line) is CartState cart; count++)
            {
                cart.Line = line.Id;
                cart.LookAgainAt = _tick;
            }
        }
    }

    /// <summary>Takes one Cart off <paramref name="line"/>: an empty one before one that still has Goods to bring in.</summary>
    private static bool TakeOff(CartFleet fleet, CartLine line)
    {
        CartState? chosen = null;
        foreach (CartState cart in fleet.Carts)
        {
            if (cart.Line == line.Id && (chosen == null || (chosen.Load != null && cart.Load == null)))
            {
                chosen = cart;
            }
        }

        if (chosen != null)
        {
            chosen.Line = EntityId.None;
        }

        return chosen != null;
    }

    private CartState? NearestFreeCart(CartFleet fleet, CartLine line)
    {
        CartState? nearest = null;
        float closest = float.PositiveInfinity;
        System.Numerics.Vector3 start = _buildingsById[line.From].Position;
        foreach (CartState cart in fleet.Carts)
        {
            if (cart.Side == line.Side && cart.Line.IsNone && !cart.IsBroken && UnitMover.FlatDistance(cart.Position, start) is float distance && distance < closest)
            {
                (nearest, closest) = (cart, distance);
            }
        }

        return nearest;
    }

    private void TickYards(CartFleet fleet)
    {
        foreach ((EntityId id, CartYardState yard) in fleet.Yards)
        {
            BuildingState building = _buildingsById[id];
            if (!building.IsOperational)
            {
                continue;
            }

            if (!yard.IsBuilding && yard.Wanted > 0 && _tick % CartLookTicks == 0
                && Goods.TryCharge(building.Side, new GoodsContext(id, building.Position), fleet.Rules.Price))
            {
                yard.IsBuilding = true;
                yard.Elapsed = 0f;
                yard.Wanted--;
                SizeTrays(building);
            }

            if (!yard.IsBuilding)
            {
                continue;
            }

            yard.Elapsed += TickRate.TickSeconds;
            if (yard.Elapsed >= fleet.Rules.BuildSeconds)
            {
                yard.IsBuilding = false;
                AddCart(building.Side, id);
            }
        }
    }

    /// <summary>How much of <paramref name="good"/> <paramref name="building"/> has to have to mend a Cart: nothing but for a Cart Yard while one of its Side is broken.</summary>
    private int MendsWith(EntityId building, int good)
    {
        if (_fleet is not CartFleet fleet || fleet.YardOf(building) == null)
        {
            return 0;
        }

        SideId side = _buildingsById[building].Side;
        foreach (CartState cart in fleet.Carts)
        {
            if (cart.Side == side && cart.IsBroken && cart.RepairLeft <= 0f)
            {
                return fleet.Rules.RepairPrice[fleet.Stores.Goods[good]];
            }
        }

        return 0;
    }

    /// <summary>What a Cart Yard wants in its In-tray: for the Carts it still has to make, as many as its trays are set to, and for mending one.</summary>
    private IEnumerable<GoodAmount> CartYardNeeds(EntityId building, int batches)
    {
        if (_fleet?.YardOf(building) is not CartYardState yard)
        {
            return [];
        }

        List<GoodAmount> needs = [.. _fleet.Rules.RepairPrice];
        for (int i = 0; i < SimMath.Min(batches, yard.Wanted); i++)
        {
            needs.AddRange(_fleet.Rules.Price);
        }

        return needs;
    }
}
