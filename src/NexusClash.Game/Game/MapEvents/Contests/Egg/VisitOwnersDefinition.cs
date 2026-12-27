using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The mother follows the smell of an Egg that was sold. <see cref="VisitOwners"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class VisitOwnersDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Mother { get; set; }

    /// <summary>How near an HQ she is there, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>How long she stays with each.</summary>
    [Export] public int LookSeconds { get; set; }

    /// <summary>What makes up for it, by the id of the Good.</summary>
    [Export] public string Apology { get; set; } = string.Empty;

    [Export] public int ApologyAmount { get; set; }
    [Export] public int PerTrip { get; set; }

    public override ContestRules ToRecord() => new VisitOwners(new DefinitionId(Mother?.Id ?? string.Empty), Reach, LookSeconds, new GoodAmount(new DefinitionId(Apology), ApologyAmount), PerTrip);

    public override bool TakesAt(int number) => number == 1;

    public override bool IsListed(FieldPart part, int number) => number != 1 || part.Most > 0;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => number > 1 && part.Side is SideId side ? SideNames.Of(side) : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => number switch
    {
        0 => part.Side is SideId side ? $"on her way to {SideNames.Of(side)}" : string.Empty,
        1 => part.Side is SideId last ? $"only {SideNames.Of(last)} can say sorry" : string.Empty,
        _ => part.State == 0 ? "had the Egg" : part.Count > 0 ? "lost a building" : "lost nothing",
    };
}
