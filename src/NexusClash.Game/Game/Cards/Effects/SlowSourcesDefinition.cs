using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Resource Stations of these Goods, and factories while they make one, work slower everywhere.</summary>
[GlobalClass]
public sealed partial class SlowSourcesDefinition : CardEffectDefinition
{
    /// <summary>The ids of the Goods.</summary>
    [Export] public string[] Goods { get; set; } = [];

    /// <summary>Their speed, in thousandths of the usual; 0 stops them.</summary>
    [Export] public int PerMille { get; set; }

    public override CardEffect ToRecord() => new SlowSources([.. Array.ConvertAll(Goods, good => new DefinitionId(good))], PerMille);
}
