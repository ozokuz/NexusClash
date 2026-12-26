using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// What an order did. <see cref="Rejection"/> is <see cref="OrderRejection.None"/> when every part
/// took it; otherwise the reason the last refusing Unit (or the order itself) gave. An order that
/// some of its Units took is <see cref="Applied"/> even with a rejection.
/// </summary>
/// <param name="Tag">The order's tag.</param>
/// <param name="Kind">The order's kind.</param>
/// <param name="Rejection">Why the order, or some of its Units, refused.</param>
/// <param name="Created">The entity the order made (a Construction site); <see cref="EntityId.None"/> otherwise.</param>
/// <param name="Accepted">How many Units (or buildings) took it.</param>
/// <param name="Refused">How many Units refused it.</param>
public readonly record struct OrderOutcome(
    OrderTag Tag, MatchOrderKind Kind, OrderRejection Rejection, EntityId Created = default, int Accepted = 0, int Refused = 0)
{
    /// <summary>What a trade by hand really cost or brought in all; 0 for any other Order.</summary>
    public Economy.Credits Sum { get; init; }

    /// <summary>True when the order changed the match, so a Replay logs it.</summary>
    public bool Applied => Accepted > 0;

    /// <summary>True when the order was applied with nothing refused.</summary>
    public bool Succeeded => Applied && Rejection == OrderRejection.None;

    /// <summary>The answer to an Order that one thing takes or refuses as a whole: taken with <see cref="OrderRejection.None"/>, refused with any other.</summary>
    /// <param name="refused">How many Units it named, for a refusal.</param>
    public static OrderOutcome Of(OrderTag tag, MatchOrderKind kind, OrderRejection rejection, EntityId created = default, int refused = 0) =>
        rejection == OrderRejection.None ? new(tag, kind, rejection, created, Accepted: 1) : Refuse(tag, kind, rejection, refused);

    public static OrderOutcome Refuse(OrderTag tag, MatchOrderKind kind, OrderRejection rejection, int refused = 0) =>
        new(tag, kind, rejection, EntityId.None, 0, refused);
}
