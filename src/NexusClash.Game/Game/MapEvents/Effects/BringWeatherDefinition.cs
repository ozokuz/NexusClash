using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>The Storm, or the next shock, begins now. <see cref="BringWeather"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BringWeatherDefinition : EventEffectDefinition
{
    [Export] public int PerMille { get; set; } = 1000;

    public override EventEffect ToRecord() => new BringWeather(PerMille);
}
