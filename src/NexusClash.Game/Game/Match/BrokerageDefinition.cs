using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored services of a Broker's Office in a Match mode. <see cref="BrokerageRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BrokerageDefinition : Resource
{
    /// <summary>How many of a Good one loan is for.</summary>
    [Export] public int LoanAmount { get; set; }

    /// <summary>How long a Side has to bring a loan back, in seconds.</summary>
    [Export] public int ReturnSeconds { get; set; }

    /// <summary>How long it takes until another rival's lines can be read, in seconds. The first one is there at once.</summary>
    [Export] public int WatchChangeSeconds { get; set; }

    public BrokerageRecord ToRecord() => new()
    {
        LoanAmount = LoanAmount,
        ReturnSeconds = ReturnSeconds,
        WatchChangeSeconds = WatchChangeSeconds,
    };
}
