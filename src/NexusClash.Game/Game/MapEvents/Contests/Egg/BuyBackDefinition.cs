using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The Traders with an Egg they no longer want. <see cref="BuyBack"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BuyBackDefinition : FieldContestDefinition
{
    /// <summary>What they want for it at first, by the id of the Good. Half of that is enough later.</summary>
    [Export] public string Price { get; set; } = string.Empty;

    [Export] public int PriceAmount { get; set; }

    /// <summary>When it is half the price.</summary>
    [Export] public int CheaperAfterSeconds { get; set; }

    [Export] public int PerTrip { get; set; }

    public override ContestRules ToRecord() => new BuyBack(new GoodAmount(new DefinitionId(Price), PriceAmount), CheaperAfterSeconds, PerTrip);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side ? $"sold to {SideNames.Of(side)}" : $"for the first {part.Most}";
}
