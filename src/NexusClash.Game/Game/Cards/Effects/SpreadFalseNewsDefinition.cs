using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The ticker writes something that isn't true about what the card is on.</summary>
[GlobalClass]
public sealed partial class SpreadFalseNewsDefinition : CardEffectDefinition
{
    [Export] public FalseNewsKind Kind { get; set; }

    public override CardEffect ToRecord() => new SpreadFalseNews(Kind);
}
