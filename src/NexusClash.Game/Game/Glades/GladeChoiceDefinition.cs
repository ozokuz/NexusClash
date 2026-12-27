using System;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades;

/// <summary>Editor-authored Choice in a Glade. <see cref="GladeChoiceRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeChoiceDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case, its own within the Glade.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What one gets, with its numbers as <see cref="DataText"/> says.</summary>
    [Export] public string Description { get; set; } = string.Empty;

    /// <summary>How many it takes at the Camp.</summary>
    [Export] public int Crew { get; set; } = 1;

    /// <summary>How long that many take, in seconds.</summary>
    [Export] public int Seconds { get; set; }
    [Export] public GladePriceDefinition[] Price { get; set; } = [];

    /// <summary>The least a Survey party can put down for it, where Sides pay the price together; 0 when the first has to pay all.</summary>
    [Export] public int LeastShare { get; set; }

    /// <summary>On when two Sides can give this answer together.</summary>
    [Export] public bool CanShare { get; set; }

    /// <summary>The kind of people one deals with here, by id; empty when nobody is asked.</summary>
    [Export] public string TalksTo { get; set; } = string.Empty;

    /// <summary>The id of the Faction that alone sees it; empty for a Choice that everybody has.</summary>
    [Export] public string Faction { get; set; } = string.Empty;

    /// <summary>How it looks to whoever lives beside the Glade.</summary>
    [Export] public GladeManner Manner { get; set; }

    /// <summary>How often it can be given.</summary>
    [Export] public int Times { get; set; } = 1;

    /// <summary>On when the crew has to stay until the clock runs out.</summary>
    [Export] public bool HoldsToClock { get; set; }

    /// <summary>On when one and the same crew has to be there from start to end.</summary>
    [ExportGroup("Crew")]
    [Export] public bool KeepsCrew { get; set; }

    /// <summary>On when anybody who moves inside meanwhile runs the clock out.</summary>
    [Export] public bool NeedsStillness { get; set; }

    /// <summary>For how long after a Storm began the bar fills, in seconds; 0 for always.</summary>
    [Export] public int StormSeconds { get; set; }

    /// <summary>On when there have to be two lanes.</summary>
    [Export] public bool NeedsSecondLane { get; set; }

    /// <summary>How many can work for it unharmed; 0 for no limit.</summary>
    [Export] public int MostCrew { get; set; }

    /// <summary>On when the other Choices are left after it.</summary>
    [Export] public bool LeavesOthers { get; set; }

    /// <summary>How many fighters it takes in place of a crew; 0 for an answer without force.</summary>
    [ExportGroup("Force")]
    [Export] public int Fighters { get; set; }

    /// <summary>How far from the Glade those can stand, in metres.</summary>
    [Export] public float FightersReach { get; set; }

    /// <summary>On for the answer of whoever beats the last creature.</summary>
    [Export] public bool BeatsCreatures { get; set; }

    [ExportGroup("")]
    [Export] public EventEffectDefinition[] Effects { get; set; } = [];

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public GladeChoiceRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Crew = Crew,
        Seconds = Seconds,
        Price = [.. Array.ConvertAll(Price, price => price.ToRecord())],
        LeastShare = LeastShare,
        CanShare = CanShare,
        Faction = Faction.Length > 0 ? new DefinitionId(Faction) : null,
        Manner = Manner,
        Times = Times,
        HoldsToClock = HoldsToClock,
        KeepsCrew = KeepsCrew,
        NeedsStillness = NeedsStillness,
        StormSeconds = StormSeconds,
        NeedsSecondLane = NeedsSecondLane,
        MostCrew = MostCrew,
        LeavesOthers = LeavesOthers,
        Fighters = Fighters,
        FightersReach = FightersReach,
        BeatsCreatures = BeatsCreatures,
        TalksTo = TalksTo.Length > 0 ? new DefinitionId(TalksTo) : null,
        Effects = [.. Array.ConvertAll(Effects, effect => effect.ToRecord())],
    };
}
