using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// What an order did. <see cref="Rejection"/> is <see cref="OrderRejection.None"/> when every part
/// took it; otherwise the reason the last refusing Robot (or the order itself) gave. An order that
/// some of its Robots took is <see cref="Applied"/> even with a rejection.
/// </summary>
/// <param name="Tag">The order's tag.</param>
/// <param name="Kind">The order's kind.</param>
/// <param name="Rejection">Why the order, or some of its Robots, refused.</param>
/// <param name="Created">The entity the order made (a Construction site); <see cref="EntityId.None"/> otherwise.</param>
/// <param name="Accepted">How many Robots (or buildings) took it.</param>
/// <param name="Refused">How many Robots refused it.</param>
public readonly record struct OrderOutcome(
    OrderTag Tag, MatchOrderKind Kind, OrderRejection Rejection, EntityId Created = default, int Accepted = 0, int Refused = 0)
{
    /// <summary>True when the order changed the match, so a Replay logs it.</summary>
    public bool Applied => Accepted > 0;

    /// <summary>True when the order was applied with nothing refused.</summary>
    public bool Succeeded => Applied && Rejection == OrderRejection.None;

    public static OrderOutcome Refuse(OrderTag tag, MatchOrderKind kind, OrderRejection rejection, int refused = 0) =>
        new(tag, kind, rejection, EntityId.None, 0, refused);
}
