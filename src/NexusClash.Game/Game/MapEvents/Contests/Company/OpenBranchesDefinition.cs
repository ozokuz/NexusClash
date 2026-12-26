using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;

namespace NexusClash.MapEvents.Contests.Company;

/// <summary>The Company builds on what it bought. <see cref="OpenBranches"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OpenBranchesDefinition : FieldContestDefinition
{
    /// <summary>True for workshops with hired Workers, false for shops.</summary>
    [Export] public bool IsTown { get; set; }

    public override ContestRules ToRecord() => new OpenBranches(IsTown);

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Side is SideId side ? $"Beside {SideNames.Of(side)}'s HQ" : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => !IsTown ? "a small shop, with a large window" : part.Count > 0 ? "a workshop, with Workers from next door" : "a workshop";
}
