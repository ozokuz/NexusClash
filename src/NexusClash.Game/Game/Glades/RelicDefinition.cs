using System;
using Godot;
using NexusClash.Glades.Relics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;

namespace NexusClash.Glades;

/// <summary>Editor-authored: what a thing out of a Glade does as a Relic. <see cref="RelicRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RelicDefinition : Resource
{
    [Export] public RelicPowerDefinition[] Powers { get; set; } = [];
    [Export] public int StealSeconds { get; set; } = 20;

    /// <summary>How long a rival needs to wrap it up where it sits, in seconds; 0 when that is no use.</summary>
    [Export] public int WrapSeconds { get; set; }

    /// <summary>What it is wrapped in.</summary>
    [Export] public GladePriceDefinition? WrapPrice { get; set; }
    [Export] public int SalePrice { get; set; }

    public RelicRecord ToRecord() => new() { Powers = [.. Array.ConvertAll(Powers, power => power.ToRecord())], StealSeconds = StealSeconds, SalePrice = SalePrice, WrapSeconds = WrapSeconds, WrapPrice = WrapPrice is GladePriceDefinition price ? new GoodAmount(new DefinitionId(price.Good), price.Amount) : null };
}
