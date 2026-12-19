using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The Order queue: an order given with Shift joins each Robot's queue (a Robot with nothing to do
/// starts it at once). It is submitted like any other order; the Orders a Robot later takes off its
/// own queue follow inside the match and are never submitted again.
/// </summary>
public static partial class RobotCommandService
{
    public const string QueueAfterLoopingOrderRefusal = OrderRejectionText.QueueAfterLoopingOrder;

    /// <summary>Appends an Order of <paramref name="kind"/> to each of <paramref name="robots"/>' Order queues, as one queued order.</summary>
    public static QueueOrderResult EnqueueOrder(
        IReadOnlyList<Robot>? robots,
        MatchOrderKind kind,
        SideEntity? target,
        Vector3 point,
        MatchController? match = null,
        float spacing = -1f,
        float? stoppingDistance = null)
    {
        OrderSummary summary = Submit(
            robots, match, target as Building,
            list => MatchOrders.Queued(kind, list, target, point, spacing, stoppingDistance ?? MoveStoppingDistanceOf(match, list)),
            queued: true);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
