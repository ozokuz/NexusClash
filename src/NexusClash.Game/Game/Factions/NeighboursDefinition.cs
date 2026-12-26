using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored rule of a Faction whose buildings help those of their Side they touch, more so when the two fit.
/// <see cref="NeighboursRecord"/> has the rule in full.
/// </summary>
[GlobalClass]
public sealed partial class NeighboursDefinition : Resource
{
    /// <summary>What a neighbour that doesn't fit adds to a building's bonus.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float Share { get; set; }

    /// <summary>What a neighbour that fits adds.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float FittingShare { get; set; }

    /// <summary>How many neighbours count at most.</summary>
    [Export] public int MostCounted { get; set; } = 1;

    /// <summary>The least damage a building takes, whatever its neighbours save it, as a share of 1.</summary>
    [Export(PropertyHint.Range, "0.01,1,0.01")] public float LeastDamageTaken { get; set; } = 0.04f;

    /// <summary>The buildings that fit each other, each pair once.</summary>
    [Export] public FittingPairDefinition[] Fitting { get; set; } = [];

    public NeighboursRecord ToRecord() => new()
    {
        Share = Share,
        FittingShare = FittingShare,
        MostCounted = MostCounted,
        LeastDamageTaken = LeastDamageTaken,
        Fitting = [.. Array.ConvertAll(Fitting, pair => pair.ToRecord())],
    };
}
