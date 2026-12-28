using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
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
    /// <summary>The number of Clusters of each Raw resource, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Clusters { get; set; } = new();
    [Export] public int StarterClustersPerSide { get; set; }
    [Export(PropertyHint.Range, "0,1,0.01")] public float ClusterSpread { get; set; }
    [Export] public bool PreferHighGround { get; set; }

    /// <summary>How dense the fill is in a world with one, as a <see cref="Simulation.Definitions.FillDensity"/>; -1 for as dense as it usually is in the Match mode.</summary>
    [Export(PropertyHint.Enum, "Usual:-1,Light:0,Medium:1,Dense:2")] public int FillDensity { get; set; } = -1;

    public MapPreset ToPreset() => new(Name, new MapSettings(Shape, Width, Depth)
    {
        ElevationLevels = ElevationLevels,
        ElevationCoverage = ElevationCoverage,
        ObstacleDensity = ObstacleDensity,
        ObstacleBias = ObstacleBias,
        Clusters = [.. Clusters.Select(raw => new ClusterCount(new DefinitionId(raw.Key), raw.Value))],
        StarterClustersPerSide = StarterClustersPerSide,
        ClusterSpread = ClusterSpread,
        PreferHighGround = PreferHighGround,
        FillDensity = FillDensity < 0 ? null : (FillDensity)FillDensity,
    }, IsBuiltIn: true);
}
