namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A gate in a building: the middle of its footprint stays open ground, from front to back, and a beam across it keeps enemies out while it is shut. Its own Side, allies and
/// what is neutral pass either way. It is shut only while its crew is in or it needs none.
/// </summary>
public sealed record GateRecord
{
    /// <summary>How wide the way through is, in metres.</summary>
    public float PassWidth { get; init; }

    /// <summary>How long a Cart waits before the shut beam until it is up, in seconds.</summary>
    public float CartSeconds { get; init; }

    /// <summary>How far around the way through no enemy may be for the beam to come down, in metres.</summary>
    public float ClearRoom { get; init; }
}
