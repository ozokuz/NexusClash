using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Gives the winner Goods. <see cref="GiveGoods"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveGoodsDefinition : EventEffectDefinition
{
    /// <summary>The amount of each Good, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Goods { get; set; } = new();

    public override EventEffect ToRecord() => new GiveGoods(AuthoredGoods.ToAmounts(Goods));
}
