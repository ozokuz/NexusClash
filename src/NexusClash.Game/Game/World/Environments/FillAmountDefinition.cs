using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: what a <see cref="FillDefinition"/> is like at one density.</summary>
[GlobalClass]
public sealed partial class FillAmountDefinition : Resource
{
    /// <summary>How much of the Map it covers.</summary>
    [Export(PropertyHint.Range, "0,100")] public int SharePercent { get; set; }

    /// <summary>How much of its Good a piece gives; 0 for one that only stands in the way.</summary>
    [Export] public int Amount { get; set; }

    public FillAmountRecord ToRecord() => new(SharePercent, Amount);
}
