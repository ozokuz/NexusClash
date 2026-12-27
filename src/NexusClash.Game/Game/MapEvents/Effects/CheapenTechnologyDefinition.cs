using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="CheapenTechnology"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class CheapenTechnologyDefinition : EventEffectDefinition
{
    [Export] public string[] Technologies { get; set; } = [];
    [Export] public int PerMille { get; set; } = 500;

    public override EventEffect ToRecord() => new CheapenTechnology([.. Technologies.Select(each => new DefinitionId(each))], PerMille);
}
