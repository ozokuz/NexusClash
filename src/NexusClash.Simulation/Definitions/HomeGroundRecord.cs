namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What a Unit gets on its home ground: while a finished building of its own Side is within <see cref="Radius"/>
/// of it, it deals and takes damage by these factors. Several buildings do no more than one.
/// </summary>
public sealed record HomeGroundRecord
{
    /// <summary>How near the edge of a building must be, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>What the damage it deals is multiplied by.</summary>
    public float DamageFactor { get; init; } = 1f;

    /// <summary>What the damage it takes is multiplied by.</summary>
    public float DamageTakenFactor { get; init; } = 1f;
}
