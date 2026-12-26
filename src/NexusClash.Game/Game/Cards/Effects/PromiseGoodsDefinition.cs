using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may promise Goods before the next Storm, and gets part of what it asks for them at once.</summary>
[GlobalClass]
public sealed partial class PromiseGoodsDefinition : CardEffectDefinition
{
    /// <summary>How much of it that is, in percent.</summary>
    [Export] public int AdvancePercent { get; set; }

    public override CardEffect ToRecord() => new PromiseGoods(AdvancePercent);
}
