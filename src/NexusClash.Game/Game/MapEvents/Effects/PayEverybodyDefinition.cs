using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Pays every Side when all of them did it together.</summary>
[GlobalClass]
public sealed partial class PayEverybodyDefinition : EventEffectDefinition
{
    /// <summary>In Credits, to each.</summary>
    [Export] public int Amount { get; set; }

    public override EventEffect ToRecord() => new PayEverybody(Amount);
}
