namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Depot that all buildings close around it use as if it were a Stockpile: what they lack is there at once, and what they make goes in at once, so nobody hauls between them. It takes no
/// haulers for that. What is farther away gets nothing from it but by Cart.
/// </summary>
public sealed record SharingRecord
{
    /// <summary>How close a building has to stand, in metres between the middles. Within that no other Depot serves it.</summary>
    public float Reach { get; init; }

    /// <summary>What part of what it holds is left on the ground when it is destroyed, in place of what other buildings leave; 0 when all of it burns.</summary>
    public float CrateShare { get; init; }
}
