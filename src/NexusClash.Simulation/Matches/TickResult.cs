namespace NexusClash.Simulation.Matches;

/// <summary>What one <see cref="Match.AdvanceTick"/> did. Orders, outcomes and tick events join it as they move into the match.</summary>
/// <param name="Tick">The tick that ran: <see cref="Match.Tick"/> before the call.</param>
public sealed record TickResult(long Tick);
