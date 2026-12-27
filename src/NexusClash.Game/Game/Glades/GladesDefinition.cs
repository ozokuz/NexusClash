using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Glades.Parts;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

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
    [Export] public int MostAtLane { get; set; }

    /// <summary>How a crew answers from a Camp; null where Survey parties do.</summary>
    [Export] public GladeCampDefinition? Camp { get; set; }

    /// <summary>How Survey parties answer; null where a crew does.</summary>
    [Export] public GladeSurveyDefinition? Survey { get; set; }

    /// <summary>What Glades are put together from; null where all of them are whole.</summary>
    [Export] public GladePartsDefinition? Parts { get; set; }

    /// <summary>All that any Glade and any part of one does.</summary>
    public IEnumerable<EventEffectDefinition> Effects => Catalogue.SelectMany(glade => glade.Effects).Concat(Parts?.Effects ?? []);

    /// <summary>The cards those play.</summary>
    public IEnumerable<CardDefinition> Cards => Effects.SelectMany(effect => effect.Cards);

    /// <summary>Every Choice there can be, whoever has it.</summary>
    public IEnumerable<GladeChoiceDefinition> Choices => Catalogue.SelectMany(glade => glade.Choices).Concat((Parts?.Tenants ?? []).SelectMany(tenant => tenant.Choices));

    /// <summary>Every sign one can learn at an edge.</summary>
    public IEnumerable<GladeSignDefinition> Signs => Catalogue.Select(glade => glade.Sign).Concat((Parts?.Hints ?? []).Select(hint => hint.Sign)).OfType<GladeSignDefinition>();

    /// <summary>The Choice <paramref name="choice"/> of <paramref name="glade"/>, or of what else lives there; null when it has none of that name.</summary>
    public GladeChoiceDefinition? FindChoice(GladeContentView glade, DefinitionId choice)
    {
        ArgumentNullException.ThrowIfNull(glade);
        return Array.Find(Catalogue, each => each.Id == glade.Id.Value)?.Find(choice) ?? Array.Find(Parts?.FindTenant(glade.Parts.Tenant)?.Choices ?? [], each => each.Id == choice.Value);
    }

    /// <summary>How far from what stands in the middle a fighter still counts, in metres.</summary>
    [Export] public float ForceReach { get; set; }

    /// <summary>For how many meals of its guardian a post asks its haulers.</summary>
    [Export] public int MealsAtPost { get; set; }

    /// <summary>How fast a giant walks that got up, in metres a second.</summary>
    [Export] public float GiantSpeed { get; set; }

    /// <summary>How far from its middle it tramples what is there, in metres.</summary>
    [Export] public float GiantReach { get; set; }

    /// <summary>How fast a star drifts that got loose, in metres a second.</summary>
    [Export] public float StarSpeed { get; set; }

    public GladesRecord ToRecord() => new()
    {
        Sets = [.. Array.ConvertAll(Sets, set => set.ToRecord())],
        Covers = [.. Array.ConvertAll(Covers, cover => cover.ToRecord())],
        Catalogue = [.. Array.ConvertAll(Catalogue, glade => glade.ToRecord())],
        ListenSeconds = ListenSeconds,
        NamePrice = GladePriceDefinition.ToAmount(NameGood, NameAmount),
        MostAtLane = MostAtLane,
        ForceReach = ForceReach,
        MealsAtPost = MealsAtPost,
        GiantSpeed = GiantSpeed,
        GiantReach = GiantReach,
        StarSpeed = StarSpeed,
        Camp = Camp?.ToRecord(),
        Survey = Survey?.ToRecord(),
        Parts = Parts?.ToRecord(),
    };
}
