using System;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>Editor-authored difference of one Tier for a Faction. What is left empty stays as the Match mode says.</summary>
[GlobalClass]
public sealed partial class FactionTierDefinition : Resource
{
    /// <summary>The id of the Tier it changes.</summary>
    [Export] public string Tier { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    [Export] public PackedScene? Look { get; set; }

    /// <summary>What it looks like on the build bar, in place of the mode's.</summary>
    [Export] public Texture2D? PreviewIcon { get; set; }

    [Export] public int UnitCap { get; set; }

    [Export] public BillLineDefinition[] Bill { get; set; } = [];

    /// <summary>All needs of this Tier, in place of the mode's.</summary>
    [Export] public TierNeedDefinition[] Needs { get; set; } = [];

    /// <summary>What it opens at this Tier, earlier or later than the mode does.</summary>
    [Export] public string[] Opens { get; set; } = [];

    public FactionTierRecord ToRecord() => new()
    {
        Tier = new DefinitionId(Tier),
        UnitCap = UnitCap > 0 ? UnitCap : null,
        Bill = Bill.Length > 0 ? [.. Array.ConvertAll(Bill, line => line.ToRecord())] : null,
        Needs = Needs.Length > 0 ? [.. Array.ConvertAll(Needs, need => need.ToRecord())] : null,
        Opens = AuthoredIds.ToIds(Opens),
    };
}
