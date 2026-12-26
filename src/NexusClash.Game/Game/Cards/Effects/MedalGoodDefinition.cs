using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>What a Side makes of the Good the card names sells above the price. <see cref="MedalGood"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class MedalGoodDefinition : CardEffectDefinition
{
    /// <summary>What it gets, in thousandths of the price.</summary>
    [Export] public int PerMille { get; set; }

    public override CardEffect ToRecord() => new MedalGood(PerMille);
}
