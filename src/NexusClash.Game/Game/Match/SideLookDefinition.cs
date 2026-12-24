using Godot;

namespace NexusClash.Match;

/// <summary>
/// How one Side looks, authored in side_palette.tres: its colour, the colours of its Combat units'
/// tracers, and the materials its Units and buildings wear.
/// </summary>
[GlobalClass]
public sealed partial class SideLookDefinition : Resource
{
    /// <summary>The Side's colour, as its Units, buildings and Seat rows show it.</summary>
    [Export] public Color Colour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat units that hits.</summary>
    [Export] public Color TracerColour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat units that misses.</summary>
    [Export] public Color MissTracerColour { get; set; } = Colors.White;

    /// <summary>The material on the Side-coloured parts of its Units.</summary>
    [Export] public Material? UnitMaterial { get; set; }

    /// <summary>The material on the Side-coloured parts of its buildings and Construction sites.</summary>
    [Export] public StandardMaterial3D? BuildingMaterial { get; set; }
}
