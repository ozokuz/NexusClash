using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests.Company;

/// <summary>The Company buys land. <see cref="OfferPlots"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OfferPlotsDefinition : FieldContestDefinition
{
    /// <summary>What it offers for a plot, in Credits where there are any.</summary>
    [Export] public int Price { get; set; }

    /// <summary>What it is in where there are none, by the id of the Good, with <see cref="Price"/> of it. Empty for Credits.</summary>
    [Export] public string PriceGood { get; set; } = string.Empty;

    /// <summary>How many cells a plot is wide and deep.</summary>
    [Export] public int Cells { get; set; }

    /// <summary>True when only the first to sign gets it.</summary>
    [Export] public bool IsLastPlot { get; set; }

    public override ContestRules ToRecord() => new OfferPlots(PaymentOf(Price, PriceGood), Cells, IsLastPlot);

    /// <summary>What a plot is.</summary>
    private const int IsFree = (int)PlotState.Free;
    private const int IsSigned = (int)PlotState.Signed;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Side is SideId side ? $"Near {SideNames.Of(side)}" : base.PartName(part, number, count, match);

    public override string PartText(FieldPart part, int number, MatchController match) => number == 0 ? $"{PriceText(Prize.Of(Price, match.Config.PrizePerMille), PriceGood, match)} for {(IsLastPlot ? "one plot, whoever signs first" : "a plot, to each Side")}" : base.PartText(part, number, match);

    public override string ValueText(FieldPart part, int number) => string.Empty;

    public override bool IsDone(FieldPart part, int number) => number > 0 && part.State == IsSigned;

    /// <summary>Only for who still has land to sell.</summary>
    public override IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match) =>
        view.Parts.Skip(1).Any(plot => plot.Side == match.LocalSide && plot.State == IsFree) && !(IsLastPlot && view.Parts.Skip(1).Any(plot => plot.State == IsSigned)) ? base.AnswersFor(view, match) : [];
}
