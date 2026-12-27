using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Asks whoever gave the answer for Goods. <see cref="AskGoods"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class AskGoodsDefinition : EventEffectDefinition
{
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int Amount { get; set; }
    [Export] public EventEffectDefinition[] Otherwise { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> WithParts() => Otherwise.SelectMany(part => part.WithParts()).Prepend(this);

    public override EventEffect ToRecord() => new AskGoods(Good.Length > 0 ? new DefinitionId(Good) : null, Amount, [.. Array.ConvertAll(Otherwise, part => part.ToRecord())]);
}
