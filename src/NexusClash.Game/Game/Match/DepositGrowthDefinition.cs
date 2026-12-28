using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored pace at which living Deposits grow back and steady ones give, in the Match modes that have it. Every share is of the Yield a Deposit starts with.</summary>
[GlobalClass]
public sealed partial class DepositGrowthDefinition : Resource
{
    /// <summary>The share a living Deposit needs left to grow at its full pace; with less it grows slowly.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float HealthyShare { get; set; }

    /// <summary>How long one takes to grow from <see cref="HealthyShare"/> to full.</summary>
    [Export] public float RefillSeconds { get; set; }

    /// <summary>How long one takes to grow from almost nothing to <see cref="HealthyShare"/>.</summary>
    [Export] public float SlowRefillSeconds { get; set; }

    /// <summary>How long an emptied one stays gone, and longer while something stands in its place.</summary>
    [Export] public float ReturnSeconds { get; set; }

    /// <summary>The share it comes back with.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float ReturnShare { get; set; }

    /// <summary>The share from which one that grows up is grown; 0 where none is ever young.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float GrownShare { get; set; }

    /// <summary>For how long before a piece of a fill comes back a shoot shows in its place.</summary>
    [Export] public float ShootSeconds { get; set; }

    /// <summary>How close to the empty place of a piece of a fill somebody has to pass, in metres, to start its <see cref="ReturnSeconds"/> again.</summary>
    [Export] public float PathMargin { get; set; }

    /// <summary>How long a steady Deposit takes to give its whole Yield once; it never runs out.</summary>
    [Export] public float SteadySeconds { get; set; }

    public DepositGrowthRecord ToRecord() => new()
    {
        HealthyShare = HealthyShare,
        RefillSeconds = RefillSeconds,
        SlowRefillSeconds = SlowRefillSeconds,
        ReturnSeconds = ReturnSeconds,
        ReturnShare = ReturnShare,
        SteadySeconds = SteadySeconds,
        GrownShare = GrownShare,
        ShootSeconds = ShootSeconds,
        PathMargin = PathMargin,
    };
}
