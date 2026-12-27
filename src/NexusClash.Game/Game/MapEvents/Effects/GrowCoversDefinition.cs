using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="GrowCovers"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class GrowCoversDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new GrowCovers();
}
