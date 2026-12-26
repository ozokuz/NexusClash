using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="TakeChair"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class TakeChairDefinition : EventEffectDefinition
{
    [Export] public int Seconds { get; set; } = 60;

    public override EventEffect ToRecord() => new TakeChair(Seconds);
}
