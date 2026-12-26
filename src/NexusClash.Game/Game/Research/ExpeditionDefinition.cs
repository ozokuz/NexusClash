using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>How a Field Laboratory gets to strange places. <see cref="ExpeditionRecord"/> has it in full.</summary>
[GlobalClass]
public sealed partial class ExpeditionDefinition : Resource
{
    /// <summary>How near to a strange place it has to stand, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>How long its crew looks at one.</summary>
    [Export] public int Seconds { get; set; }

    [Export] public int PackSeconds { get; set; }

    /// <summary>How fast the two go who carry it, as a share of their usual speed.</summary>
    [Export] public float CarrySpeed { get; set; }

    /// <summary>How far from where they let go of it it may be set up, in cells of the Build grid.</summary>
    [Export] public int SetUpCells { get; set; }

    public ExpeditionRecord ToRecord() => new(Reach, Seconds, PackSeconds, CarrySpeed, SetUpCells);
}
