namespace NexusClash.Simulation.Definitions;

/// <summary>A Good's gameplay values.</summary>
public sealed record GoodRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The Yield a new Deposit of this Good holds before the Deposit yield Match setting; 0 for Goods without Deposits.</summary>
    public int DepositYield { get; init; }

    /// <summary>How high its Deposits reach over the ground, in metres, for what strikes out of the sky; 0 for those that lie flat.</summary>
    public float DepositHeight { get; init; }

    /// <summary>What becomes of its Deposits in a Match mode where they grow (<see cref="MatchModeRecord.DepositGrowth"/>).</summary>
    public DepositKind DepositKind { get; init; }

    /// <summary>True when its Deposits come back young and have to grow up, in a Match mode that says so (<see cref="DepositGrowthRecord.GrownShare"/>).</summary>
    public bool GrowsUp { get; init; }

    /// <summary>The cover each grown Deposit of it gives while it stands, in a world with cover of that kind (<see cref="EnvironmentRecord.Covers"/>).</summary>
    public ValueList<CoverRecord> Covers { get; init; } = [];

    /// <summary>True for what a recipe leaves over that nobody asked for: Depots keep only some of it, and it can be dumped on a heap.</summary>
    public bool IsWaste { get; init; }

    /// <summary>True for what takes both hands or a Cart: nobody takes it along on the way to something else.</summary>
    public bool IsHeavy { get; init; }

    /// <summary>How much one of it adds to the Hoard of a Side whose Faction has one (<see cref="HoardRecord"/>).</summary>
    public int HoardWeight { get; init; } = 1;

    /// <summary>True for paper: in a match with research there is one such Good for each technology (<see cref="PaperOn"/>), and not this one, which says what they are all like.</summary>
    public bool IsPaper { get; init; }

    /// <summary>The technology this paper is about; null for any other Good. Only a match has such Goods (<see cref="MatchDefinitions.ReachableBy"/>).</summary>
    public DefinitionId? PaperOn { get; init; }

    /// <summary>What one costs at the Exchange while its Shelf is normal, in Credits; 0 for a Good that isn't on the Market.</summary>
    public int Price { get; init; }

    /// <summary>How many the Exchange holds when the match starts, and drifts back to; 0 for a Good that isn't on the Market.</summary>
    public int NormalShelf { get; init; }

    /// <summary>True for a Good Sides can trade at the Exchange.</summary>
    public bool IsOnMarket => Price > 0 && NormalShelf > 0;
}
