using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Only so many Carts of the Side may be on the road at once.</summary>
[GlobalClass]
public sealed partial class LimitCartsDefinition : CardEffectDefinition
{
    [Export] public int Most { get; set; }

    public override CardEffect ToRecord() => new LimitCarts(Most);
}
