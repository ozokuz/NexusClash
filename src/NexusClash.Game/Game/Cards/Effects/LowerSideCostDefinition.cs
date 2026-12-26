using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side pays only a part of a cost.</summary>
[GlobalClass]
public sealed partial class LowerSideCostDefinition : CardEffectDefinition
{
    [Export] public LoweredCost Cost { get; set; }

    /// <summary>What it still pays, in thousandths.</summary>
    [Export] public int PerMille { get; set; }

    public override CardEffect ToRecord() => new LowerSideCost(Cost, PerMille);
}
