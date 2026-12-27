using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The child in its first town, and Meat for whoever would rather have it. <see cref="LureChild"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LureChildDefinition : FieldContestDefinition
{
    /// <summary>What it eats, by the id of the Good.</summary>
    [Export] public string Food { get; set; } = string.Empty;

    /// <summary>With how much of it one can lure it away at all.</summary>
    [Export] public int Least { get; set; }

    [Export] public int PerTrip { get; set; }

    public override ContestRules ToRecord() => new LureChild(new DefinitionId(Food), Least, PerTrip);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side ? $"it would live with {SideNames.Of(side)}" : base.PartText(part, number, match);
}
