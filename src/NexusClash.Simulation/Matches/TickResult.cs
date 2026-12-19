using System.Collections.Generic;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What one <see cref="Match.AdvanceTick"/> closed: the orders applied since the previous one
/// (between ticks and in the Bot step, what a Replay logs), the outcome of every order submitted,
/// and the tick's events.
/// </summary>
/// <param name="Tick">The tick that ran: <see cref="Match.Tick"/> before the call.</param>
/// <param name="Applied">The orders applied, in the order they were applied.</param>
/// <param name="Outcomes">The outcome of every order submitted, refused ones included.</param>
/// <param name="Events">The tick's events, those the game already took included.</param>
public sealed record TickResult(
    long Tick,
    IReadOnlyList<AppliedOrder> Applied,
    IReadOnlyList<OrderOutcome> Outcomes,
    IReadOnlyList<TickEvent> Events);
