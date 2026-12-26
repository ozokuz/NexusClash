using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Tier of a Match mode whose HQs grow. A Faction changes what differs for it (<see cref="Factions.FactionTierDefinition"/>).</summary>
[GlobalClass]
public sealed partial class TierDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What the HQ looks like at it.</summary>
    [Export] public PackedScene? Look { get; set; }

    /// <summary>What it looks like on the build bar, which only the first Tier needs: new HQs start there.</summary>
    [Export] public Texture2D? PreviewIcon { get; set; }

    [Export] public int UnitCap { get; set; }

    /// <summary>What is hauled to the HQ for it; empty for the first Tier.</summary>
    [Export] public BillLineDefinition[] Bill { get; set; } = [];

    /// <summary>What it asks for besides what lower Tiers do.</summary>
    [Export] public TierNeedDefinition[] Needs { get; set; } = [];

    /// <summary>The ids of the buildings, Units, recipes, kinds of road ("road_paved") and improvements ("bigger", "cleaner") it opens.</summary>
    [Export] public string[] Opens { get; set; } = [];

    [Export] public bool OpensHqs { get; set; }

    [Export] public bool OpensHeroHomes { get; set; }

    [Export] public bool IsSeenThroughFog { get; set; }

    public TierRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        UnitCap = UnitCap,
        Bill = [.. Array.ConvertAll(Bill, line => line.ToRecord())],
        Needs = [.. Array.ConvertAll(Needs, need => need.ToRecord())],
        Opens = AuthoredIds.ToIds(Opens),
        OpensHqs = OpensHqs,
        OpensHeroHomes = OpensHeroHomes,
        IsSeenThroughFog = IsSeenThroughFog,
    };
}
