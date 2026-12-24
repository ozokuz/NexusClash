using System;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// Editor-authored placement of one Raw resource in match_rules.tres: the Good its Deposits hold,
/// the size of its Clusters and where they go. Match setup shows one Cluster control for each.
/// </summary>
[GlobalClass]
public sealed partial class RawResourceDefinition : Resource
{
    /// <summary>The id of the Good its Deposits hold.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int DepositsPerClusterMin { get; set; }
    [Export] public int DepositsPerClusterMax { get; set; }
    [Export] public float ClusterRadius { get; set; }
    /// <summary>True when each Side is guaranteed some of its Clusters near the HQ.</summary>
    [Export] public bool FormsStarterClusters { get; set; }
    /// <summary>True when the Map settings can send its Clusters to High ground first.</summary>
    [Export] public bool PrefersHighGround { get; set; }
    /// <summary>The most Clusters of it Match setup offers.</summary>
    [Export] public int MaxClusters { get; set; }

    public RawResourceRules ToRules()
    {
        int min = Math.Max(1, DepositsPerClusterMin);
        return new RawResourceRules
        {
            Good = new DefinitionId(Good),
            Deposits = new DepositCountRange(min, Math.Max(min, DepositsPerClusterMax)),
            ClusterRadius = ClusterRadius,
            FormsStarterClusters = FormsStarterClusters,
            PrefersHighGround = PrefersHighGround,
            MaxClusters = MaxClusters,
        };
    }
}
