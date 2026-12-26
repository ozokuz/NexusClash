using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>More buildings of a type that the Side has some of cost only plain materials and come as a kit, and a fault in one stops them all.</summary>
[GlobalClass]
public sealed partial class StandardPatternsDefinition : CardEffectDefinition
{
    /// <summary>The Goods that copies are paid in.</summary>
    [Export] public string[] Materials { get; set; } = [];

    /// <summary>How many finished buildings of the type it takes.</summary>
    [Export] public int Copies { get; set; }

    /// <summary>As how many builders one alone counts at a kit.</summary>
    [Export] public int KitBuilders { get; set; }

    /// <summary>Below how much of its HP a building has a fault, in percent.</summary>
    [Export] public int FaultPercent { get; set; }

    public override CardEffect ToRecord() => new StandardPatterns([.. AuthoredIds.ToIds(Materials)], Copies, KitBuilders, FaultPercent * 10);
}
