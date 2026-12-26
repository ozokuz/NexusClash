namespace NexusClash.Simulation.Carts;

/// <summary>How long the last Carts of one Side stood in line for a crossing.</summary>
/// <param name="Seconds">A mean that the newest ones count most in.</param>
/// <param name="LastTick">When the last one came through.</param>
internal readonly record struct CrossingWait(float Seconds, long LastTick);
