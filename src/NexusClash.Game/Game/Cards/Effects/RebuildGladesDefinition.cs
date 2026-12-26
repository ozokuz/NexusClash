using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side can build an emptied Glade up again. It does nothing before there are Glades.</summary>
[GlobalClass]
public sealed partial class RebuildGladesDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new RebuildGlades();
}
