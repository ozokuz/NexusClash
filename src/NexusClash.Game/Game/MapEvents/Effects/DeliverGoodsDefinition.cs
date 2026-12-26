using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Brings the winner Goods again and again. <see cref="DeliverGoods"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class DeliverGoodsDefinition : EventEffectDefinition
{
    [Export] public string Good { get; set; } = string.Empty;

    [Export] public int Amount { get; set; } = 1;

    [Export] public int EverySeconds { get; set; } = 60;

    /// <summary>How often; 0 for the rest of the match.</summary>
    [Export] public int Times { get; set; }

    public override EventEffect ToRecord() => new DeliverGoods(new DefinitionId(Good), Amount, EverySeconds, Times);
}
