using System.Collections.Generic;

using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Whether a generated Cluster belongs near one side's HQ or is open to both sides.</summary>
public enum ClusterRole
{
    /// <summary>A Cluster within easy reach of <see cref="GeneratedCluster.Side"/>'s HQ.</summary>
    Starter = 0,

    /// <summary>A Cluster away from both HQs that either side may claim.</summary>
    Contested = 1
}

/// <summary>A Cluster the generator placed: its Raw resource, role and Deposit positions on the ground.</summary>
public sealed record GeneratedCluster(
    DefinitionId Good,
    ClusterRole Role,
    SideId? Side,
    IReadOnlyList<Vector3> Deposits)
{
    /// <summary>True when it lies in a hollow that only a Storm lays dry (<see cref="RawResourceRules.DeepClusters"/>).</summary>
    public bool IsDeep { get; init; }
}
