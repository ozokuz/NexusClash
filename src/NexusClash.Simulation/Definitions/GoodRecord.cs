namespace NexusClash.Simulation.Definitions;

/// <summary>A Good's gameplay values.</summary>
public sealed record GoodRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The Yield a new Deposit of this Good holds before the Deposit yield Match setting; 0 for Goods without Deposits.</summary>
    public int DepositYield { get; init; }
}
