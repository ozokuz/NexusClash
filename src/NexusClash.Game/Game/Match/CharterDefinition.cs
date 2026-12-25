using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What one Charter costs.</summary>
[GlobalClass]
public sealed partial class CharterDefinition : Resource
{
    [Export] public int Credits { get; set; }

    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Goods { get; set; } = new();

    public CharterRecord ToRecord() => new(Credits, AuthoredGoods.ToAmounts(Goods));
}
