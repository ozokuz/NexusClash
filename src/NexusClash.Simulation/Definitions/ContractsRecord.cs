namespace NexusClash.Simulation.Definitions;

/// <summary>The contract board of an economy: how many contracts it offers and how each one is drawn.</summary>
public sealed record ContractsRecord
{
    /// <summary>How many contracts are open to sign at once.</summary>
    public int Offers { get; init; }

    /// <summary>When the first ones are put up, in seconds of match time.</summary>
    public int OpensAtSeconds { get; init; }

    /// <summary>How long the board waits after a signature before it fills up again, in seconds.</summary>
    public int RefillSeconds { get; init; }

    /// <summary>The least and most a contract's Goods are worth at their normal price, in Credits. All offers lie in here, whatever they ask for.</summary>
    public int LeastWorth { get; init; }

    /// <summary>See <see cref="LeastWorth"/>.</summary>
    public int MostWorth { get; init; }

    /// <summary>The least and most it pays for each piece, in thousandths of the Good's normal price.</summary>
    public int LeastPricePerMille { get; init; }

    /// <summary>See <see cref="LeastPricePerMille"/>.</summary>
    public int MostPricePerMille { get; init; }

    /// <summary>The least and most time from when a contract is put up to when it is due, in seconds.</summary>
    public int LeastTermSeconds { get; init; }

    /// <summary>See <see cref="LeastTermSeconds"/>.</summary>
    public int MostTermSeconds { get; init; }

    /// <summary>An offer nobody signed makes way for another when it is due within this many seconds.</summary>
    public int LastCallSeconds { get; init; }

    /// <summary>What a Side pays that fails, in thousandths of what the contract would have paid.</summary>
    public int PenaltyPerMille { get; init; }
}
