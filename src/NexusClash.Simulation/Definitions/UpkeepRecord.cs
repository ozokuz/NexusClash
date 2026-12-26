namespace NexusClash.Simulation.Definitions;

/// <summary>What a Faction's Sides use up at every settlement: one <paramref name="Good"/> for each <paramref name="UnitsPerGood"/> Units, begun ones included.</summary>
public sealed record UpkeepRecord(DefinitionId Good, int UnitsPerGood)
{
    /// <summary>What does as well when the Stockpile has none of <paramref name="Good"/> left; null when nothing does. It is never bought for this.</summary>
    public DefinitionId? OtherGood { get; init; }

    /// <summary>False when it isn't food but something else its Side has to have: then its fighters carry no meals and never get hungry.</summary>
    public bool IsFood { get; init; } = true;

    /// <summary>How many a Side with <paramref name="units"/> Units uses up.</summary>
    public int AmountFor(int units) => (units + UnitsPerGood - 1) / UnitsPerGood;
}
