using NexusClash.Data;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Which Order kinds can join an Order queue, and which Robot types can take each: the one
/// definition the player's input, the LAN Host and the Order queue share, with their refusals.
/// </summary>
public static class QueueableOrders
{
    public const string NotQueueableRefusal = "That order can't be queued";
    public const string WorkersOnlyRefusal = "Only Workers can take that order";
    public const string CombatRobotsOnlyRefusal = "Only Combat robots can rearm";

    /// <summary>True for an Order kind that can be queued at all.</summary>
    public static bool IsQueueable(MatchOrderKind kind) => kind is MatchOrderKind.Move or MatchOrderKind.AttackMove
        or MatchOrderKind.Attack or MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo
        or MatchOrderKind.Rearm;

    /// <summary>Whether a Robot of <paramref name="type"/> can take a queued Order of <paramref name="kind"/>, and why not.</summary>
    public static bool CanTake(RobotType type, MatchOrderKind kind, out string reason)
    {
        reason = kind switch
        {
            MatchOrderKind.Move or MatchOrderKind.AttackMove or MatchOrderKind.Attack => string.Empty,
            MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo
                => type == RobotType.Worker ? string.Empty : WorkersOnlyRefusal,
            MatchOrderKind.Rearm => type == RobotType.CombatRobot ? string.Empty : CombatRobotsOnlyRefusal,
            _ => NotQueueableRefusal,
        };
        return reason.Length == 0;
    }
}
