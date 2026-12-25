namespace NexusClash.Simulation;

/// <summary>
/// Identifies one Team: the Sides allied in a match. Its <see cref="Index"/> counts Teams in Seat
/// order, so the Team holding Seat 1 is Team 0.
/// </summary>
public readonly record struct TeamId(int Index)
{
    /// <summary>What <see cref="SideId.Neutral"/> has for a Team: no Side is on it.</summary>
    public static TeamId Neutral => new(-1);
}
