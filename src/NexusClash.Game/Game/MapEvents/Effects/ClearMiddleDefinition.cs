using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Takes away what stood in the middle of the Glade. <see cref="ClearMiddle"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ClearMiddleDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new ClearMiddle();
}
