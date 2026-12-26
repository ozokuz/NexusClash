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

    /// <summary>On when two Sides can give this answer together.</summary>
    [Export] public bool CanShare { get; set; }

    /// <summary>The kind of people one deals with here, by id; empty when nobody is asked.</summary>
    [Export] public string TalksTo { get; set; } = string.Empty;

    /// <summary>On when the other Choices are left after it.</summary>
    [Export] public bool LeavesOthers { get; set; }

    /// <summary>How often it can be given.</summary>
    [Export] public int Times { get; set; } = 1;
    [Export] public EventEffectDefinition[] Effects { get; set; } = [];

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public GladeChoiceRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Crew = Crew,
        Seconds = Seconds,
        Price = [.. Array.ConvertAll(Price, price => price.ToRecord())],
        CanShare = CanShare,
        TalksTo = TalksTo.Length > 0 ? new DefinitionId(TalksTo) : null,
        LeavesOthers = LeavesOthers,
        Times = Times,
        Effects = [.. Array.ConvertAll(Effects, effect => effect.ToRecord())],
    };
}
