using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Robots;

/// <summary>
/// One Order waiting in a Robot's <see cref="RobotOrderQueue"/>: what to do (<see cref="Kind"/>),
/// where (<see cref="Point"/>, for a move) and to what (<see cref="Target"/>, by entity id, for an
/// attack, a Station, a Construction site or a Munitions Factory).
/// </summary>
public readonly record struct QueuedOrder(RobotOrderKind Kind, Vector3 Point, EntityId Target, float StoppingDistance)
{
    /// <summary>True for an Order that never ends by itself (Assign to Station): it can only be a queue's last entry.</summary>
    public bool IsLooping => Kind == RobotOrderKind.AssignWorker;
}
