using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored convoys of a Match mode that has them. What each number means is in <see cref="ConvoyRecord"/>.</summary>
[GlobalClass]
public sealed partial class ConvoyDefinition : Resource
{
    [Export] public int MaxCarts { get; set; }
    [Export] public int[] Departures { get; set; } = [];
    [Export] public float RoadSpeed { get; set; }
    [Export] public float EscortReach { get; set; }

    public ConvoyRecord ToRecord() => new() { MaxCarts = MaxCarts, Departures = [.. Departures], RoadSpeed = RoadSpeed, EscortReach = EscortReach };
}
