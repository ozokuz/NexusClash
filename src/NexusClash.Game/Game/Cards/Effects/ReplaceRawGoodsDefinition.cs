using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side names a Raw resource that stands in for any other one.</summary>
[GlobalClass]
public sealed partial class ReplaceRawGoodsDefinition : CardEffectDefinition
{
    /// <summary>How long until it may name another, in seconds.</summary>
    [Export] public int EverySeconds { get; set; }

    public override CardEffect ToRecord() => new ReplaceRawGoods(EverySeconds);
}
