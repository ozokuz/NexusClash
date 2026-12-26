using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>Editor-authored rule of what a Side learns by watching others. <see cref="HearsayRecord"/> has it in full.</summary>
[GlobalClass]
public sealed partial class HearsayDefinition : Resource
{
    /// <summary>How long something has to be in Current sight without a break.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>What each Side that showed it takes off the price, in thousandths of it.</summary>
    [Export] public int PerMille { get; set; }

    /// <summary>From how many Sides one learns of the same technology.</summary>
    [Export] public int Sides { get; set; }

    public HearsayRecord ToRecord() => new(Seconds, PerMille, Sides);
}
