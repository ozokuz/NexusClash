using NexusClash.Entities.Units;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Which Order kinds can join an Order queue, and whether a Unit has the ability each needs: a local UI hint
/// the player's input reads before giving an order (a LAN Guest has no match to ask). The match
/// checks queued orders itself.
/// </summary>
public static class QueueableOrders
{
    public const string NotQueueableRefusal = OrderRejectionText.NotQueueable;

    /// <summary>True for an Order kind that can be queued at all.</summary>
    public static bool IsQueueable(MatchOrderKind kind) => kind is MatchOrderKind.Move or MatchOrderKind.AttackMove
        or MatchOrderKind.Attack or MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo
        or MatchOrderKind.Rearm or MatchOrderKind.GatherPile or MatchOrderKind.Steal or MatchOrderKind.Carry or MatchOrderKind.Clear or MatchOrderKind.TakeApart;

    /// <summary>Whether a Unit of <paramref name="definition"/> can take a queued Order of <paramref name="kind"/>, and why not. A fighter <paramref name="raids"/> in a Match mode where Goods lie in stores, and one that <paramref name="hasPack"/> Rearms without a Magazine too.</summary>
    public static bool CanTake(UnitDefinition? definition, MatchOrderKind kind, out string reason, bool raids = false, bool hasPack = false)
    {
        reason = kind switch
        {
            MatchOrderKind.Move or MatchOrderKind.AttackMove => string.Empty,
            MatchOrderKind.Attack => definition is { HasWeapon: true } ? string.Empty : OrderRejectionText.CannotAttack,
            MatchOrderKind.Steal or MatchOrderKind.GatherPile or MatchOrderKind.DeliverCargo when raids => string.Empty,
            MatchOrderKind.Steal => definition is { CanSteal: true } ? string.Empty : OrderRejectionText.CannotSteal,
            MatchOrderKind.DeliverCargo when definition is { CanSteal: true } => string.Empty,
            MatchOrderKind.AssignWorker or MatchOrderKind.DeliverCargo or MatchOrderKind.GatherPile
                => definition is { CanGather: true } ? string.Empty : OrderRejectionText.CannotGather,
            MatchOrderKind.Carry => definition is { CanGather: true } ? string.Empty : OrderRejectionText.CannotCarry,
            MatchOrderKind.Clear or MatchOrderKind.TakeApart when definition is { CanGather: true } => string.Empty,
            MatchOrderKind.Build or MatchOrderKind.Clear or MatchOrderKind.TakeApart => definition is { CanBuild: true } ? string.Empty : OrderRejectionText.CannotBuild,
            MatchOrderKind.Rearm => hasPack || definition is { HasMagazine: true } ? string.Empty : OrderRejectionText.CannotRearm,
            _ => NotQueueableRefusal,
        };
        return reason.Length == 0;
    }
}
