namespace NexusClash.Simulation.Definitions;

/// <summary>What the ten Shares of a Side cost and pay. They need a <see cref="WorthRecord"/>, which the price follows.</summary>
public sealed record ShareRecord
{
    /// <summary>How many of its own Shares a Side holds at the start; the rest are open.</summary>
    public int OpeningOwn { get; init; }

    /// <summary>The share of a Side's Worth that one of its Shares costs, in thousandths.</summary>
    public int WorthPerMille { get; init; }

    /// <summary>How much more it costs for each Share no longer open besides the first <see cref="OpeningOwn"/>, in thousandths.</summary>
    public int StepPerMille { get; init; }

    /// <summary>The least the plain price can be, in whole Credits.</summary>
    public int LeastPrice { get; init; }

    /// <summary>What a Share that somebody holds costs, as a share of the plain price, in thousandths.</summary>
    public int HeldPricePerMille { get; init; }

    /// <summary>What it costs instead from some time in the match on, earliest first; the last one that has begun counts.</summary>
    public ValueList<LateSharePriceRecord> LatePrices { get; init; } = [];

    /// <summary>How much of that its holder gets, in thousandths. The rest leaves the match.</summary>
    public int HolderPerMille { get; init; }

    /// <summary>How long a buyer waits before it can buy another Share of the same Side, in seconds.</summary>
    public int WaitSeconds { get; init; }

    /// <summary>What each Share pays a rival who holds it at a settlement, as a share of the Side's sales since the last one, in thousandths.</summary>
    public int DividendPerMille { get; init; }
}

/// <summary>What a Share that somebody holds costs from <paramref name="FromSeconds"/> of the match on, as a share of the plain price, in thousandths.</summary>
public sealed record LateSharePriceRecord(int FromSeconds, int HeldPricePerMille);
