using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="EndStorm"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class EndStormDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new EndStorm();
}
