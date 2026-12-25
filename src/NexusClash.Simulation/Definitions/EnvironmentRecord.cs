using System;
using System.Linq;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// An Environment: the world a match is played in, as data. The Map generator reads what lies on its
/// ground. A system that works differently between worlds reads a value of this record; nothing compares
/// its <see cref="Id"/>.
/// </summary>
public sealed record EnvironmentRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>
    /// The Raw resources its Maps have Clusters of, and which of them form Starter Clusters. The generator
    /// draws them in this order, so reordering them changes every Map.
    /// </summary>
    public required ValueList<RawResourceRules> RawResources { get; init; }

    /// <summary>The most Elevation levels its Maps may have above the base; 0 allows only Flat ones.</summary>
    public int MaxElevationLevels { get; init; }

    /// <summary>How fast Workers gather <paramref name="good"/> from its Deposits here, as a share of their usual speed; 0 when they can't.</summary>
    public float GatherSpeedOf(DefinitionId good)
    {
        foreach (RawResourceRules raw in RawResources)
        {
            if (raw.Good == good)
            {
                return raw.GatherSpeed;
            }
        }

        return 1f;
    }

    /// <summary>True when the Deposits of <paramref name="good"/> are dead matter here and never grow back.</summary>
    public bool IsLifeless(DefinitionId good) => RawResources.Any(raw => raw.Good == good && raw.IsLifeless);

    /// <summary><paramref name="rules"/> for a Map of this Environment.</summary>
    public MapGenerationRules ApplyTo(MapGenerationRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules with { RawResources = RawResources, MaxElevationLevels = MaxElevationLevels };
    }

    /// <summary>
    /// <paramref name="map"/> for this Environment, for Map settings and Map presets, which don't name one:
    /// Clusters of its own Raw resources, in its order, as many as <paramref name="map"/> has or else its
    /// default, and no more Elevation levels than it allows. Settings that fit already stay equal.
    /// </summary>
    public MapSettings Fit(MapSettings map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map with
        {
            Clusters =
            [
                .. RawResources.Select(raw => new ClusterCount(
                    raw.Good, map.Clusters.Any(clusters => clusters.Good == raw.Good) ? map.ClustersOf(raw.Good) : raw.DefaultClusters)),
            ],
            ElevationLevels = Math.Min(map.ElevationLevels, MaxElevationLevels),
        };
    }
}
