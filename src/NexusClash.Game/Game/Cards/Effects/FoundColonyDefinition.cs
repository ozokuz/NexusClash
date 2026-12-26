using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The second HQ of the Side can become a colony with a Tier of its own, and one closed way of a fork can be open there.</summary>
[GlobalClass]
public sealed partial class FoundColonyDefinition : CardEffectDefinition
{
    /// <summary>For how many people the needs of its next Tier count at least.</summary>
    [Export] public int People { get; set; }

    public override CardEffect ToRecord() => new FoundColony(People);
}
