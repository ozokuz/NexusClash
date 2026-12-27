using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="RingForRivals"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class RingForRivalsDefinition : RelicPowerDefinition
{
    [Export] public int Cells { get; set; } = 25;
    [Export] public int EverySeconds { get; set; } = 20;

    public override RelicPower ToRecord() => new RingForRivals(Cells, EverySeconds);
}
