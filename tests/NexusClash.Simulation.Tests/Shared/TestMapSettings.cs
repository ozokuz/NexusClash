using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Map settings for tests, built on the Standard Map preset the game ships (<see cref="ShippedData"/>), its default Map settings.</summary>
internal static class TestMapSettings
{
    /// <summary>The Standard Map preset.</summary>
    public static MapSettings Default => ShippedData.Rules.StandardMap;

    /// <summary>The built-in Map presets.</summary>
    public static (string Name, MapSettings Map)[] BuiltIn =>
    [
        ("Standard", Default),
        ("Open field", Standard(MapShape.Rectangle, 128, 96) with { Clusters = Clusters(wood: 14, ore: 14), ClusterSpread = 0.6f }),
        ("Highlands", Standard(MapShape.Square, 112, 112) with { ElevationLevels = 2, ElevationCoverage = 40, ObstacleDensity = 15, PreferHighGround = true }),
        ("Maze", Standard(MapShape.Square, 112, 112) with { ObstacleDensity = 70, ObstacleBias = 80 }),
    ];

    /// <summary>The Standard Map preset's Clusters, with other counts where given.</summary>
    public static ValueList<ClusterCount> Clusters(int? wood = null, int? ore = null, int? crystal = null) =>
        [new ClusterCount(ShippedGoods.Wood, wood ?? Default.ClustersOf(ShippedGoods.Wood)), new ClusterCount(ShippedGoods.Ore, ore ?? Default.ClustersOf(ShippedGoods.Ore)), new ClusterCount(ShippedGoods.Crystal, crystal ?? Default.ClustersOf(ShippedGoods.Crystal))];

    /// <summary>The Standard Map settings with another Shape, Width and Depth.</summary>
    public static MapSettings Standard(MapShape shape, int width, int depth)
        => Default with { Shape = shape, Width = width, Depth = depth };
}
