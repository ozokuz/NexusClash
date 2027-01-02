using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Openings;

namespace NexusClash.Glades.Openings;

/// <summary>Takes the Cover away cell by cell. <see cref="CutLane"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CutLaneDefinition : GladeOpeningDefinition
{
    /// <summary>How long one Worker takes for a cell, in seconds.</summary>
    [Export] public int SecondsPerCell { get; set; }

    /// <summary>The Good each cell gives; empty for none.</summary>
    [Export] public string YieldGood { get; set; } = string.Empty;
    [Export] public int YieldAmount { get; set; }

    public override GladeOpening ToRecord() => new CutLane(SecondsPerCell, GladePriceDefinition.ToAmount(YieldGood, YieldAmount)) { Id = OpeningId, Price = Price, HoldsOpen = HoldsOpen };
}
