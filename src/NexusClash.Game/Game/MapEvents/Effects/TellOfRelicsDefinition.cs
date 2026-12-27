using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="TellOfRelics"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class TellOfRelicsDefinition : EventEffectDefinition
{
    [Export] public Whose Whose { get; set; } = Whose.Winner;

    public override EventEffect ToRecord() => new TellOfRelics(Whose);
}
