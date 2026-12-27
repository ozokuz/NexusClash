using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Has every neutral people bear the winner a grudge. <see cref="OffendPeoples"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OffendPeoplesDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new OffendPeoples();
}
