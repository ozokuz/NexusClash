using Godot;

namespace NexusClash.Match;

/// <summary>
/// How one Side looks, authored in side_palette.tres: its colour, the colours of its Combat robots'
/// tracers, and the materials its Robots and buildings wear.
/// </summary>
[GlobalClass]
public sealed partial class SideLookDefinition : Resource
{
    /// <summary>The Side's colour, as its Robots, buildings and Seat rows show it.</summary>
    [Export] public Color Colour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat robots that hits.</summary>
    [Export] public Color TracerColour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat robots that misses.</summary>
    [Export] public Color MissTracerColour { get; set; } = Colors.White;

    /// <summary>The material on the Side-coloured parts of its Robots.</summary>
    [Export] public Material? RobotMaterial { get; set; }

    /// <summary>The material on the Side-coloured parts of its buildings and Construction sites.</summary>
    [Export] public StandardMaterial3D? BuildingMaterial { get; set; }
}
