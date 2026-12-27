using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="GivePower"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class GivePowerDefinition : RelicPowerDefinition
{
    [Export] public int Power { get; set; }
    [Export] public int Reach { get; set; }

    public override RelicPower ToRecord() => new GivePower(Power, Reach);
}
