using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="ShineForAll"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShineForAllDefinition : RelicPowerDefinition
{
    public override RelicPower ToRecord() => new ShineForAll();
}
