using Godot;

namespace NexusClash.World.Environments;

/// <summary>
/// What the land of an Environment is made of: the facets of its ground, the land beyond the edge of the Map, and what lies and grows on both.
/// The game places all of it from the Map seed (<see cref="Land.LandPlan"/>). It is only drawn: nobody walks into it, gathers it or hides behind it.
/// </summary>
[GlobalClass]
public sealed partial class LandLook : Resource
{
    /// <summary>The colours of the ground from dark to light. Patches of the darker ones lie among the lighter.</summary>
    [ExportGroup("Ground")]
    [Export] public Color[] Ground { get; set; } = [Colors.Gray];

    /// <summary>The colours of bare earth: round an HQ, in patches and on Ramps.</summary>
    [Export] public Color[] Worn { get; set; } = [Colors.DimGray];

    /// <summary>The colours of Cliffs.</summary>
    [Export] public Color[] Cliffs { get; set; } = [Colors.DimGray];

    /// <summary>How wide the patches of one colour are, in metres.</summary>
    [Export] public float PatchSize { get; set; } = 7f;

    /// <summary>How much the colours of facets next to each other are mixed up: 0 for none.</summary>
    [Export(PropertyHint.Range, "0,1")] public float Scatter { get; set; } = 0.35f;

    /// <summary>How much lighter or darker one facet is than another of its colour.</summary>
    [Export(PropertyHint.Range, "0,0.5")] public float FacetContrast { get; set; } = 0.12f;

    /// <summary>How high the ground seems to roll, in metres. The light falls on it as if it did, but it is flat, so that nothing on it floats or sinks.</summary>
    [Export] public float Relief { get; set; } = 0.3f;

    /// <summary>How far each corner of a facet seems to stick out, in metres.</summary>
    [Export] public float Roughness { get; set; } = 0.06f;

    /// <summary>How far from the middle of an HQ the earth is worn, in metres.</summary>
    [Export] public float WornReach { get; set; } = 6f;

    /// <summary>How far from the middle of a Deposit the earth is bare once it is used up, in metres; 0 for not at all.</summary>
    [Export] public float SpentReach { get; set; }

    /// <summary>How much of the open ground is bare in patches.</summary>
    [Export(PropertyHint.Range, "0,1")] public float BareShare { get; set; } = 0.1f;

    /// <summary>How many shallow craters there are on 1000 square metres, and how wide they are at least and at most.</summary>
    [Export] public float CratersPerThousand { get; set; }
    [Export] public Vector2 CraterRadius { get; set; } = new(0.8f, 2.6f);

    /// <summary>The colours of the first metres beyond the Map, which show where it ends.</summary>
    [ExportGroup("Beyond the Map")]
    [Export] public Color[] Rim { get; set; } = [Colors.DimGray];

    /// <summary>The colours of the land further out.</summary>
    [Export] public Color[] Beyond { get; set; } = [Colors.Gray];

    [Export] public float RimWidth { get; set; } = 1.5f;

    /// <summary>How far the land goes on, in metres. The camera sees about 90 at most.</summary>
    [Export] public float Width { get; set; } = 92f;

    /// <summary>How high the land rises beyond the edge, in metres, and within how many.</summary>
    [Export] public float Rise { get; set; } = 1f;
    [Export] public float RiseReach { get; set; } = 6f;

    /// <summary>How much higher its ridges are, and how far apart.</summary>
    [Export] public float RidgeHeight { get; set; } = 1f;
    [Export] public float RidgeSize { get; set; } = 18f;

    /// <summary>From how far out to how far the land fades to the haze of <see cref="EnvironmentLook.Ground"/>.</summary>
    [Export] public float HazeFrom { get; set; } = 24f;
    [Export] public float HazeTo { get; set; } = 70f;

    /// <summary>A scene with one child for each piece, by the names <see cref="Decoration"/> and <see cref="Scenery"/> use.</summary>
    [ExportGroup("Pieces")]
    [Export] public PackedScene? Pieces { get; set; }

    /// <summary>What lies and grows all over the Map. Keep it low and small, so that nobody takes it for something that blocks or can be gathered.</summary>
    [Export] public LandPieceDefinition[] Decoration { get; set; } = [];

    /// <summary>What lies and grows together on the Map, with open ground between. The first in the list find room first.</summary>
    [Export] public LandGroupDefinition[] Groups { get; set; } = [];

    /// <summary>What stands beyond the Map.</summary>
    [Export] public LandPieceDefinition[] Scenery { get; set; } = [];

    /// <summary>
    /// What the colours of the <see cref="Scenery"/> are mixed with, its alpha saying how much, so that nobody takes a tree or a rock out there for one that can be gathered or cleared.
    /// What glows keeps its own.
    /// </summary>
    [Export] public Color SceneryTint { get; set; } = Colors.Transparent;
}
