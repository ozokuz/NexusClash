using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the frozen ponds of an Environment, which lie where clumps of its fill would be. <see cref="FrozenWaterRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FrozenWaterDefinition : Resource
{
    /// <summary>How fast a Unit walks there without a road, in percent. Under 64 a path over it may take longer than one round it.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int SpeedPercent { get; set; } = 100;

    /// <summary>How much of the pieces of the fill make room for it, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000")] public int PerMille { get; set; }

    /// <summary>How many pieces' ground a pond has at least, and at most.</summary>
    [Export] public int Least { get; set; } = 1;
    [Export] public int Most { get; set; } = 1;

    /// <summary>How many the one pond near each HQ has; 0 for none.</summary>
    [Export] public int NearHq { get; set; }

    /// <summary>From how many metres of its HQ that pond begins, and within how many. No other lies within that of any HQ.</summary>
    [Export] public float HqFrom { get; set; }
    [Export] public float HqReach { get; set; }

    /// <summary>What it is drawn with, as flat patches over the ground (<see cref="Land.GroundPatch"/>).</summary>
    [Export] public Material? Look { get; set; }

    /// <summary>Its colour on the Minimap and in Match setup's Map preview.</summary>
    [Export] public Color MapColour { get; set; } = Colors.LightBlue;

    public FrozenWaterRecord ToRecord() => new(SpeedPercent, PerMille, Least, Most, NearHq, HqFrom, HqReach);
}
