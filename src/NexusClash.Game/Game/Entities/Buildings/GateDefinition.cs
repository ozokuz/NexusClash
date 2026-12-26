using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored gate in a building: the way through its middle.</summary>
[GlobalClass]
public sealed partial class GateDefinition : Resource
{
    /// <summary>How wide the way through is, in metres.</summary>
    [Export] public float PassWidth { get; set; }

    /// <summary>How long a Cart waits before the shut beam until it is up, in seconds.</summary>
    [Export] public float CartSeconds { get; set; }

    /// <summary>How far around the way through no enemy may be for the beam to come down, in metres.</summary>
    [Export] public float ClearRoom { get; set; }

    public GateRecord ToRecord() => new() { PassWidth = PassWidth, CartSeconds = CartSeconds, ClearRoom = ClearRoom };
}
