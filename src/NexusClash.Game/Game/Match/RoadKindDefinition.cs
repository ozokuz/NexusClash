using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored kind of road: what it costs and how fast one goes there.</summary>
[GlobalClass]
public sealed partial class RoadKindDefinition : RoadToolDefinition
{
    /// <summary>What it may be paid with: the first one the Side can pay is taken. None when it is free.</summary>
    [Export] public RoadPriceDefinition[] Prices { get; set; } = [];

    /// <summary>How long one Worker takes to lay a cell; 0 for one that is there as soon as it is drawn.</summary>
    [Export] public float DigSeconds { get; set; }

    /// <summary>After how long without anybody on it a cell of it is gone; 0 for one that stays.</summary>
    [Export] public float LastsSeconds { get; set; }

    /// <summary>How fast a Unit on foot goes there, as a share of its speed on open ground.</summary>
    [Export] public float FootSpeed { get; set; }

    /// <summary>How fast a Cart goes there, as a share of its speed on a Dirt road.</summary>
    [Export] public float CartSpeed { get; set; }

    public RoadKindRecord ToRecord() => new()
    {
        Prices = [.. Array.ConvertAll(Prices, price => price.ToRecord())],
        DigSeconds = DigSeconds,
        LastsSeconds = LastsSeconds,
        FootSpeed = FootSpeed,
        CartSpeed = CartSpeed,
    };
}
