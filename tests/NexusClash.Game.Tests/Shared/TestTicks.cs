using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Shared;

/// <summary>Runs a test's match through its one tick path: orders given apply on the next tick.</summary>
internal static class TestTicks
{
    /// <summary>Runs about <paramref name="seconds"/> of ticks (at least one).</summary>
    public static void RunSeconds(MatchController match, float seconds) =>
        match.RunTicks(Math.Max(1, (int)Math.Round(seconds / TickRate.TickSeconds)));

    /// <summary>
    /// Runs the tick that applies the orders just given and returns the outcome of the last one the
    /// controller tagged (Bots' orders carry no tag).
    /// </summary>
    public static OrderOutcome ApplyOrders(MatchController match)
    {
        match.RunTicks(1);
        IReadOnlyList<OrderOutcome> outcomes = match.LastTick!.Outcomes;
        for (int i = outcomes.Count - 1; i >= 0; i--)
        {
            if (outcomes[i].Tag != default)
            {
                return outcomes[i];
            }
        }

        throw new InvalidOperationException("No order was answered on this tick.");
    }
}
