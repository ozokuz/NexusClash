using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Sends creatures that belong to the Glade. <see cref="SendCreature"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SendCreatureDefinition : EventEffectDefinition
{
    /// <summary>The id of the Unit.</summary>
    [Export] public string Unit { get; set; } = string.Empty;
    [Export] public int Count { get; set; } = 1;

    /// <summary>Where they are first.</summary>
    [Export] public GladePoint From { get; set; }
    [Export] public CreatureTaskDefinition? Task { get; set; }

    public override EventEffect ToRecord() => new SendCreature(new DefinitionId(Unit), Count, From, Task?.ToRecord() ?? new CreatureTask(CreatureTaskKind.Stay));
}
