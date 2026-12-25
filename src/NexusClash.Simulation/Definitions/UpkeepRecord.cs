namespace NexusClash.Simulation.Definitions;

/// <summary>What a Faction's Sides use up at every settlement: one <paramref name="Good"/> for each <paramref name="UnitsPerGood"/> Units, begun ones included.</summary>
public sealed record UpkeepRecord(DefinitionId Good, int UnitsPerGood)
{
    /// <summary>How many a Side with <paramref name="units"/> Units uses up.</summary>
    public int AmountFor(int units) => (units + UnitsPerGood - 1) / UnitsPerGood;
}
