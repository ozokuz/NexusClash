using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The building works at its usual speed whatever goes on in the world.</summary>
[GlobalClass]
public sealed partial class WorkThroughShocksDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new WorkThroughShocks();
}
