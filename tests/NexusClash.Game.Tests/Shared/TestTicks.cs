using System;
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

    /// <summary>Runs the tick that applies the orders just given and returns the last one's outcome.</summary>
    public static OrderOutcome ApplyOrders(MatchController match)
    {
        match.RunTicks(1);
        return match.LastTick!.Outcomes[^1];
    }
}
