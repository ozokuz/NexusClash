using Godot;

namespace NexusClash.Match;

/// <summary>
/// How one Side looks, authored in side_palette.tres: its colour, the colours of its Combat units'
/// tracers, both also for colour-blind players, and the materials its Units and buildings wear.
/// </summary>
[GlobalClass]
public sealed partial class SideLookDefinition : Resource
{
    private bool _isForColourBlind;

    /// <summary>The Side's colour, as its Units, buildings and Seat rows show it.</summary>
    [Export] public Color StandardColour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat units that hits.</summary>
    [Export] public Color StandardTracerColour { get; set; } = Colors.White;

    /// <summary>The colour of a tracer from one of the Side's Combat units that misses.</summary>
    [Export] public Color StandardMissTracerColour { get; set; } = Colors.White;

    /// <summary>The same for players who can't tell some hues apart: between two Sides the brightness differs, too.</summary>
    [Export] public Color ColourBlindColour { get; set; } = Colors.White;

    [Export] public Color ColourBlindTracerColour { get; set; } = Colors.White;

    [Export] public Color ColourBlindMissTracerColour { get; set; } = Colors.White;

    /// <summary>The material on the Side-coloured parts of its Units.</summary>
    [Export] public Material? UnitMaterial { get; set; }

    /// <summary>The material on the Side-coloured parts of its buildings and Construction sites.</summary>
    [Export] public StandardMaterial3D? BuildingMaterial { get; set; }

    public Color Colour => _isForColourBlind ? ColourBlindColour : StandardColour;
    public Color TracerColour => _isForColourBlind ? ColourBlindTracerColour : StandardTracerColour;
    public Color MissTracerColour => _isForColourBlind ? ColourBlindMissTracerColour : StandardMissTracerColour;

    /// <summary>Changes the colours, and that of everything that wears its materials.</summary>
    internal void Use(SideColours colours)
    {
        _isForColourBlind = colours == SideColours.ColourBlind;
        foreach (Material? material in new[] { UnitMaterial, BuildingMaterial })
        {
            if (material is StandardMaterial3D painted)
            {
                painted.AlbedoColor = Colour;
            }
        }
    }
}
