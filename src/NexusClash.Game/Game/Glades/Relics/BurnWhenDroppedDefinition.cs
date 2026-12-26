using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="BurnWhenDropped"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class BurnWhenDroppedDefinition : RelicPowerDefinition
{
    [Export] public int Cells { get; set; } = 2;
    [Export] public int Damage { get; set; } = 10;
    [Export] public int Seconds { get; set; } = 6;

    public override RelicPower ToRecord() => new BurnWhenDropped(Cells, Damage, Seconds);
}
