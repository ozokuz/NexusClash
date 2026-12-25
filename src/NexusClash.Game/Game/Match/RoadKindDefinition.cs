using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored kind of road: how the build bar shows it, what it costs and how fast one goes there.</summary>
[GlobalClass]
public sealed partial class RoadKindDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is good for and its catch, for the tooltip in the build bar.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What it may be paid with: the first one the Side can pay is taken. None when it is free.</summary>
    [Export] public RoadPriceDefinition[] Prices { get; set; } = [];

    /// <summary>How long one Worker takes to lay a cell.</summary>
    [Export] public float DigSeconds { get; set; }

    /// <summary>How fast a Unit on foot goes there, as a share of its speed on open ground.</summary>
    [Export] public float FootSpeed { get; set; }

    /// <summary>How fast a Cart goes there, as a share of its speed on a Dirt road.</summary>
    [Export] public float CartSpeed { get; set; }

    public RoadKindRecord ToRecord() => new()
    {
        Prices = [.. Array.ConvertAll(Prices, price => price.ToRecord())],
        DigSeconds = DigSeconds,
        FootSpeed = FootSpeed,
        CartSpeed = CartSpeed,
    };
}
