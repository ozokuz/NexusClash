using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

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

    /// <summary>
    /// Total Clusters of each Raw resource on the Map, including each side's Starter Clusters, in the
    /// order of <see cref="MapGenerationRules.RawResources"/>. A Raw resource left out has none.
    /// </summary>
    public ValueList<ClusterCount> Clusters { get; init; } = [];

    /// <summary>Guaranteed Clusters within easy reach of each HQ, of every Raw resource that forms Starter Clusters.</summary>
    public int StarterClustersPerSide { get; init; }

    /// <summary>
    /// Where non-starter Clusters gather: 0 pulls them toward the HQs, 1 pulls them toward the
    /// contested middle.
    /// </summary>
    public float ClusterSpread { get; init; }

    /// <summary>
    /// When true, the Clusters of every Raw resource that prefers High ground
    /// (<see cref="RawResourceRules.PrefersHighGround"/>) go there first; ignored on flat Maps.
    /// </summary>
    public bool PreferHighGround { get; init; }

    /// <summary>How dense what covers the Map is; null for as dense as that usually is in the world and Match mode (<see cref="FillRecord.UsualDensity"/>), and in open country.</summary>
    public FillDensity? FillDensity { get; init; }

    /// <summary>Depth after the Shape is applied: a Square ignores Depth and uses Width.</summary>
    public int EffectiveDepth => Shape == MapShape.Square ? Width : Depth;

    /// <summary>How many Clusters of <paramref name="good"/> the Map has, Starter Clusters included.</summary>
    public int ClustersOf(DefinitionId good)
    {
        foreach (ClusterCount clusters in Clusters)
        {
            if (clusters.Good == good)
            {
                return clusters.Count;
            }
        }

        return 0;
    }

    /// <summary>These settings with <paramref name="count"/> Clusters of <paramref name="good"/>, in its place in the list or at the end.</summary>
    public MapSettings WithClusters(DefinitionId good, int count)
    {
        List<ClusterCount> clusters = [.. Clusters];
        int index = clusters.FindIndex(c => c.Good == good);
        if (index < 0)
        {
            clusters.Add(new ClusterCount(good, count));
        }
        else
        {
            clusters[index] = new ClusterCount(good, count);
        }

        return this with { Clusters = [.. clusters] };
    }
}
