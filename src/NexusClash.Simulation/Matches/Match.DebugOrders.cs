using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The debug menu's tools as orders: spawning a Unit, destroying a Unit or building, exploring the
/// Map and adding Goods change hashed state, so they go through the order path a Replay records. The
/// game gives them only when no human Guest plays, and never while it plays a Replay back; its
/// staging destroys with them too.
/// </summary>
public sealed partial class Match
{
    /// <summary>The most of each Good one debug order adds.</summary>
    private const int MaxDebugGoods = 100_000;

    private OrderOutcome SubmitDebugOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        EntityId created = EntityId.None;
        OrderRejection rejection = order.Kind switch
        {
            MatchOrderKind.DebugSpawnUnit => DebugSpawnUnit(issuer, order, out created),
            MatchOrderKind.DebugExploreMap => DebugExploreMap(issuer),
            MatchOrderKind.DebugDestroy => DebugDestroy(issuer, order.Target),
            _ => DebugAddGoods(issuer, order.Value, order.Definition),
        };

        return OrderOutcome.Of(tag, order.Kind, rejection, created);
    }

    private OrderRejection DebugSpawnUnit(SideId issuer, MatchOrder order, out EntityId created)
    {
        created = EntityId.None;
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out _);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (order.Definition is not DefinitionId unit || !Definitions.HasUnit(unit))
        {
            return OrderRejection.InvalidUnitType;
        }

        if (Definitions.GetUnit(unit).Hero != null && HeroOf(issuer).IsAlive)
        {
            return OrderRejection.OtherHeroAlive;
        }

        if (!TryFindSpawnPoint(order.Target, allowFallback: false, out Vector3 position, out float yaw))
        {
            return OrderRejection.NoSpawnRoom;
        }

        created = SpawnUnit(issuer, unit, position, yaw);
        return OrderRejection.None;
    }

    /// <summary>
    /// Destroys the issuer's own live Unit or building <paramref name="entity"/> as a fatal hit would:
    /// it dies now and leaves at the tick's removal point with an <see cref="EntityDestroyed"/> event,
    /// and a lost HQ is judged at the end of the Side phase. Any other id gets the same answer, whatever
    /// the issuer sees, so the order tells nothing of the fog.
    /// </summary>
    private OrderRejection DebugDestroy(SideId issuer, EntityId entity)
    {
        if (_unitsById.TryGetValue(entity, out UnitState? unit) && unit.IsAlive && unit.Side == issuer)
        {
            DamageUnit(entity, unit.Hp);
            return OrderRejection.None;
        }

        if (_buildingsById.TryGetValue(entity, out BuildingState? building) && building.IsAlive && building.Side == issuer)
        {
            DamageBuilding(entity, building.Hp);
            return OrderRejection.None;
        }

        if (_fleet is Carts.CartFleet fleet && fleet.Find(entity) is Carts.CartState cart && cart.Side == issuer)
        {
            LoseCart(fleet, cart);
            return OrderRejection.None;
        }

        return OrderRejection.InvalidOrder;
    }

    private OrderRejection DebugExploreMap(SideId issuer)
    {
        Fog.ExploreAll(issuer);
        return OrderRejection.None;
    }

    private OrderRejection DebugAddGoods(SideId issuer, int amount, DefinitionId? only)
    {
        if (amount <= 0 || amount > MaxDebugGoods)
        {
            return OrderRejection.InvalidOrder;
        }

        bool added = false;
        foreach (GoodRecord good in Definitions.Goods)
        {
            if (only == null || good.Id == only)
            {
                Goods.Deposit(issuer, GoodsContext.SideWide, good.Id, amount);
                added = true;
            }
        }

        return added ? OrderRejection.None : OrderRejection.InvalidOrder;
    }
}
