using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Map settings for tests, built on the Standard Map preset authored in match_rules.tres (the
/// game's default Map settings). The game's gdUnit4 suite links this file and checks it against
/// the authored preset.
/// </summary>
internal static class TestMapSettings
{
    /// <summary>The Standard Map preset.</summary>
    public static MapSettings Default { get; } = new(MapShape.Square, 96, 96)
    {
        ElevationLevels = 0,
        ElevationCoverage = 0,
        ObstacleDensity = 0,
        ObstacleBias = 0,
        WoodClusters = 12,
        OreClusters = 12,
        CrystalClusters = 6,
        StarterClustersPerSide = 2,
        ClusterSpread = 0.5f,
        CrystalPrefersHighGround = false
    };

    /// <summary>The Standard Map settings with another Shape, Width and Depth.</summary>
    public static MapSettings Standard(MapShape shape, int width, int depth)
        => Default with { Shape = shape, Width = width, Depth = depth };
}
