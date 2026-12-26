using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Tells the winner what is inside other Glades. <see cref="TellOfGlades"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TellOfGladesDefinition : EventEffectDefinition
{
    [Export] public int Count { get; set; } = 1;

    /// <summary>On when it is told as the next Calm begins.</summary>
    [Export] public bool WaitsForCalm { get; set; }

    public override EventEffect ToRecord() => new TellOfGlades(Count, WaitsForCalm);
}
