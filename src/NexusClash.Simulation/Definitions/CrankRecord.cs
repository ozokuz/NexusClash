namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What Cranking a building does while its player has it on: it works faster, doesn't heal and wears itself
/// down, and explodes when it has no HP left, which hurts everyone near it, its own Side too.
/// </summary>
public sealed record CrankRecord
{
    /// <summary>How fast it works, as a share of the rate it would work at.</summary>
    public float WorkFactor { get; init; } = 1f;

    /// <summary>The share of its full HP it loses each second.</summary>
    public float HpShareLostPerSecond { get; init; }

    /// <summary>The damage its explosion does to each Unit and building in <see cref="BlastRadius"/>.</summary>
    public int BlastDamage { get; init; }

    /// <summary>How far from the edge of its footprint the explosion reaches, in metres.</summary>
    public float BlastRadius { get; init; }
}
