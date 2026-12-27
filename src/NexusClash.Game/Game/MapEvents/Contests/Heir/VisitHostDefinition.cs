using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The Heir walks to the only one who believed in them. <see cref="VisitHost"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class VisitHostDefinition : FieldContestDefinition
{
    /// <summary>How near the HQ they have arrived, in metres.</summary>
    [Export] public float Reach { get; set; }

    public override ContestRules ToRecord() => new VisitHost(Reach);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side ? $"of {SideNames.Of(side)}" : "nobody's any more";
}
