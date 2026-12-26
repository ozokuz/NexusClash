using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Shares the Side holds cost whoever takes them more.</summary>
[GlobalClass]
public sealed partial class RaiseHeldSharePriceDefinition : CardEffectDefinition
{
    /// <summary>What they cost, in thousandths of what a held Share costs otherwise.</summary>
    [Export] public int PerMille { get; set; }

    public override CardEffect ToRecord() => new RaiseHeldSharePrice(PerMille);
}
