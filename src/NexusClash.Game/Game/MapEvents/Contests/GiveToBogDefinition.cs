using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>A pool that takes one gift from each Side and gives the best back a step better. <see cref="GiveToBog"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GiveToBogDefinition : FieldContestDefinition
{
    /// <summary>What it takes, by the ids of the Goods, the least first.</summary>
    [Export] public string[] Steps { get; set; } = [];

    /// <summary>How much a gift is.</summary>
    [Export] public int Amount { get; set; }

    /// <summary>How much comes back.</summary>
    [Export] public int Returns { get; set; }

    /// <summary>How many cells of a road it takes where nobody gave anything.</summary>
    [Export] public int LostRoad { get; set; }

    public override ContestRules ToRecord() => new GiveToBog([.. Steps.Select(good => new DefinitionId(good))], Amount, Returns, LostRoad);

    public override bool TakesAt(int number) => number > 0;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Good is DefinitionId good ? match.Config.Goods.GetDisplayName(good) : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Good != null ? $"gift {number} of {Steps.Length}" : base.PartText(part, number, match);

    public override string SaidText(int said) => said >= 0 && said < Steps.Length ? $"gave {Amount} {Steps[said].Replace('_', ' ')}" : string.Empty;
}
