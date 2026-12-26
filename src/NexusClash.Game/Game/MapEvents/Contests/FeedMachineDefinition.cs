using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Ui.Hud.SelectionPanel;

namespace NexusClash.MapEvents.Contests;

/// <summary>A machine that explains what another Side can do already. <see cref="FeedMachine"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class FeedMachineDefinition : FieldContestDefinition
{
    [Export] public string Food { get; set; } = string.Empty;

    /// <summary>How much of it a full answer takes.</summary>
    [Export] public int FoodAmount { get; set; }
    [Export] public int PerTrip { get; set; }

    /// <summary>For how long it thinks about one Side's answer.</summary>
    [Export] public int AnswerSeconds { get; set; }

    /// <summary>What jams it.</summary>
    [Export] public string Jam { get; set; } = string.Empty;
    [Export] public int JamAmount { get; set; }
    [Export] public int JamSeconds { get; set; }
    [Export] public int JamRenown { get; set; }

    /// <summary>How much of the Knowledge of a technology it gives.</summary>
    [Export] public int KnowledgePercent { get; set; }

    public override ContestRules ToRecord() => new FeedMachine(new GoodAmount(new DefinitionId(Food), FoodAmount), PerTrip, AnswerSeconds, new GoodAmount(new DefinitionId(Jam), JamAmount), JamSeconds, JamRenown, KnowledgePercent);

    /// <summary>The dial shows what it explains.</summary>
    public override string PartText(FieldPart part, int number, MatchController match) =>
        number == 0 && part.Good is DefinitionId idea ? match.Config.TechnologyOf(idea)?.DisplayName ?? TierText.NameOf(match, idea) ?? string.Empty : base.PartText(part, number, match);

    public override bool TakesAt(int number) => number > 0;
}
