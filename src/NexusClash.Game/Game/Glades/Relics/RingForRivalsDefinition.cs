using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="RingForRivals"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class RingForRivalsDefinition : RelicPowerDefinition
{
    [Export] public int Cells { get; set; }
    [Export] public int EverySeconds { get; set; }

    /// <summary>How far beyond its circle somebody still counts as leaving it, in metres.</summary>
    [Export] public float LeavingBand { get; set; }

    public override RelicPower ToRecord() => new RingForRivals(Cells, EverySeconds, LeavingBand);
}
