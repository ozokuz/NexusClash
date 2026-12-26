using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>The winner knows the next Storms ahead. <see cref="KnowStorms"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KnowStormsDefinition : EventEffectDefinition
{
    [Export] public int Storms { get; set; } = 2;

    public override EventEffect ToRecord() => new KnowStorms(Storms);
}
