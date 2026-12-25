namespace NexusClash.Simulation.Definitions;

/// <summary>What counts towards the Worth of a Side: its Credits and its Goods at today's prices as they are, and these.</summary>
public sealed record WorthRecord
{
    /// <summary>What each Claim in use is worth, in whole Credits.</summary>
    public int ClaimCredits { get; init; }

    /// <summary>The share of what its buildings cost, at the normal prices of those Goods, in thousandths.</summary>
    public int BuildingSharePerMille { get; init; }

    /// <summary>How many times its Debt comes off.</summary>
    public int DebtFactor { get; init; }

    /// <summary>How long from one update of every Side's Worth to the next, in seconds.</summary>
    public int UpdateSeconds { get; init; }
}
