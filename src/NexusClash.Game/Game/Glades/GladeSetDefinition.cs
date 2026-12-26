using System;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored matched sets of Glades of one danger. <see cref="GladeSetRecord"/> has them in full.</summary>
[GlobalClass]
public sealed partial class GladeSetDefinition : Resource
{
    [Export] public GladeDanger Danger { get; set; } = GladeDanger.Quiet;

    /// <summary>Where they are. Its cells are the whole Glade with its Cover, and its use is a name no other set of the mode has.</summary>
    [Export] public PlaceSetDefinition? Places { get; set; }

    /// <summary>How many cells thick the Cover is.</summary>
    [Export] public int Ring { get; set; } = 3;

    /// <summary>How many sets a match with few Glades has.</summary>
    [Export] public int Few { get; set; }

    /// <summary>The same with many.</summary>
    [Export] public int Many { get; set; }

    /// <summary>How long it takes at least to get in by whatever way, in seconds.</summary>
    [Export] public int LeastOpenSeconds { get; set; }

    public GladeSetRecord ToRecord() => new()
    {
        Danger = Danger,
        Places = Places?.ToRecord() ?? throw new InvalidOperationException("A set of Glades has no Places."),
        Ring = Ring,
        Few = Few,
        Many = Many,
        LeastOpenSeconds = LeastOpenSeconds,
    };
}
