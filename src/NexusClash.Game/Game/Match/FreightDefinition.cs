using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What Freight costs in a Match mode that takes it.</summary>
[GlobalClass]
public sealed partial class FreightDefinition : Resource
{
    /// <summary>What one piece costs for every <see cref="Cells"/> of the way, in hundredths of a Credit.</summary>
    [Export] public int HundredthsPerGood { get; set; }

    /// <summary>How many Build grid cells of the way cost that much.</summary>
    [Export] public int Cells { get; set; }

    public FreightRecord ToRecord() => new() { HundredthsPerGood = HundredthsPerGood, Cells = Cells };
}
