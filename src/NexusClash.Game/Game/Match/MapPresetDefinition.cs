using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

/// <summary>
/// An editor-authored built-in Map preset in match_rules.tres: its name and Map settings. The first
/// built-in Map preset is Standard, and its Map settings are the default Map settings.
/// </summary>
[GlobalClass]
public sealed partial class MapPresetDefinition : Resource
{
    [Export] public string Name { get; set; } = string.Empty;
    [Export] public MapShape Shape { get; set; }
    [Export] public int Width { get; set; }
    [Export] public int Depth { get; set; }
    [Export] public int ElevationLevels { get; set; }
    [Export] public int ElevationCoverage { get; set; }
    [Export] public int ObstacleDensity { get; set; }
    [Export] public int ObstacleBias { get; set; }
    [Export] public int WoodClusters { get; set; }
    [Export] public int OreClusters { get; set; }
    [Export] public int CrystalClusters { get; set; }
    [Export] public int StarterClustersPerSide { get; set; }
    [Export(PropertyHint.Range, "0,1,0.01")] public float ClusterSpread { get; set; }
    [Export] public bool CrystalPrefersHighGround { get; set; }

    public MapPreset ToPreset() => new(Name, new MapSettings(Shape, Width, Depth)
    {
        ElevationLevels = ElevationLevels,
        ElevationCoverage = ElevationCoverage,
        ObstacleDensity = ObstacleDensity,
        ObstacleBias = ObstacleBias,
        WoodClusters = WoodClusters,
        OreClusters = OreClusters,
        CrystalClusters = CrystalClusters,
        StarterClustersPerSide = StarterClustersPerSide,
        ClusterSpread = ClusterSpread,
        CrystalPrefersHighGround = CrystalPrefersHighGround,
    }, IsBuiltIn: true);
}
