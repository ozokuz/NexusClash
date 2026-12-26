using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Nobody has envoys at settlements.</summary>
[GlobalClass]
public sealed partial class KeepEnvoysHomeDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new KeepEnvoysHome();
}
