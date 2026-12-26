using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side names one Good, and rivals who sell it on the Market pay for the name.</summary>
[GlobalClass]
public sealed partial class BrandGoodDefinition : CardEffectDefinition
{
    /// <summary>The part of the sale the Side gets, in thousandths.</summary>
    [Export] public int PerMille { get; set; }

    public override CardEffect ToRecord() => new BrandGood(PerMille);
}
