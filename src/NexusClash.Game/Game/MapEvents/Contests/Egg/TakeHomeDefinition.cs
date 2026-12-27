using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The mother finds her child as she left it. <see cref="TakeHome"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TakeHomeDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Mother { get; set; }

    /// <summary>How long she looks at everybody.</summary>
    [Export] public int LookSeconds { get; set; }

    /// <summary>What each Side finds, by the id of the Good.</summary>
    [Export] public string Scales { get; set; } = string.Empty;

    [Export] public int ScalesAmount { get; set; }
    [Export] public int PerTrip { get; set; }
    [Export] public int Renown { get; set; }

    public override ContestRules ToRecord() => new TakeHome(new DefinitionId(Mother?.Id ?? string.Empty), LookSeconds, new GoodAmount(new DefinitionId(Scales), ScalesAmount), PerTrip, Renown);

    public override bool DoesAt(int number) => false;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Side is SideId side ? $"Scales for {SideNames.Of(side)}" : base.PartName(part, number, count, match);
}
