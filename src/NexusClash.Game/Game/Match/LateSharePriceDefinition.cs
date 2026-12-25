using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What a Share that somebody holds costs from some time in the match on.</summary>
[GlobalClass]
public sealed partial class LateSharePriceDefinition : Resource
{
    /// <summary>When it begins, in seconds from the start of the match.</summary>
    [Export] public int FromSeconds { get; set; }

    /// <summary>What such a Share costs then, as a share of the plain price, in thousandths.</summary>
    [Export(PropertyHint.Range, "1000,10000,1")] public int HeldPricePerMille { get; set; }

    public LateSharePriceRecord ToRecord() => new(FromSeconds, HeldPricePerMille);
}
