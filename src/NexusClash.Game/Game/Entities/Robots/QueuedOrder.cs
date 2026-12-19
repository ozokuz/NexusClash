using Godot;
using NexusClash.Match;

namespace NexusClash.Entities.Robots;

/// <summary>
/// One Order waiting in a Robot's <see cref="RobotOrderQueue"/>: what to do (<see cref="Kind"/>),
/// where (<see cref="Point"/>, for a move) and to what (<see cref="Target"/>, for an attack, a
/// Station, a Construction site or a Munitions Factory).
/// </summary>
public readonly record struct QueuedOrder(MatchOrderKind Kind, Vector3 Point, SideEntity? Target, float StoppingDistance)
{
    /// <summary>True for an Order that never ends by itself (Assign to Station): it can only be a queue's last entry.</summary>
    public bool IsLooping => Kind == MatchOrderKind.AssignWorker;
}
