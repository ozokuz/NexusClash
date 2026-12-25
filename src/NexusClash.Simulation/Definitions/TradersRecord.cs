namespace NexusClash.Simulation.Definitions;

/// <summary>The Traders of an economy: when their skyship comes, where it can land, and what it deals in.</summary>
public sealed record TradersRecord
{
    /// <summary>When a Trader comes and how long it stays.</summary>
    public required EventTimesRecord Times { get; init; }

    /// <summary>What makes a place good enough to land on.</summary>
    public required EventGroundsRecord Landings { get; init; }

    /// <summary>How near the landing a Worker has to be to wait its turn, in metres.</summary>
    public float QueueReach { get; init; }

    /// <summary>For how many Goods the bill is that each Worker carries.</summary>
    public int GoodsPerBill { get; init; }

    /// <summary>How long the Trader takes over one bill, in seconds.</summary>
    public float BillSeconds { get; init; }

    /// <summary>How many of a thousand Traders want a Good; the others bring one.</summary>
    public int WantsPerMille { get; init; }

    /// <summary>The least and most a Trader's Goods are worth at their normal price, in Credits, whatever they are.</summary>
    public int LeastWorth { get; init; }

    /// <summary>See <see cref="LeastWorth"/>.</summary>
    public int MostWorth { get; init; }

    /// <summary>The least and most a Trader pays for what it wants, in thousandths of the normal price, or of the price when it is announced if that is higher.</summary>
    public int LeastPaidPerMille { get; init; }

    /// <summary>See <see cref="LeastPaidPerMille"/>.</summary>
    public int MostPaidPerMille { get; init; }

    /// <summary>The least and most a Trader asks for what it brings, in thousandths of the normal price, or of the price when it is announced if that is lower.</summary>
    public int LeastAskedPerMille { get; init; }

    /// <summary>See <see cref="LeastAskedPerMille"/>.</summary>
    public int MostAskedPerMille { get; init; }
}
