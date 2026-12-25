using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored price for a number of road cells.</summary>
[GlobalClass]
public sealed partial class RoadPriceDefinition : Resource
{
    /// <summary>What they cost together, by Good id. A last part of them costs the same.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Goods { get; set; } = new();

    /// <summary>For how many cells that pays.</summary>
    [Export] public int Cells { get; set; } = 1;

    public RoadPriceRecord ToRecord() => new() { Goods = AuthoredGoods.ToAmounts(Goods), Cells = Cells };
}
