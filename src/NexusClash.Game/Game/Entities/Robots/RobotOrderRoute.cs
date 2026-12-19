using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Entities.Robots;

/// <summary>One point on a Robot's route: the kind of Order and where it leads.</summary>
public readonly record struct OrderPoint(MatchOrderKind Kind, Vector3 Point);

/// <summary>
/// Where a Robot's Orders lead, for the Path markers (local UI, never an Order): its current
/// Order's point, where it is walking now, and each queued Order's point. A LAN Guest gets this
/// for its own Robots in the Host's snapshot, since it has neither their Order queue nor their path.
/// </summary>
public sealed record RobotOrderRoute(OrderPoint? Current, Vector3? Destination, IReadOnlyList<OrderPoint> Queued)
{
    /// <summary>A Robot with no Order and nothing queued.</summary>
    public static RobotOrderRoute None { get; } = new(null, null, []);

    public bool IsEmpty => Current == null && Destination == null && Queued.Count == 0;
}
