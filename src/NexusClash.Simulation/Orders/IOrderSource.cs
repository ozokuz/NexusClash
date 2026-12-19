using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// Something that gives orders inside the tick, such as a Bot or a Replay's recorded orders. The
/// runner asks every source in turn in each order phase; a source submits through the sink and
/// gets each outcome back at once.
/// </summary>
public interface IOrderSource
{
    /// <summary>Submits this source's orders for <paramref name="phase"/> of the tick <paramref name="match"/> is about to run or is running.</summary>
    void Produce(Match match, MatchOrderPhase phase, IOrderSink sink);
}

/// <summary>Where an <see cref="IOrderSource"/> submits its orders; every order is checked and applied at once.</summary>
public interface IOrderSink
{
    /// <summary>Submits <paramref name="order"/> as <paramref name="issuer"/>'s and returns its outcome.</summary>
    OrderOutcome Submit(SideId issuer, MatchOrder order);
}

/// <summary>An order from outside the tick (a player or a LAN Guest), submitted between ticks.</summary>
/// <param name="Issuer">The Side giving the order.</param>
/// <param name="Order">The order.</param>
/// <param name="Tag">The tag its outcome carries back.</param>
public readonly record struct SubmittedOrder(SideId Issuer, MatchOrder Order, OrderTag Tag = default);
