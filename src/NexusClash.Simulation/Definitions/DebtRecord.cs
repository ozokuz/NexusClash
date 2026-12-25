namespace NexusClash.Simulation.Definitions;

/// <summary>How far a Side may go below zero Credits by its own choice, and what that costs. It needs a <see cref="WorthRecord"/>, which says what a Side owns.</summary>
public sealed record DebtRecord
{
    /// <summary>The share of its Debt a Side owes on top at each settlement, in thousandths.</summary>
    public int InterestPerMille { get; init; }

    /// <summary>The most Debt a Side can take on, as a share of what it owns besides Credits, in thousandths.</summary>
    public int LimitPerMille { get; init; }

    /// <summary>At the limit, one of this many pieces of each Good that comes in is sold at once.</summary>
    public int SaleOneIn { get; init; }
}
