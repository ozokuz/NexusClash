using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests;

/// <summary>What all contests in open country (<see cref="FieldView"/>) have in common for a player: what their numbers mean in words, what one can say there, and what stands there. One board and one prop show them all.</summary>
public abstract partial class FieldContestDefinition : ContestDefinition
{
    /// <summary>What goes on in each phase, from 0; empty for one nobody needs to be told of.</summary>
    [Export] public string[] PhaseTexts { get; set; } = [];

    /// <summary>What each part is called. The last name is for all that follow, which are then numbered.</summary>
    [Export] public string[] PartNames { get; set; } = [];

    /// <summary>What has become of a part, by its state.</summary>
    [Export] public string[] StateTexts { get; set; } = [];

    /// <summary>What a Side's points are, as in "3 crates"; empty when nobody needs them.</summary>
    [Export] public string PointsText { get; set; } = string.Empty;

    /// <summary>What a Side has said, by the number of the answer.</summary>
    [Export] public string[] SaidTexts { get; set; } = [];

    /// <summary>What somebody sent to a part does there, as in "turn the key"; empty when nobody is sent.</summary>
    [Export] public string Does { get; set; } = string.Empty;

    /// <summary>True when Goods are brought to its parts.</summary>
    [Export] public bool TakesGoods { get; set; }

    [Export] public FieldAnswerDefinition[] Answers { get; set; } = [];
    [Export] public FieldLookDefinition[] Looks { get; set; } = [];

    /// <summary>What part <paramref name="number"/> of <paramref name="count"/> is called.</summary>
    public string NameOf(int number, int count) => PartNames.Length == 0 ? $"{number + 1}"
        : number < PartNames.Length - 1 || count <= PartNames.Length ? PartNames[Math.Min(number, PartNames.Length - 1)] : $"{PartNames[^1]} {number - PartNames.Length + 2}";

    /// <summary>The name in the row of <paramref name="part"/>, number <paramref name="number"/> of <paramref name="count"/>.</summary>
    public virtual string PartName(FieldPart part, int number, int count, MatchController match) => NameOf(number, count);

    /// <summary>False for a part that stands there and has nothing to tell on the board.</summary>
    public virtual bool IsListed(FieldPart part, int number) => true;

    public string StateText(int state) => Filled(StateTexts, state);

    /// <summary>What a player reads of <paramref name="part"/>, number <paramref name="number"/>.</summary>
    public virtual string PartText(FieldPart part, int number, MatchController match) => StateText(part.State);

    /// <summary>The number at the end of its row.</summary>
    public virtual string ValueText(FieldPart part, int number) => part.Most > 0 ? $"{part.Count}/{part.Most}" : part.Count > 0 ? $"{part.Count}" : string.Empty;

    /// <summary>True once nothing more is wanted of <paramref name="part"/>.</summary>
    public virtual bool IsDone(FieldPart part, int number) => part.Most > 0 && part.Count >= part.Most;

    /// <summary>True when Workers of <paramref name="side"/> can carry home what lies at <paramref name="part"/>.</summary>
    public virtual bool FetchesAt(FieldPart part, int number, SideId side) => false;

    /// <summary>True when the Good of part <paramref name="number"/> is brought there.</summary>
    public virtual bool TakesAt(int number) => TakesGoods;

    /// <summary>True when somebody can be sent to part <paramref name="number"/>.</summary>
    public virtual bool DoesAt(int number) => Does.Length > 0;

    /// <summary>What one can say there now.</summary>
    public virtual IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match) => Answers.Where(answer => answer.Phase < 0 || answer.Phase == view.Phase);

    public string PhaseText(int phase) => Filled(PhaseTexts, phase);

    public virtual string SaidText(int said) => Filled(SaidTexts, said);

    /// <summary><paramref name="amount"/> of the Good <paramref name="good"/>, or of Credits where that is empty.</summary>
    private protected static string PriceText(int amount, string good, MatchController match) => $"{amount} {(good.Length == 0 ? "Credits" : match.Config.Goods.GetDisplayName(new DefinitionId(good)))}";

    /// <summary>The same for the simulation.</summary>
    private protected static Payment PaymentOf(int amount, string good) => good.Length == 0 ? new Payment(amount) : new Payment(0, new GoodAmount(new DefinitionId(good), amount));

    private string Filled(string[] texts, int number) => number >= 0 && number < texts.Length ? DataText.Fill(texts[number], this) : string.Empty;

    /// <summary>What each Side said in secret or in public.</summary>
    public override string EndText(ContestView contest, MatchConfig config) => contest is not FieldView view ? string.Empty
        : string.Join(" ", view.Sides.Where(side => SaidText(side.Said).Length > 0).Select(side => $"{SideNames.Of(side.Side)}: {SaidText(side.Said)}."));
}
