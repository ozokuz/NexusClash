using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Starts the clock of the nearest Glade of a danger. <see cref="WakeGlade"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WakeGladeDefinition : EventEffectDefinition
{
    [Export] public GladeDanger Danger { get; set; } = GladeDanger.Perilous;

    public override EventEffect ToRecord() => new WakeGlade(Danger);
}
