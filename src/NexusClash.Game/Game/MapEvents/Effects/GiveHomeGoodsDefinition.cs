using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="GiveHomeGoods"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveHomeGoodsDefinition : EventEffectDefinition
{
    [Export] public int PerMille { get; set; } = 1000;

    public override EventEffect ToRecord() => new GiveHomeGoods(PerMille);
}
