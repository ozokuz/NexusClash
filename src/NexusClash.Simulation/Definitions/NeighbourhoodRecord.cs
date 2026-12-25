namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What buildings that share an edge on the Build grid do to each other in a Match mode, whatever their Factions. It has nothing to do with a
/// Faction's own <see cref="NeighboursRecord"/>, which goes on beside it.
/// </summary>
public sealed record NeighbourhoodRecord
{
    /// <summary>How many good neighbours a factory can have: buildings of its own Side that make what it uses.</summary>
    public int MostGoodNeighbours { get; init; }

    /// <summary>Every how many batches one needs nothing of what the good neighbours make; 5 is every fifth.</summary>
    public int FreeBatchEvery { get; init; }

    /// <summary>How much slower a building that minds smoke works beside a chimney, in thousandths. Several chimneys do no more than one.</summary>
    public int SmokeSlowsPerMille { get; init; }

    /// <summary>True when two Sides whose buildings touch can trade over the fence.</summary>
    public bool TradesOverTheFence { get; init; }
}
