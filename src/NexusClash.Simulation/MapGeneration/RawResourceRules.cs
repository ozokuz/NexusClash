using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How the generator places the Clusters of one Raw resource; the Map settings say how many.</summary>
public sealed record RawResourceRules
{
    /// <summary>The Good its Deposits hold.</summary>
    public required DefinitionId Good { get; init; }

    /// <summary>How many Deposits each Cluster holds.</summary>
    public required DepositCountRange Deposits { get; init; }

    /// <summary>How far a Cluster's Deposits spread from its centre, in metres.</summary>
    public required float ClusterRadius { get; init; }

    /// <summary>
    /// True when each Side is guaranteed <see cref="MapSettings.StarterClustersPerSide"/> of its
    /// Clusters within easy reach of the HQ.
    /// </summary>
    public bool FormsStarterClusters { get; init; }

    /// <summary>True when its Clusters go on High ground first while <see cref="MapSettings.PreferHighGround"/> is on.</summary>
    public bool PrefersHighGround { get; init; }

    /// <summary>The most Clusters Match setup lets the Host choose.</summary>
    public int MaxClusters { get; init; }

    /// <summary>The Good's id in words, for the generator's failure reasons: "Wood" for <c>wood</c>.</summary>
    internal string Name => char.ToUpperInvariant(Good.Value[0]) + Good.Value[1..].Replace('_', ' ');
}
