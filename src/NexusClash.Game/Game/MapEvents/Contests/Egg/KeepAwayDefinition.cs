using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The child in its crater, to which nobody wants to be the first to go. <see cref="KeepAway"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepAwayDefinition : FieldContestDefinition
{
    /// <summary>How near is too near, in metres.</summary>
    [Export] public float Radius { get; set; }

    /// <summary>What that costs whoever is the first.</summary>
    [Export] public int Renown { get; set; }

    public override ContestRules ToRecord() => new KeepAway(Radius, Renown);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side ? $"{SideNames.Of(side)} went to look" : base.PartText(part, number, match);
}
