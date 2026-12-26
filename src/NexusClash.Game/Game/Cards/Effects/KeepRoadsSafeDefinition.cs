using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Whoever attacks, robs or takes something by the road of another breaks the law.</summary>
[GlobalClass]
public sealed partial class KeepRoadsSafeDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new KeepRoadsSafe();
}
