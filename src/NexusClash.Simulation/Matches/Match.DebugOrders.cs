using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The debug menu's tools as orders: spawning a Robot, exploring the Map and adding Goods change
/// hashed state, so they go through the order path a Replay records. The game gives them only when
/// no human Guest plays.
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
            MatchOrderKind.DebugSpawnRobot => DebugSpawnRobot(issuer, order, out created),
            MatchOrderKind.DebugExploreMap => DebugExploreMap(issuer),
            _ => DebugAddGoods(issuer, order.Value),
        };

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, created, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    private OrderRejection DebugSpawnRobot(SideId issuer, MatchOrder order, out EntityId created)
    {
        created = EntityId.None;
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out _);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (order.Definition is not DefinitionId robot || !Definitions.HasRobot(robot))
        {
            return OrderRejection.InvalidRobotType;
        }

        if (!TryFindSpawnPoint(order.Target, allowFallback: false, out Vector3 position, out float yaw))
        {
            return OrderRejection.NoSpawnRoom;
        }

        created = SpawnRobot(issuer, robot, position, yaw);
        return OrderRejection.None;
    }

    private OrderRejection DebugExploreMap(SideId issuer)
    {
        Fog.ExploreAll(issuer);
        return OrderRejection.None;
    }

    private OrderRejection DebugAddGoods(SideId issuer, int amount)
    {
        if (amount <= 0 || amount > MaxDebugGoods)
        {
            return OrderRejection.InvalidOrder;
        }

        Goods.Deposit(issuer, GoodsContext.SideWide, new GoodAmounts(amount, amount, amount, amount, amount));
        return OrderRejection.None;
    }
}
