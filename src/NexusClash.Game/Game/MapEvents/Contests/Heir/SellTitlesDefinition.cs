using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The Heir sells titles over a counter. <see cref="SellTitles"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SellTitlesDefinition : FieldContestDefinition
{
    /// <summary>What a title costs, by the id of the Good.</summary>
    [Export] public string Price { get; set; } = string.Empty;

    [Export] public int PriceAmount { get; set; }
    /// <summary>How many one Side can have.</summary>
    [Export] public int Most { get; set; }

    public override ContestRules ToRecord() => new SellTitles(new GoodAmount(new DefinitionId(Price), PriceAmount), Most);

    public override string PartText(FieldPart part, int number, MatchController match) => $"{PriceAmount} for each, {Most} to a Side";

    public override string ValueText(FieldPart part, int number) => part.Count > 0 ? $"{part.Count} sold" : string.Empty;

    /// <summary>The counter never has enough.</summary>
    public override bool IsDone(FieldPart part, int number) => false;
}
