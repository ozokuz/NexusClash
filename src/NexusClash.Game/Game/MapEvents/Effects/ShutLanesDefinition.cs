using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Nobody gets through the lanes there are. <see cref="ShutLanes"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShutLanesDefinition : EventEffectDefinition
{
    [Export] public int Seconds { get; set; }
    [Export] public int WeatherCycles { get; set; }

    /// <summary>On when it ends with the last creature of the Glade.</summary>
    [Export] public bool NeedsCreature { get; set; }

    public override EventEffect ToRecord() => new ShutLanes(Seconds, WeatherCycles, NeedsCreature);
}
