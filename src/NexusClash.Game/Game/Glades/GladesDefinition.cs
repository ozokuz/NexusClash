using System;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored Glades of a Match mode: where they are, what grows round them, what is inside and how one answers. <see cref="GladesRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladesDefinition : Resource
{
    /// <summary>The matched sets of places, in the order the Map looks for them.</summary>
    [Export] public GladeSetDefinition[] Sets { get; set; } = [];

    /// <summary>The least time it takes to get into a Glade as dangerous as <paramref name="danger"/>, in seconds.</summary>
    public int LeastOpenSecondsOf(GladeDanger danger) => Sets.Where(set => set.Danger == danger).Select(set => set.LeastOpenSeconds).DefaultIfEmpty().Max();

    [Export] public GladeCoverDefinition[] Covers { get; set; } = [];

    /// <summary>What can be inside.</summary>
    [Export] public GladeDefinition[] Catalogue { get; set; } = [];

    /// <summary>How long a Worker listens for the second sign, in seconds; 0 in a mode where nobody does.</summary>
    [Export] public int ListenSeconds { get; set; }

    /// <summary>The Good that names exactly what is inside; empty for none.</summary>
    [Export] public string NameGood { get; set; } = string.Empty;

    /// <summary>How much of it that takes.</summary>
    [Export] public int NameAmount { get; set; }

    /// <summary>How many Workers can cut at one lane at once.</summary>
    [Export] public int MostAtLane { get; set; } = 1;

    /// <summary>How a crew answers from a Camp; null where Survey parties do.</summary>
    [Export] public GladeCampDefinition? Camp { get; set; }

    /// <summary>How Survey parties answer; null where a crew does.</summary>
    [Export] public GladeSurveyDefinition? Survey { get; set; }

    public GladesRecord ToRecord() => new()
    {
        Sets = [.. Array.ConvertAll(Sets, set => set.ToRecord())],
        Covers = [.. Array.ConvertAll(Covers, cover => cover.ToRecord())],
        Catalogue = [.. Array.ConvertAll(Catalogue, glade => glade.ToRecord())],
        ListenSeconds = ListenSeconds,
        NamePrice = GladePriceDefinition.ToAmount(NameGood, NameAmount),
        MostAtLane = MostAtLane,
        Camp = Camp?.ToRecord(),
        Survey = Survey?.ToRecord(),
    };
}
