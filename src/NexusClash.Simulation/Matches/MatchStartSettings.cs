using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Match settings a <see cref="Match"/> starts from: the Format, the Map seed (which seeds the
/// match RNG), the Map generated from them, and the Deposit yield multiplier.
/// </summary>
/// <param name="Format">How many Sides the match has and how they form Teams.</param>
/// <param name="MapSeed">The Map seed; the match RNG starts from it.</param>
public sealed record MatchStartSettings(MatchFormat Format, int MapSeed)
{
    /// <summary>The generated Map the match is played on; its Clusters give the Deposits. None in some tests.</summary>
    public GeneratedMap? Map { get; init; }

    /// <summary>How much of each Good's Deposit yield a Deposit holds (the Deposit yield Match setting).</summary>
    public float DepositYieldMultiplier { get; init; } = 1f;
}
