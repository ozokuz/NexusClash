using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The mother comes to where her child was hauled. <see cref="LieRoundTown"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LieRoundTownDefinition : FieldContestDefinition
{
    /// <summary>Who comes.</summary>
    [Export] public UnitDefinition? Mother { get; set; }

    /// <summary>How near the HQ she is there, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>What she leaves, by the id of the Good.</summary>
    [Export] public string Scales { get; set; } = string.Empty;

    [Export] public int ScalesAmount { get; set; }
    [Export] public int Renown { get; set; }
    /// <summary>How many buildings she takes with her when it went hungry.</summary>
    [Export] public int Felled { get; set; }

    public override ContestRules ToRecord() => new LieRoundTown(new DefinitionId(Mother?.Id ?? string.Empty), Reach, new GoodAmount(new DefinitionId(Scales), ScalesAmount), Renown, Felled);

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side && part.State == (int)MotherPhase.Comes ? $"on her way to {SideNames.Of(side)}" : base.PartText(part, number, match);
}
