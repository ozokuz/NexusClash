using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Gives the creatures of the Glade something else to do. <see cref="DirectCreatures"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class DirectCreaturesDefinition : EventEffectDefinition
{
    [Export] public CreatureTaskDefinition? Task { get; set; }

    public override EventEffect ToRecord() => new DirectCreatures(Task?.ToRecord() ?? new CreatureTask(CreatureTaskKind.Stay));
}
