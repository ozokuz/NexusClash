using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Company;

/// <summary>The Company has gone, and left something for those who never signed. <see cref="LeaveTable"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeaveTableDefinition : FieldContestDefinition
{
    /// <summary>What each of them finds, by the id of the Good.</summary>
    [Export] public string Crate { get; set; } = string.Empty;

    [Export] public int CrateAmount { get; set; }

    public override ContestRules ToRecord() => new LeaveTable(new GoodAmount(new DefinitionId(Crate), CrateAmount));

    public override bool FetchesAt(FieldPart part, int number, SideId side) => part.Side == side && part.Count > 0;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Side is SideId side ? $"For {SideNames.Of(side)}" : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => number == 0 ? "a table, a pen and a photograph" : base.PartText(part, number, match);

    public override string ValueText(FieldPart part, int number) => part.Count > 0 ? $"{part.Count}" : string.Empty;

    public override bool IsDone(FieldPart part, int number) => false;
}
