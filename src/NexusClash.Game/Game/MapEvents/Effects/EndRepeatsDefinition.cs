using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Ends what goes on again and again. <see cref="EndRepeats"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EndRepeatsDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new EndRepeats();
}
