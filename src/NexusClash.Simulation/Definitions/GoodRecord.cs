namespace NexusClash.Simulation.Definitions;

/// <summary>A Good's gameplay values.</summary>
public sealed record GoodRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The Yield a new Deposit of this Good holds before the Deposit yield Match setting; 0 for Goods without Deposits.</summary>
    public int DepositYield { get; init; }

    /// <summary>What becomes of its Deposits in a Match mode where they grow (<see cref="MatchModeRecord.DepositGrowth"/>).</summary>
    public DepositKind DepositKind { get; init; }

    /// <summary>How much one of it adds to the Hoard of a Side whose Faction has one (<see cref="HoardRecord"/>).</summary>
    public int HoardWeight { get; init; } = 1;
}
