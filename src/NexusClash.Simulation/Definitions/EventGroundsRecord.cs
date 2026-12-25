namespace NexusClash.Simulation.Definitions;

/// <summary>Which places on a Map are good for something every Side may race to: how many, how large, how far apart, and how fair.</summary>
public sealed record EventGroundsRecord
{
    /// <summary>How many places are looked for. A Map may have fewer.</summary>
    public int Count { get; init; }

    /// <summary>How many Build grid cells each covers along x and along z.</summary>
    public int Cells { get; init; }

    /// <summary>How many cells of open, level ground lie free all round it.</summary>
    public int ClearCells { get; init; }

    /// <summary>By how much one Team's way there may be shorter than another's, in thousandths of the longer one.</summary>
    public int UnfairPerMille { get; init; }

    /// <summary>What <see cref="UnfairPerMille"/> rises to, step by step, on a Map that has fewer than <see cref="LeastCount"/> fair places; nothing below it counts.</summary>
    public int MostUnfairPerMille { get; init; }

    /// <summary>With how many places a Map has enough, so that no less fair ones are looked for.</summary>
    public int LeastCount { get; init; }

    /// <summary>The least distance from the middle of one to the middle of another, in metres.</summary>
    public int LeastSpacing { get; init; }
}
