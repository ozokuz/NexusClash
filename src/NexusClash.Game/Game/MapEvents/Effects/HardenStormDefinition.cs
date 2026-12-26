using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="HardenStorm"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class HardenStormDefinition : EventEffectDefinition
{
    [Export] public int Steps { get; set; } = 1;

    public override EventEffect ToRecord() => new HardenStorm(Steps);
}
