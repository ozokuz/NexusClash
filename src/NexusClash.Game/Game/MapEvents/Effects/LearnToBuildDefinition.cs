using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="LearnToBuild"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class LearnToBuildDefinition : EventEffectDefinition
{
    /// <summary>The building, by id.</summary>
    [Export] public string Building { get; set; } = string.Empty;

    public override EventEffect ToRecord() => new LearnToBuild(new DefinitionId(Building));
}
