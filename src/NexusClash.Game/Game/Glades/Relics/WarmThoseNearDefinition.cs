using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="WarmThoseNear"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class WarmThoseNearDefinition : RelicPowerDefinition
{
    [Export] public int Cells { get; set; } = 6;

    public override RelicPower ToRecord() => new WarmThoseNear(Cells);
}
