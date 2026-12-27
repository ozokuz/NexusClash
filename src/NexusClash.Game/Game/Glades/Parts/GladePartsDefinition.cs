using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored parts that Glades of a Match mode are put together from, and how often. <see cref="GladePartsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladePartsDefinition : Resource
{
    /// <summary>How many of a hundred Glades are put together.</summary>
    [Export] public int CombinedPercent { get; set; }

    /// <summary>How many of a hundred of those have a Twist.</summary>
    [Export] public int TwistPercent { get; set; }

    /// <summary>How often in a hundred a Centre with a Choice for a Faction in the match comes first between the Sides.</summary>
    [Export] public int FavourPercent { get; set; }

    /// <summary>What a Glade put together is worth at least, in points.</summary>
    [Export] public int LeastValue { get; set; }

    /// <summary>What a Glade put together is worth at most, in points.</summary>
    [Export] public int MostValue { get; set; }

    /// <summary>How many Choices fit on the card.</summary>
    [Export] public int MostChoices { get; set; } = 6;

    /// <summary>How many Camps have to find room.</summary>
    [Export] public int LeastCamps { get; set; } = 2;

    [Export] public GladeClashDefinition[] Clashes { get; set; } = [];
    [Export] public GladeHintDefinition[] Hints { get; set; } = [];
    [Export] public GladeTwistDefinition[] Twists { get; set; } = [];
    [Export] public GladeTenantDefinition[] Tenants { get; set; } = [];
    [Export] public GladeGroundDefinition[] Grounds { get; set; } = [];
    [Export] public GladePrizeDefinition[] Prizes { get; set; } = [];

    public IEnumerable<GladePartDefinition> All => [.. Twists, .. Tenants, .. Grounds, .. Prizes];

    public IEnumerable<EventEffectDefinition> Effects => All.SelectMany(part => part.Effects);

    public GladeTwistDefinition? FindTwist(DefinitionId? id) => Array.Find(Twists, part => part.Id == id?.Value);

    public GladeTenantDefinition? FindTenant(DefinitionId? id) => Array.Find(Tenants, part => part.Id == id?.Value);

    public GladePartsRecord ToRecord() => new()
    {
        CombinedPercent = CombinedPercent,
        TwistPercent = TwistPercent,
        FavourPercent = FavourPercent,
        LeastValue = LeastValue,
        MostValue = MostValue,
        MostChoices = MostChoices,
        LeastCamps = LeastCamps,
        Clashes = [.. Array.ConvertAll(Clashes, clash => clash.ToRecord())],
        Hints = [.. Array.ConvertAll(Hints, hint => hint.ToRecord())],
        Twists = [.. Array.ConvertAll(Twists, twist => twist.ToRecord())],
        Tenants = [.. Array.ConvertAll(Tenants, tenant => tenant.ToRecord())],
        Grounds = [.. Array.ConvertAll(Grounds, ground => ground.ToRecord())],
        Prizes = [.. Array.ConvertAll(Prizes, prize => prize.ToRecord())],
    };
}
