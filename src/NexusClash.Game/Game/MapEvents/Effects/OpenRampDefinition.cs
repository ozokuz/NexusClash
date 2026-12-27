using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Opens the closed Ramp once the work is done, for a toll that goes to those who did it.</summary>
[GlobalClass]
public sealed partial class OpenRampDefinition : EventEffectDefinition
{
    /// <summary>What each building behind it pays with every settlement, in Credits.</summary>
    [Export] public int Toll { get; set; }

    public override EventEffect ToRecord() => new OpenRamp(Toll);
}
