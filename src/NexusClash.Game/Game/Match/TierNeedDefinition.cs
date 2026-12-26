using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored need of a Tier.</summary>
[GlobalClass]
public sealed partial class TierNeedDefinition : Resource
{
    [Export] public TierNeedKind Kind { get; set; }

    /// <summary>How many, how long or how large a share, as the kind counts it; 0 for a kind that is met or not.</summary>
    [Export] public int Amount { get; set; }

    public TierNeedRecord ToRecord() => new(Kind, Amount);
}
