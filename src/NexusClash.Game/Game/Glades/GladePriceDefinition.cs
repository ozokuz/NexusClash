using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Data;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades;

/// <summary>Editor-authored price of a Choice: one Good, and another that everybody can make for a Map on which not every Side can make the first.</summary>
[GlobalClass]
public sealed partial class GladePriceDefinition : Resource
{
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int Amount { get; set; } = 1;

    /// <summary>The certain second Good; empty when the first is certain.</summary>
    [Export] public string OtherwiseGood { get; set; } = string.Empty;
    [Export] public int OtherwiseAmount { get; set; }

    /// <summary>The ids of the Goods of which it is the one the Side has least of; empty when it is the same for everybody.</summary>
    [Export] public string[] Scarcest { get; set; } = [];

    public GladePriceRecord ToRecord() => new(new DefinitionId(Good), Amount) { Otherwise = ToAmount(OtherwiseGood, OtherwiseAmount), Scarcest = AuthoredIds.ToIds(Scarcest) };

    /// <summary>An amount of a Good, or null without one.</summary>
    internal static GoodAmount? ToAmount(string good, int amount) => good.Length > 0 ? new GoodAmount(new DefinitionId(good), amount) : null;
}
