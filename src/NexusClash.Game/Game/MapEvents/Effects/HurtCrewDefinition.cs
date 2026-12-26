using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>The crew comes out hurt. <see cref="HurtCrew"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HurtCrewDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new HurtCrew();
}
