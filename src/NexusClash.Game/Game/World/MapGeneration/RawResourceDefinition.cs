using System;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// Editor-authored placement of one Raw resource in an Environment: the Good its Deposits hold,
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
    /// <summary>On which ground its Clusters lie where a clock closes some of it.</summary>
    [Export] public DepositGround Ground { get; set; }
    /// <summary>How many of its Clusters only a Storm lays dry there.</summary>
    [Export] public int DeepClusters { get; set; }
    /// <summary>How many Clusters of it Map settings made for another Environment get.</summary>
    [Export] public int DefaultClusters { get; set; }
    /// <summary>The most Clusters of it Match setup offers.</summary>
    [Export] public int MaxClusters { get; set; }
    /// <summary>How fast Workers fill up at its Deposits, as a share of their usual speed; 0 for a place that is only built on.</summary>
    [Export] public float GatherSpeed { get; set; } = 1f;
    /// <summary>True when its Deposits are dead here, such as petrified trees, and never grow back even if the Good's own do.</summary>
    [Export] public bool IsLifeless { get; set; }
    /// <summary>The width and depth, in cells, of the largest building that stands on its Deposits; 0 when none does. The Map keeps room for it.</summary>
    [Export] public int SiteCells { get; set; }
    /// <summary>How much a Deposit of it holds here; 0 for as much as the Good's own.</summary>
    [Export] public int Yield { get; set; }
    /// <summary>What its Deposits look like in this Environment, a <see cref="Entities.Deposits.Deposit"/> scene; null is the Good's own.</summary>
    [Export] public PackedScene? DepositScene { get; set; }

    public RawResourceRules ToRecord()
    {
        int min = Math.Max(1, DepositsPerClusterMin);
        return new RawResourceRules
        {
            Good = new DefinitionId(Good),
            Deposits = new DepositCountRange(min, Math.Max(min, DepositsPerClusterMax)),
            ClusterRadius = ClusterRadius,
            FormsStarterClusters = FormsStarterClusters,
            PrefersHighGround = PrefersHighGround,
            Ground = Ground,
            DeepClusters = DeepClusters,
            DefaultClusters = DefaultClusters,
            GatherSpeed = GatherSpeed,
            IsLifeless = IsLifeless,
            SiteCells = SiteCells,
            Yield = Yield,
        };
    }
}
