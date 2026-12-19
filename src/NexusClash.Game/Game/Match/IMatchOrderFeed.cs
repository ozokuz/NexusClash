using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Match;

/// <summary>
/// Feeds recorded orders into a match played anew (a Replay, ADR 0009): those given between ticks
/// at the start of the next tick, and the Bots' in the tick's Bot step.
/// </summary>
public interface IMatchOrderFeed
{
    /// <summary>The Sides that knew the enemy starting HQs in the recorded match; the match is built with these.</summary>
    IReadOnlyList<SideId> SidesKnowingEnemyHqs { get; }

    /// <summary>Applies, with <see cref="MatchController.ApplyOrder"/>, the orders given after <see cref="MatchController.CurrentTick"/> ticks in <paramref name="phase"/>.</summary>
    void FeedOrders(MatchController match, MatchOrderPhase phase);
}
