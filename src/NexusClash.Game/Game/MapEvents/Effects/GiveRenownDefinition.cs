using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="GiveRenown"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveRenownDefinition : EventEffectDefinition
{
    [Export] public int Renown { get; set; }

    public override EventEffect ToRecord() => new GiveRenown(Renown);
}
