using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests.Heir;

/// <summary>The Heir asks for support, and three clues lie on the Map. <see cref="AskSupport"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class AskSupportDefinition : FieldContestDefinition
{
    /// <summary>What they ask for first, by the id of the Good.</summary>
    [Export] public string Clothes { get; set; } = string.Empty;

    [Export] public int ClothesAmount { get; set; }
    /// <summary>What they ask for besides, by the id of the Good.</summary>
    [Export] public string Steel { get; set; } = string.Empty;

    [Export] public int SteelAmount { get; set; }
    [Export] public int PerTrip { get; set; }
    /// <summary>The third clue, who can still walk.</summary>
    [Export] public UnitDefinition? Nurse { get; set; }

    /// <summary>How long somebody looks at a clue.</summary>
    [Export] public int ClueSeconds { get; set; }

    /// <summary>How far the suitcase and the hen are from the Heir, in metres.</summary>
    [Export] public float ClueDistance { get; set; }

    public override ContestRules ToRecord() => new AskSupport(new GoodAmount(new DefinitionId(Clothes), ClothesAmount), new GoodAmount(new DefinitionId(Steel), SteelAmount), PerTrip, new DefinitionId(Nurse?.Id ?? string.Empty), ClueSeconds, ClueDistance);

    /// <summary>The first of the parts that are looked at. Those before it are the two Goods.</summary>
    private const int FirstClue = AskSupport.FirstClue;

    public override bool TakesAt(int number) => number < FirstClue;

    public override bool DoesAt(int number) => number >= FirstClue;

    /// <summary>A clue says something from its first state on.</summary>
    public override string PartText(FieldPart part, int number, MatchController match) => number < FirstClue ? "from you, for your support" : StateText(part.State);

    /// <summary>Who has spoken has nothing more to say.</summary>
    public override IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match) =>
        view.Sides.Any(side => side.Side == match.LocalSide && side.Said >= 0) ? [] : base.AnswersFor(view, match);
}
