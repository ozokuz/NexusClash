using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="StopTime"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class StopTimeDefinition : RelicPowerDefinition
{
    [Export] public int Cells { get; set; } = 6;
    [Export] public int Seconds { get; set; } = 60;

    public override RelicPower ToRecord() => new StopTime(Cells, Seconds);
}
