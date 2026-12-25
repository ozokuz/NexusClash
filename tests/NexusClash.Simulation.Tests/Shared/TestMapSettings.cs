using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Map settings for tests, built on the Standard Map preset the game ships (<see cref="ShippedData"/>), its default Map settings.</summary>
internal static class TestMapSettings
{
    /// <summary>The Standard Map preset.</summary>
    public static MapSettings Default => ShippedData.Rules.StandardMap;

    /// <summary>The Standard Map preset's Clusters, with other counts where given.</summary>
    public static ValueList<ClusterCount> Clusters(int? wood = null, int? ore = null, int? crystal = null) =>
        [new ClusterCount(ShippedGoods.Wood, wood ?? Default.ClustersOf(ShippedGoods.Wood)), new ClusterCount(ShippedGoods.Ore, ore ?? Default.ClustersOf(ShippedGoods.Ore)), new ClusterCount(ShippedGoods.Crystal, crystal ?? Default.ClustersOf(ShippedGoods.Crystal))];

    /// <summary>The Standard Map settings with another Shape, Width and Depth.</summary>
    public static MapSettings Standard(MapShape shape, int width, int depth)
        => Default with { Shape = shape, Width = width, Depth = depth };
}
