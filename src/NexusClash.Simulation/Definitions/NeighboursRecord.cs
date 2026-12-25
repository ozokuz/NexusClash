namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The rule of a Faction whose finished buildings help those of the same Side they touch: each such neighbour
/// adds <see cref="Share"/> to a building's bonus, or <see cref="FittingShare"/> when the two fit. The bonus is
/// work speed for a building that makes, Retrains or shoots, and less damage taken for any other.
/// </summary>
public sealed record NeighboursRecord
{
    /// <summary>What a neighbour that doesn't fit adds, as a share of 1.</summary>
    public float Share { get; init; }

    /// <summary>What a neighbour that fits adds, as a share of 1.</summary>
    public float FittingShare { get; init; }

    /// <summary>How many neighbours count at most, those that fit first.</summary>
    public int MostCounted { get; init; }

    /// <summary>
    /// The least damage a building takes whatever its neighbours give, as a share of 1 above 0. What they would save it beyond that is lost,
    /// so no number of them makes a building one that can't be hurt.
    /// </summary>
    public float LeastDamageTaken { get; init; }

    /// <summary>The buildings that fit each other, each pair once; it holds from both sides.</summary>
    public ValueList<FittingPair> Fitting { get; init; } = [];

    /// <summary>True when a <paramref name="one"/> and an <paramref name="other"/> fit, whichever of them asks.</summary>
    public bool Fit(DefinitionId one, DefinitionId other)
    {
        foreach (FittingPair pair in Fitting)
        {
            if ((pair.One == one && pair.Other == other) || (pair.One == other && pair.Other == one))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The bonus of a building with <paramref name="neighbours"/> of them, <paramref name="fitting"/> of which fit, and <paramref name="extra"/> that fit above the most that count.</summary>
    public float BonusOf(int neighbours, int fitting, int extra = 0)
    {
        int counted = SimMath.Min(neighbours, MostCounted);
        int fits = SimMath.Min(fitting, counted);
        return ((fits + extra) * FittingShare) + ((counted - fits) * Share);
    }
}

/// <summary>Two buildings that fit each other.</summary>
public readonly record struct FittingPair(DefinitionId One, DefinitionId Other);
