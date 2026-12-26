using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="KeepCrew"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepCrewDefinition : EventEffectDefinition
{
    [Export] public int Count { get; set; } = 1;

    public override EventEffect ToRecord() => new KeepCrew(Count);
}
