using NexusClash.Simulation.Definitions;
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
        Clusters = Clusters(wood: 12, ore: 12, crystal: 6),
        StarterClustersPerSide = 2,
        ClusterSpread = 0.5f,
        PreferHighGround = false
    };

    /// <summary>The Standard Map preset's Clusters, with other counts where given.</summary>
    public static ValueList<ClusterCount> Clusters(int wood = 12, int ore = 12, int crystal = 6) =>
        [new ClusterCount(new DefinitionId("wood"), wood), new ClusterCount(new DefinitionId("ore"), ore), new ClusterCount(new DefinitionId("crystal"), crystal)];

    /// <summary>The Standard Map settings with another Shape, Width and Depth.</summary>
    public static MapSettings Standard(MapShape shape, int width, int depth)
        => Default with { Shape = shape, Width = width, Depth = depth };
}
