using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Orders;

/// <summary>Order helpers: submitting orders by entity id.</summary>
internal static class OrderTestMatches
{
    public static OrderOutcome Submit(Match match, MatchOrderKind kind, SideId side, EntityId[] robots, EntityId target = default, uint tag = 0) =>
        TestMatches.Order(match, side, MatchOrder.ForRobots(kind, side, Ids(robots), target.Value), new OrderTag(tag));

    public static OrderOutcome Move(Match match, SideId side, EntityId[] robots, Vector3 point, MatchOrderKind kind = MatchOrderKind.Move) =>
        TestMatches.Order(match, side, MatchOrder.GroupMove(kind, side, Ids(robots), point, -1f, 0.5f));

    public static OrderOutcome Queue(Match match, MatchOrderKind kind, SideId side, EntityId[] robots, EntityId target = default, Vector3 point = default) =>
        TestMatches.Order(match, side, MatchOrder.ForRobots(kind, side, Ids(robots), target.Value) with
        {
            Point = point,
            StoppingDistance = 0.5f,
            Value = MatchOrder.QueuedFlag,
        });

    public static OrderOutcome OnBuilding(Match match, MatchOrderKind kind, SideId side, EntityId building, int value = 0) =>
        TestMatches.Order(match, side, MatchOrder.ForBuilding(kind, side, building.Value, value));

    public static int[] Ids(EntityId[] robots)
    {
        int[] ids = new int[robots.Length];
        for (int i = 0; i < robots.Length; i++)
        {
            ids[i] = robots[i].Value;
        }

        return ids;
    }
}
