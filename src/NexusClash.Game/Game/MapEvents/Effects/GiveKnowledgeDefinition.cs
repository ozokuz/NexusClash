using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="GiveKnowledge"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveKnowledgeDefinition : EventEffectDefinition
{
    [Export] public int Knowledge { get; set; }

    public override EventEffect ToRecord() => new GiveKnowledge(Knowledge);
}
