namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How a Unit steals: after <paramref name="Seconds"/> beside an enemy building without being hit it takes up to
/// <paramref name="Amount"/> of what that building deals in. At most <paramref name="ThievesPerBuilding"/> Units rob one building at once.
/// </summary>
public sealed record StealingRecord(int Amount, float Seconds, int ThievesPerBuilding)
{
    /// <summary>True when it goes back for more until it gets another Order, as thieves do. A raider goes once.</summary>
    public bool GoesBack { get; init; } = true;

    /// <summary>How much of its speed is left while it carries what it took.</summary>
    public float LoadedSpeed { get; init; } = 1f;
}
