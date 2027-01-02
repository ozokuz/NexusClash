namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Pieces of a fill that every Storm moves one step with its wind, such as dunes (ADR 0057). Everybody sees beforehand where each goes. What it comes to lie on is buried and loses nothing: a Deposit keeps its Yield
/// and a building its Goods and HP, and both are free again once the piece has moved on or somebody cleared it. One that was cleared forms anew with the next Storm.
/// </summary>
public sealed record MovingFillRecord
{
    /// <summary>What they are pieces of: one of the Environment's fills, but not the first, which covers the Map. It gives nothing.</summary>
    public required DefinitionId Fill { get; init; }

    /// <summary>How many there are for each Side, as many near each HQ and as far from it.</summary>
    public int ForEachSide { get; init; }

    /// <summary>How far a Storm moves each, in metres.</summary>
    public float Step { get; init; }

    /// <summary>The least way from any HQ, as the crow flies, in metres. None ever lies nearer.</summary>
    public float ClearOfHq { get; init; }

    /// <summary>How far from its HQ one may lie when the match begins, in metres.</summary>
    public float FarFromHq { get; init; }

    /// <summary>In which part of the Storm they move, in percent of its time: the first and the last.</summary>
    public int FirstPercent { get; init; }
    public int LastPercent { get; init; }

    /// <summary>How long before that everybody who stands still where it goes steps out of its way without being told.</summary>
    public int StepOffSeconds { get; init; }

    /// <summary>The Goods whose Deposits are never buried, as nobody could do without them.</summary>
    public ValueList<DefinitionId> Spares { get; init; } = [];
}
