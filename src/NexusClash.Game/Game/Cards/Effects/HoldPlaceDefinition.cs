using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>No work goes on at the stake or the Construction site. <see cref="HoldPlace"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HoldPlaceDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new HoldPlace();
}
