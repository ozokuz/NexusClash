using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests.Company;

/// <summary>The Company sells the plots with its shops. <see cref="SellPlots"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SellPlotsDefinition : FieldContestDefinition
{
    /// <summary>What the Side whose land it was pays to have it back, in Credits where there are any.</summary>
    [Export] public int Dear { get; set; }

    /// <summary>What it is in where there are none, by the id of the Good, with <see cref="Dear"/> of it. Empty for Credits.</summary>
    [Export] public string DearGood { get; set; } = string.Empty;

    /// <summary>What anybody else pays for it, in Credits where there are any.</summary>
    [Export] public int Plain { get; set; }

    /// <summary>What it is in where there are none, by the id of the Good, with <see cref="Plain"/> of it. Empty for Credits.</summary>
    [Export] public string PlainGood { get; set; } = string.Empty;

    /// <summary>How long only the first of these can buy.</summary>
    [Export] public int OwnerSeconds { get; set; }

    public override ContestRules ToRecord() => new SellPlots(PaymentOf(Dear, DearGood), PaymentOf(Plain, PlainGood), OwnerSeconds);

    /// <summary>What a plot is until somebody has it.</summary>
    private const int OnSale = (int)PlotSaleState.OnSale;

    /// <summary>The phase in which only whose land it was can buy.</summary>
    private const int ToOwner = (int)PlotSalePhase.ToOwner;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Side is SideId side ? $"Near {SideNames.Of(side)}" : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => part.State == OnSale ? PriceText(part.Most, part.Good?.Value ?? string.Empty, match) : base.PartText(part, number, match);

    public override string ValueText(FieldPart part, int number) => string.Empty;

    public override bool IsDone(FieldPart part, int number) => part.State != OnSale;

    /// <summary>First for whose land it was, and then for everybody else.</summary>
    public override IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match) => view.Parts.Select((part, number) => (part, number))
        .Where(each => each.part.State == OnSale && each.part.Side is SideId land && match.AreAllies(land, match.LocalSide) == (view.Phase == ToOwner))
        .Select(each => new FieldAnswerDefinition
        {
            Title = view.Phase == ToOwner ? "Your plot" : $"{SideNames.Of(each.part.Side!.Value)}'s plot",
            Text = PriceText(each.part.Most, each.part.Good?.Value ?? string.Empty, match),
            Button = view.Phase == ToOwner ? "Buy back" : "Buy",
            Hint = view.Phase == ToOwner ? "The shop goes, and the land is yours again." : "The rent is paid to you from then on, and you see through the shop window what lies in the Stockpile next door.",
            Value = each.number,
        });
}
