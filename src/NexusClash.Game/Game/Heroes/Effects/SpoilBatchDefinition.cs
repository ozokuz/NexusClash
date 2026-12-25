using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an enemy building that makes Goods: the next batch it finishes gives nothing.</summary>
[GlobalClass]
public sealed partial class SpoilBatchDefinition : AbilityEffectDefinition
{
    public override AbilityEffect ToRecord() => new SpoilBatch();
}
