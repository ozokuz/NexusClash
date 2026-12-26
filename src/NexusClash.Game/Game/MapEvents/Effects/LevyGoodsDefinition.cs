using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>The last gives the first a part of its Goods. <see cref="LevyGoods"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LevyGoodsDefinition : EventEffectDefinition
{
    /// <summary>How much of what it has, in thousandths.</summary>
    [Export] public int PerMille { get; set; }

    public override EventEffect ToRecord() => new LevyGoods(PerMille);
}
