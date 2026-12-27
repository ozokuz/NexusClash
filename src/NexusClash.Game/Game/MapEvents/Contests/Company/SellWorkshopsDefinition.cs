using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests.Company;

/// <summary>The Company is bankrupt, and its workshops go to the highest bidders. <see cref="SellWorkshops"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SellWorkshopsDefinition : FieldContestDefinition
{
    /// <summary>The first bid for each, in Credits where there are any.</summary>
    [Export] public int Start { get; set; }

    /// <summary>What it is in where there are none, by the id of the Good, with <see cref="Start"/> of it. Empty for Credits.</summary>
    [Export] public string StartGood { get; set; } = string.Empty;

    /// <summary>How much more each further bid is.</summary>
    [Export] public int Step { get; set; }

    /// <summary>How long after the last bid all are sold.</summary>
    [Export] public int LastCallSeconds { get; set; }

    public override ContestRules ToRecord() => new SellWorkshops(PaymentOf(Start, StartGood), Step, LastCallSeconds);

    /// <summary>What a workshop is once it is sold.</summary>
    private const int IsSold = (int)WorkshopState.Sold;

    /// <summary>Beside whose HQ it is.</summary>
    private static string NextDoor(FieldPart workshop, MatchController match) =>
        match.LastView?.Events?.Story?.Plots.Where(plot => plot.Center == workshop.Place).Select(plot => SideNames.Of(plot.Land)).FirstOrDefault() ?? "nobody";

    public override string PartName(FieldPart part, int number, int count, MatchController match) => $"Near {NextDoor(part, match)}";

    public override string PartText(FieldPart part, int number, MatchController match) => part.State == (int)WorkshopState.Gone ? "gone"
        : part.Side is not SideId side ? "no bid yet"
        : $"{(part.State == IsSold ? "sold to" : "leads:")} {SideNames.Of(side)} with {PriceText(part.Count, StartGood, match)}";

    public override string ValueText(FieldPart part, int number) => string.Empty;

    public override bool IsDone(FieldPart part, int number) => part.State != (int)WorkshopState.ForSale;

    /// <summary>A row for each workshop that somebody else leads for, or nobody.</summary>
    public override IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match) => view.Parts.Select((part, number) => (part, number))
        .Where(each => each.part.State == (int)WorkshopState.ForSale && each.part.Side != match.LocalSide)
        .Select(each => new FieldAnswerDefinition
        {
            Title = "Bid",
            Text = $"{PriceText(each.part.Most, StartGood, match)} for the one near {NextDoor(each.part, match)}",
            Button = "Bid",
            Hint = StartGood.Length > 0 ? "They are given at once, and come back when somebody bids more." : "They are promised at once, and paid when the workshop is yours.",
            Value = each.number,
        });
}
