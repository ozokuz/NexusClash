using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Fighters of the Side can have a post at a building with places for that.</summary>
[GlobalClass]
public sealed partial class PostFightersDefinition : CardEffectDefinition
{
    /// <summary>How fast they use up meals and batteries, in percent of what others do.</summary>
    [Export] public int EatsPercent { get; set; } = 100;

    /// <summary>How far from the edge of the building they still are at their post, in metres.</summary>
    [Export] public float Reach { get; set; }

    public override CardEffect ToRecord() => new PostFighters(EatsPercent, Reach);
}
