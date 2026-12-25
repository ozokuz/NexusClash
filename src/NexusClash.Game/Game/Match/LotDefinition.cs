using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored lot of the Auction House: what is sold, and when.</summary>
[GlobalClass]
public sealed partial class LotDefinition : Resource
{
    /// <summary>When its auction begins, in seconds into the match; right after the one before it when that still runs.</summary>
    [Export] public int AtSeconds { get; set; }
    [Export] public LotKind Kind { get; set; }

    public LotRecord ToRecord() => new(AtSeconds, Kind);
}
