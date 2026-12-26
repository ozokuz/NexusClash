using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored price and effect of making a factory Cleaner in a Match mode. <see cref="CleanerRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class CleanerDefinition : Resource
{
    /// <summary>What it costs in Goods, as a share of what the building cost, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int CostPerMille { get; set; }

    /// <summary>How long the building is closed for it, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>In every how many batches it needs one fuel less.</summary>
    [Export] public int FuelSavedEvery { get; set; }

    public CleanerRecord ToRecord() => new() { CostPerMille = CostPerMille, Seconds = Seconds, FuelSavedEvery = FuelSavedEvery };
}
