using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: a kind of Deposit that comes while a match runs, as <see cref="ComingKindRecord"/> says.</summary>
[GlobalClass]
public sealed partial class ComingKindDefinition : Resource
{
    /// <summary>The id of the fill it is a piece of: one of that Match mode, but not the first.</summary>
    [Export] public string Fill { get; set; } = string.Empty;

    /// <summary>What is inside, by Good id: only who takes it apart gets it, and nobody is told before.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Find { get; set; } = [];
    [Export] public float FindSeconds { get; set; }

    /// <summary>How many of it every Storm brings for each Side.</summary>
    [Export] public int ForEachSide { get; set; }

    /// <summary>How often it is drawn for the others, beside the other kinds.</summary>
    [Export] public int Weight { get; set; }

    public ComingKindRecord ToRecord() => new() { Fill = new DefinitionId(Fill), Find = AuthoredGoods.ToAmounts(Find), FindSeconds = FindSeconds, ForEachSide = ForEachSide, Weight = Weight };
}
