namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How a Unit steals: after <paramref name="Seconds"/> beside an enemy building without being hit it takes up to
/// <paramref name="Amount"/> of what that building deals in. At most <paramref name="ThievesPerBuilding"/> Units rob one building at once.
/// </summary>
public sealed record StealingRecord(int Amount, float Seconds, int ThievesPerBuilding);
