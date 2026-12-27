using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The Order queue: an order given with <see cref="Player.GameActions.AddModifier"/> joins each Unit's queue (a Unit with nothing to do
/// starts it at once). It is submitted like any other order; the Orders a Unit later takes off its
/// own queue follow inside the match and are never submitted again.
/// </summary>
public static partial class UnitCommandService
{
    public const string QueueAfterLoopingOrderRefusal = OrderRejectionText.QueueAfterLoopingOrder;

    /// <summary>Appends an Order of <paramref name="kind"/> to each of <paramref name="units"/>' Order queues, as one queued order.</summary>
    public static QueueOrderResult EnqueueOrder(
        IReadOnlyList<Unit>? units,
        MatchOrderKind kind,
        SideEntity? target,
        Vector3 point,
        MatchController? match = null,
        float spacing = -1f,
        float? stoppingDistance = null)
    {
        OrderSummary summary = Submit(
            units, match, target as Building,
            list => MatchOrders.Queued(kind, list, target, point, spacing, stoppingDistance ?? MoveStoppingDistanceOf(match, list)),
            queued: true);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
