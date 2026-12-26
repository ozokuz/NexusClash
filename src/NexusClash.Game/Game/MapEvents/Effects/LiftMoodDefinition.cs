using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>People are glad of the answer. <see cref="LiftMood"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LiftMoodDefinition : EventEffectDefinition
{
    [Export] public int Steps { get; set; } = 1;
    [Export] public int WeatherCycles { get; set; } = 1;

    public override EventEffect ToRecord() => new LiftMood(Steps, WeatherCycles);
}
