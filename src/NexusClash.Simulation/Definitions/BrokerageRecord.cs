namespace NexusClash.Simulation.Definitions;

/// <summary>What a finished Broker's Office does for its Side, besides showing it who is behind the news.</summary>
public sealed record BrokerageRecord
{
    /// <summary>How many of a Good one loan is for.</summary>
    public int LoanAmount { get; init; }

    /// <summary>How long a Side has to bring a loan back, in seconds.</summary>
    public int ReturnSeconds { get; init; }

    /// <summary>How long it takes until another rival's lines can be read, in seconds. The first one is there at once.</summary>
    public int WatchChangeSeconds { get; init; }
}
