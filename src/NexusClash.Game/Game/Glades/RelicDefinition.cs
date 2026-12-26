using System;
using Godot;
using NexusClash.Glades.Relics;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades;

/// <summary>Editor-authored: what a thing out of a Glade does as a Relic. <see cref="RelicRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RelicDefinition : Resource
{
    [Export] public RelicPowerDefinition[] Powers { get; set; } = [];
    [Export] public int StealSeconds { get; set; } = 20;
    [Export] public int SalePrice { get; set; }

    public RelicRecord ToRecord() => new() { Powers = [.. Array.ConvertAll(Powers, power => power.ToRecord())], StealSeconds = StealSeconds, SalePrice = SalePrice };
}
