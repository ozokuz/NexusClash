using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>Editor-authored need of every Unit of a Faction, in a Match mode with people.</summary>
[GlobalClass]
public sealed partial class NeedDefinition : Resource
{
    [Export] public NeedKind Kind { get; set; }

    /// <summary>What does for one Unit once, by Good id: any one of these, the best first.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Choices { get; set; } = new();

    public NeedRecord ToRecord() => new(Kind, [.. AuthoredGoods.ToAmounts(Choices)]);
}
