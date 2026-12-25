using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;

namespace NexusClash.Match;

/// <summary>Editor-authored page of the build bar in a Match mode with more buildings than keys.</summary>
[GlobalClass]
public sealed partial class BuildPageDefinition : Resource
{
    /// <summary>What its tab says.</summary>
    [Export] public string Title { get; set; } = string.Empty;

    /// <summary>The kinds of building on it.</summary>
    [Export] public Godot.Collections.Array<BuildGroup> Groups { get; set; } = [];

    /// <summary>The ids of the Goods whose Resource Stations are on it; empty for those of every Good that no page before it has.</summary>
    [Export] public string[] StationGoods { get; set; } = [];

    /// <summary>True when <paramref name="building"/> belongs here, unless a page before this one has it.</summary>
    public bool Holds(BuildingDefinition building) => Groups.Contains(building.Group)
        && (building.StationGoodId is not { } good || StationGoods.Length == 0 || Array.IndexOf(StationGoods, good.Value) >= 0);
}
