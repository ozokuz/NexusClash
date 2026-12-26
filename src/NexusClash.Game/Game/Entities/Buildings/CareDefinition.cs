using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored beds of a building where the hurt get well sooner than at home.</summary>
[GlobalClass]
public sealed partial class CareDefinition : Resource
{
    /// <summary>On when it is for those with a battery; off when it is for all the others.</summary>
    [Export] public bool ForRobots { get; set; }

    /// <summary>On when only those carried in wounded lie here, whoever they are.</summary>
    [Export] public bool OnlyWounded { get; set; }

    [Export] public int Beds { get; set; }

    /// <summary>How much faster than at home one gets well here.</summary>
    [Export] public float Speed { get; set; } = 1f;

    /// <summary>The id of the Good that puts one of them on its feet at once, and how many that takes; empty when nothing does.</summary>
    [Export] public string Remedy { get; set; } = string.Empty;
    [Export] public int RemedyAmount { get; set; } = 1;

    /// <summary>For how many of them it is kept in the building.</summary>
    [Export] public int RemedyKept { get; set; }

    public CareRecord ToRecord() => new()
    {
        ForRobots = ForRobots,
        OnlyWounded = OnlyWounded,
        Beds = Beds,
        Speed = Speed,
        Remedy = Remedy.Length > 0 ? new GoodAmount(new DefinitionId(Remedy), RemedyAmount) : null,
        RemedyKept = RemedyKept,
    };
}
