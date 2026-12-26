namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A building whose crew strikes the ground and listens for what lies under it: Deposits that nobody sees. Each strike hears farther, and everybody in the match hears it. The crew
/// can then dig one open.
/// </summary>
public sealed record SounderRecord
{
    /// <summary>How many strikes it makes in one place.</summary>
    public int Strikes { get; init; }

    /// <summary>How long a full crew takes for each.</summary>
    public int StrikeSeconds { get; init; }

    /// <summary>How much farther each strike hears than the one before, in metres.</summary>
    public float ReachPerStrike { get; init; }

    /// <summary>How long a full crew takes to dig a Deposit open.</summary>
    public int DigSeconds { get; init; }

    /// <summary>There is one place for a buried Deposit in each square of so many metres.</summary>
    public int CellMetres { get; init; }

    /// <summary>How many of those places have one, in percent.</summary>
    public int ChancePercent { get; init; }

    /// <summary>How much each holds, as a share of what the Deposits of its Good hold that the match began with.</summary>
    public float YieldShare { get; init; }

    /// <summary>To what the place of a strike is rounded for everybody but its own Team, in metres.</summary>
    public float HeardWithin { get; init; }
}
