using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>Editor-authored deed that brings a Side the Breakthrough of a technology, and how the tree puts it. <see cref="DeedRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class DeedDefinition : Resource
{
    /// <summary>What to do, as an order to the player: "Lose {Amount} Units in one Storm". Its numbers go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export(PropertyHint.MultilineText)] public string Text { get; set; } = string.Empty;

    [Export] public DeedKind Kind { get; set; }

    /// <summary>How much of it is enough.</summary>
    [Export] public int Amount { get; set; } = 1;

    [Export] public DeedTally Tally { get; set; }

    [Export] public DeedSpan Span { get; set; }

    /// <summary>In what time, for a deed within a time, or how long, for one that is held.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>Whether all of it has to be of one building, Unit or rival.</summary>
    [Export] public bool IsOfOne { get; set; }

    /// <summary>How long the same one has to be left in peace before it counts again; 0 for no such rule.</summary>
    [Export] public int SecondsApart { get; set; }

    /// <summary>For staying far away: farther than so much of the longer side of the Map, in percent.</summary>
    [Export] public int AwayPercent { get; set; }

    /// <summary>The ids of the Goods it counts with; empty for all.</summary>
    [Export] public string[] Goods { get; set; } = [];

    /// <summary>The <see cref="Text"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Text, this);

    public DeedRecord ToRecord() => new(Kind, Amount)
    {
        Tally = Tally,
        Span = Span,
        Seconds = Seconds,
        IsOfOne = IsOfOne,
        SecondsApart = SecondsApart,
        AwayPercent = AwayPercent,
        Goods = AuthoredIds.ToIds(Goods),
    };
}
