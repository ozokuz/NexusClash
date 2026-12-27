using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades;

/// <summary>Editor-authored inside of a Glade: what players read and see of it, and the parts it is made of. <see cref="GladeRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>One line about what one finds.</summary>
    [Export] public string Description { get; set; } = string.Empty;

    /// <summary>What happens when nobody answers, with its numbers as <see cref="DataText"/> says; empty for nothing.</summary>
    [Export] public string ClockText { get; set; } = string.Empty;

    [Export] public GladeDanger Danger { get; set; } = GladeDanger.Quiet;
    [Export] public GladeSignDefinition? Sign { get; set; }

    /// <summary>What stands in the middle, a <see cref="World.Glades.GladeProp"/>; null for nothing.</summary>
    [Export] public PackedScene? Prop { get; set; }

    /// <summary>How many cells that covers, along x and z.</summary>
    [Export] public Vector2I FootprintCells { get; set; }

    [Export] public GladeChoiceDefinition[] Choices { get; set; } = [];
    [Export] public GladeClockDefinition? Clock { get; set; }

    /// <summary>On when what is inside shows the way to the nearest Perilous Glade.</summary>
    [Export] public bool PointsToPeril { get; set; }

    /// <summary>What happens as soon as it is open.</summary>
    [Export] public EventEffectDefinition[] AtOpen { get; set; } = [];

    /// <summary>What Glades have in common that are one place with something else inside; empty for a place of its own.</summary>
    [Export] public string Centre { get; set; } = string.Empty;

    /// <summary>How many Survey parties can answer it; 0 for what the mode says.</summary>
    [Export] public int MostAnswers { get; set; }

    /// <summary>The ids of the Environments it is in; empty for all.</summary>
    [Export] public string[] Environments { get; set; } = [];

    /// <summary>The Formats it is in; empty for all.</summary>
    [Export] public Godot.Collections.Array<MatchFormat> Formats { get; set; } = [];

    /// <summary>What it is like, for what goes together when a Glade is put together from parts.</summary>
    [Export] public string[] Tags { get; set; } = [];

    /// <summary>What it is worth, in points.</summary>
    [Export] public int Value { get; set; }

    /// <summary>All it does, whenever that is.</summary>
    public IEnumerable<EventEffectDefinition> Effects => AtOpen.Concat(Choices.SelectMany(choice => choice.Effects)).Concat(Clock?.AtEnd ?? []).SelectMany(effect => effect.WithParts());

    /// <summary>True for one that hears cases of one Side against another.</summary>
    public bool IsCourt => Effects.Any(effect => effect is SettleCaseDefinition);

    /// <summary>The <see cref="ClockText"/> with its numbers.</summary>
    public string DescribeClock() => DataText.Fill(ClockText, this);

    public GladeChoiceDefinition? Find(DefinitionId choice) => Array.Find(Choices, each => each.Id == choice.Value);

    public GladeRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Danger = Danger,
        Sign = Sign?.ToRecord() ?? throw new InvalidOperationException($"Glade \"{Id}\" has no Sign."),
        WidthCells = FootprintCells.X,
        DepthCells = FootprintCells.Y,
        Choices = [.. Array.ConvertAll(Choices, choice => choice.ToRecord())],
        Clock = Clock?.ToRecord(),
        PointsToPeril = PointsToPeril,
        AtOpen = [.. Array.ConvertAll(AtOpen, effect => effect.ToRecord())],
        Centre = Centre.Length > 0 ? new DefinitionId(Centre) : null,
        MostAnswers = MostAnswers,
        Environments = AuthoredIds.ToIds(Environments),
        Formats = [.. Formats],
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
    };
}
