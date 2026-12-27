using System;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Peoples;

/// <summary>Editor-authored neutral peoples of a Match mode, and what holds for all of them. <see cref="PeoplesRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PeoplesDefinition : Resource
{
    /// <summary>The places a Map keeps free for their settlements.</summary>
    [Export] public PlaceSetDefinition Places { get; set; } = null!;

    /// <summary>How many a match has at most.</summary>
    [Export] public int Count { get; set; }

    /// <summary>The most they can like a Side.</summary>
    [Export] public int MostLiking { get; set; }

    /// <summary>From which liking on they fly a flag.</summary>
    [Export] public int FlagLiking { get; set; }

    /// <summary>The Renown a flag is worth while it is up.</summary>
    [Export] public int FlagRenown { get; set; }

    /// <summary>For how many Weather cycles they bear a grudge.</summary>
    [Export] public int GrudgeCycles { get; set; }

    /// <summary>The Renown an attack on them costs.</summary>
    [Export] public int AttackRenown { get; set; }

    /// <summary>How much less they all like a Side that is the first to cross the border of another.</summary>
    [Export] public int BorderLiking { get; set; }

    /// <summary>How many of the last changes of a liking one can read.</summary>
    [Export] public int NotesKept { get; set; } = 1;

    /// <summary>How a match is won by Renown; null when it can't be.</summary>
    [Export] public RenownVictoryDefinition? Victory { get; set; }

    [Export] public NeutralPeopleDefinition[] Catalogue { get; set; } = [];

    public PeoplesRecord ToRecord() => new()
    {
        Places = Places.ToRecord(),
        Count = Count,
        MostLiking = MostLiking,
        FlagLiking = FlagLiking,
        FlagRenown = FlagRenown,
        GrudgeCycles = GrudgeCycles,
        AttackRenown = AttackRenown,
        BorderLiking = BorderLiking,
        NotesKept = NotesKept,
        Victory = Victory?.ToRecord(),
        Catalogue = [.. Array.ConvertAll(Catalogue, each => each.ToRecord())],
    };
}
