namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The Map settings the generator reads. Width runs along world X and Depth along world Z, both in
/// metres. Unset values are zero (no Clusters, Flat, no Obstacles); the default Map settings are the
/// Standard Map preset authored in match_rules.tres (<c>MatchSettings.Default.Map</c>).
/// </summary>
public sealed record MapSettings(MapShape Shape, int Width, int Depth)
{
    /// <summary>The most Elevation levels above the base a Map can have.</summary>
    public const int MaxElevationLevels = 3;

    /// <summary>How many Elevation levels stand above the base: 0 is Flat, up to <see cref="MaxElevationLevels"/>.</summary>
    public int ElevationLevels { get; init; }

    /// <summary>Roughly what percentage of the Map is raised above the base level; 0 keeps it Flat.</summary>
    public int ElevationCoverage { get; init; }

    /// <summary>True when the Map has no Elevation: no levels, or nothing raised.</summary>
    public bool IsFlat => ElevationLevels <= 0 || ElevationCoverage <= 0;

    /// <summary>Obstacle density, from an open field (0) to the highest density (100).</summary>
    public int ObstacleDensity { get; init; }

    /// <summary>Obstacle bias, from spread across the Map (0) to gathered between the HQs (100).</summary>
    public int ObstacleBias { get; init; }

    /// <summary>Total Wood Clusters on the Map, including each side's Starter Wood Clusters.</summary>
    public int WoodClusters { get; init; }

    /// <summary>Total Ore Clusters on the Map, including each side's Starter Ore Clusters.</summary>
    public int OreClusters { get; init; }

    /// <summary>Total Crystal Clusters on the Map.</summary>
    public int CrystalClusters { get; init; }

    /// <summary>Guaranteed Starter Wood and Starter Ore Clusters within easy reach of each HQ.</summary>
    public int StarterClustersPerSide { get; init; }

    /// <summary>
    /// Where non-starter Clusters gather: 0 pulls them toward the HQs, 1 pulls them toward the
    /// contested middle.
    /// </summary>
    public float ClusterSpread { get; init; }

    /// <summary>When true, Crystal Clusters prefer High ground; ignored on flat Maps.</summary>
    public bool CrystalPrefersHighGround { get; init; }

    /// <summary>Depth after the Shape is applied: a Square ignores Depth and uses Width.</summary>
    public int EffectiveDepth => Shape == MapShape.Square ? Width : Depth;
}
