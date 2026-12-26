using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored pads where the Units of a building's Side charge, in a Match mode with batteries.</summary>
[GlobalClass]
public sealed partial class ChargingDefinition : Resource
{
    /// <summary>How many Units charge there at once.</summary>
    [Export] public int Pads { get; set; }

    /// <summary>How long it takes from flat to full.</summary>
    [Export] public float Seconds { get; set; }

    /// <summary>How far the pads lie apart, in a row along the building's width; 0 when Units charge standing at its wall.</summary>
    [Export] public float PadSpacing { get; set; }

    public ChargingRecord ToRecord() => new() { Pads = Pads, Seconds = Seconds, PadSpacing = PadSpacing };
}
