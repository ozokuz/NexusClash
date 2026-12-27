using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>Rows of crates that a fire eats, for whoever carries them out. <see cref="EmptyRows"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EmptyRowsDefinition : ContestDefinition
{
    /// <summary>In the order they burn, the finest first.</summary>
    [Export] public CrateRowDefinition[] Rows { get; set; } = [];
    [Export] public int CratesPerRow { get; set; }

    /// <summary>How long the fire needs for a row.</summary>
    [Export] public int RowSeconds { get; set; }

    /// <summary>The ids of the Goods that hold the fire up, for each load of <see cref="BucketAmount"/> by <see cref="BucketSeconds"/>.</summary>
    [Export] public string[] Buckets { get; set; } = [];
    [Export] public int BucketAmount { get; set; }
    [Export] public int BucketSeconds { get; set; }

    public override ContestRules ToRecord() => new EmptyRows([.. Array.ConvertAll(Rows, row => row.ToRecord())], CratesPerRow, RowSeconds, AuthoredIds.ToIds(Buckets), BucketAmount, BucketSeconds);
}
