using System;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.World.MapGeneration;

namespace NexusClash.World.Environments;

/// <summary>
/// Editor-authored Environment: how Match setup shows it, what its Maps hold and what it looks like. A new
/// one is a Resource of this kind listed in environment_catalog.tres (docs/environments.md).
/// </summary>
[GlobalClass]
public sealed partial class EnvironmentDefinition : Resource
{
    /// <summary>The stable id Match settings, presets and Replays name it by.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What playing there is like, in one sentence.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The Raw resources its Maps have Clusters of, in the order Match setup lists them. Reordering
    /// them changes the Map a Map seed generates.
    /// </summary>
    [Export] public RawResourceDefinition[] RawResources { get; set; } = [];

    /// <summary>The most Elevation levels Match setup offers for its Maps; 0 allows only Flat ones.</summary>
    [Export(PropertyHint.Range, "0,3")] public int MaxElevationLevels { get; set; }

    [Export] public EnvironmentLook? Look { get; set; }

    /// <summary>The most Clusters of <paramref name="good"/> Match setup offers; 0 when it is no Raw resource here.</summary>
    public int MaxClustersOf(DefinitionId good) => FindRawResource(good)?.MaxClusters ?? 0;

    /// <summary>How its Clusters of <paramref name="good"/> are authored; null when it has none.</summary>
    public RawResourceDefinition? FindRawResource(DefinitionId good) => Array.Find(RawResources, raw => raw.Good == good.Value);

    public EnvironmentRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        RawResources = [.. RawResources.Select(raw => raw.ToRecord())],
        MaxElevationLevels = MaxElevationLevels,
    };
}
