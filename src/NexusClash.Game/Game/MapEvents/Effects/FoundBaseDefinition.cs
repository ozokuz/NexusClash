using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="FoundBase"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class FoundBaseDefinition : EventEffectDefinition
{
    [Export] public int Homes { get; set; }

    public override EventEffect ToRecord() => new FoundBase(Homes);
}
