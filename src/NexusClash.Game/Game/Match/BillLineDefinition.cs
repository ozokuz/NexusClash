using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored line of a Bill: what pays it, and what does instead.</summary>
[GlobalClass]
public sealed partial class BillLineDefinition : Resource
{
    /// <summary>The Goods that pay it and how many it takes of each, by Good id. The first pays it unless the Side chooses another.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Choices { get; set; } = new();

    public BillLineRecord ToRecord() => new([.. AuthoredGoods.ToAmounts(Choices)]);
}
