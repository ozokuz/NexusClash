using Godot;

namespace NexusClash.World.Environments;

/// <summary>
/// How an Environment's Maps look: sky, ambient light and fog, the sun, the ground and the Obstacles. Its
/// Deposits look as their Goods do, unless a <see cref="MapGeneration.RawResourceDefinition"/> gives them a
/// scene of their own. None of it changes how a match plays.
/// </summary>
[GlobalClass]
public sealed partial class EnvironmentLook : Resource
{
    /// <summary>
    /// Sky, ambient light, fog, tonemapping, SSAO and glow. The graphics quality switches SSAO and glow
    /// and sets their strength (<see cref="ArenaEnvironmentBuilder.ApplyQuality"/>).
    /// </summary>
    [Export] public Godot.Environment? Atmosphere { get; set; }

    [Export] public Color SunColor { get; set; } = Colors.White;
    [Export] public float SunEnergy { get; set; } = 1f;
    [Export] public Vector3 SunRotationDegrees { get; set; }

    /// <summary>
    /// What the ground, its Cliffs and the land beyond are drawn with. The mesh has no texture coordinates; with a <see cref="Land"/>, each
    /// corner has the colour of its facet, and in its alpha how far it hasn't faded (land.gdshader shows both).
    /// </summary>
    [Export] public Material? Ground { get; set; }

    /// <summary>The facets of the ground, what lies and grows on it, and the land beyond the Map; null for a bare Map that ends where it ends.</summary>
    [Export] public LandLook? Land { get; set; }

    /// <summary>What an Obstacle without a scene in <see cref="ObstacleScenes"/> is made of; it is drawn as a box.</summary>
    [Export] public Material? Obstacles { get; set; }

    /// <summary>
    /// The scene of each Obstacle by its size (X, height, Z), one of the shapes in match_rules.tres. Its
    /// origin is the middle of the Obstacle's base. With a <see cref="Land"/> the ground goes on under it; without one there is a hole of that size.
    /// </summary>
    [Export] public Godot.Collections.Dictionary<Vector3, PackedScene> ObstacleScenes { get; set; } = new();

    /// <summary>The scene of each building that looks different there, by its id: one built of rubble where no grass grows.</summary>
    [Export] public Godot.Collections.Dictionary<string, PackedScene> BuildingScenes { get; set; } = new();

    /// <summary>What those look like on the build bar, by the same ids.</summary>
    [Export] public Godot.Collections.Dictionary<string, Texture2D> BuildingPreviews { get; set; } = new();
}
