using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Has nobody from outside come for a while. <see cref="KeepVisitorsAway"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepVisitorsAwayDefinition : EventEffectDefinition
{
    /// <summary>For how many Weather cycles.</summary>
    [Export] public int WeatherCycles { get; set; }

    public override EventEffect ToRecord() => new KeepVisitorsAway(WeatherCycles);
}
