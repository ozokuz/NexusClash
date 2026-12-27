using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Effects;

/// <summary>Goods that lie before every HQ. <see cref="LeavePresents"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeavePresentsDefinition : EventEffectDefinition
{
    /// <summary>What each Side gets, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Presents { get; set; } = new();

    public override EventEffect ToRecord() => new LeavePresents(AuthoredGoods.ToAmounts(Presents));
}
