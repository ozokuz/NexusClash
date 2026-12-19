using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.World.MapGeneration;

/// <summary>Whether a generated Cluster belongs near one side's HQ or is open to both sides.</summary>
public enum ClusterRole
{
    /// <summary>A Wood or Ore Cluster within easy reach of <see cref="GeneratedCluster.Side"/>'s HQ.</summary>
    Starter = 0,

    /// <summary>A Cluster away from both HQs that either side may claim.</summary>
    Contested = 1
}

/// <summary>A Cluster the generator placed: its Raw resource, role and Deposit positions on the ground.</summary>
public sealed record GeneratedCluster(
    RawResourceType Type,
    ClusterRole Role,
    SideId? Side,
    IReadOnlyList<Vector3> Deposits);
