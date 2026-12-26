namespace NexusClash.Simulation.Definitions;

/// <summary>How fast <see cref="DepositKind.Renewable"/> and <see cref="DepositKind.Steady"/> Deposits give more. Every share is of the Yield a Deposit starts with.</summary>
public sealed record DepositGrowthRecord
{
    /// <summary>The share of its Yield a Renewable Deposit needs left to grow at its full pace. With less it grows slowly.</summary>
    public float HealthyShare { get; init; }

    /// <summary>How long one takes to grow from <see cref="HealthyShare"/> to full.</summary>
    public float RefillSeconds { get; init; }

    /// <summary>How long one takes to grow from almost nothing to <see cref="HealthyShare"/>.</summary>
    public float SlowRefillSeconds { get; init; }

    /// <summary>How long an emptied one stays gone. It waits longer while something stands in its place.</summary>
    public float ReturnSeconds { get; init; }

    /// <summary>The share of its Yield it comes back with.</summary>
    public float ReturnShare { get; init; }

    /// <summary>
    /// The share of its Yield from which a Deposit that <see cref="GoodRecord.GrowsUp"/> is grown; 0 where none is ever young. A young one gives no cover
    /// and draws no strike, and Workers leave it alone unless they are told to take it, as they do with a planted one for good.
    /// </summary>
    public float GrownShare { get; init; }

    /// <summary>How long a Steady Deposit takes to give its whole Yield once.</summary>
    public float SteadySeconds { get; init; }
}
