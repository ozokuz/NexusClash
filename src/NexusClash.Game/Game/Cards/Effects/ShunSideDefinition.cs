using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Whoever agrees on a deal with the Side that the law names breaks it.</summary>
[GlobalClass]
public sealed partial class ShunSideDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new ShunSide();
}
