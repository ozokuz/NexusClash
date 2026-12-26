using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Makes a kind of people never talk to the winner again. <see cref="TurnAwayPeople"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TurnAwayPeopleDefinition : EventEffectDefinition
{
    /// <summary>The id of the kind of people.</summary>
    [Export] public string People { get; set; } = string.Empty;

    /// <summary>What they are called, for the player.</summary>
    [Export] public string PeopleName { get; set; } = string.Empty;

    public override EventEffect ToRecord() => new TurnAwayPeople(new DefinitionId(People));
}
