using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>Editor-authored meaning of power for a Faction, in a Match mode that has it.</summary>
[GlobalClass]
public sealed partial class FactionPowerDefinition : Resource
{
    /// <summary>On when its factories and Turrets do nothing without power, as nobody works in them.</summary>
    [Export] public bool StandsStillWithout { get; set; }

    /// <summary>The id of the Accumulator its Sides place instead of everyone's; empty when they place that.</summary>
    [Export] public string Accumulator { get; set; } = string.Empty;

    public FactionPowerRecord ToRecord() => new() { StandsStillWithout = StandsStillWithout, Accumulator = AuthoredGoods.ToOptionalId(Accumulator) };
}
