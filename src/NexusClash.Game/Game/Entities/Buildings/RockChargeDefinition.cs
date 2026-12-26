using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored form of a charge that blows up a rock; <see cref="RockChargeRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RockChargeDefinition : Resource
{
    /// <summary>How far from the rock it may lie, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>The longest side of a rock it can blow up, in metres.</summary>
    [Export] public float LargestRock { get; set; }

    /// <summary>What it may be made of, by Good id: the first that a Side has enough of. A match leaves out those it has no Good for.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Powders { get; set; } = new();

    [Export] public string LeavesGood { get; set; } = string.Empty;

    [Export] public int LeavesAmount { get; set; }

    public RockChargeRecord ToRecord() => new(Reach, LargestRock, AuthoredGoods.ToAmounts(Powders), new GoodAmount(new DefinitionId(LeavesGood), LeavesAmount));
}
