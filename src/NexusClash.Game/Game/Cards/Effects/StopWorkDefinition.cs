using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The building does no work and its crew can't leave it.</summary>
[GlobalClass]
public sealed partial class StopWorkDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new StopWork();
}
