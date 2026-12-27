using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>A market among white stones. <see cref="HoldFair"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HoldFairDefinition : FieldContestDefinition
{
    [Export] public FairWareDefinition[] All { get; set; } = [];

    /// <summary>How many of them are traded each time.</summary>
    [Export] public int Wares { get; set; }

    /// <summary>For how many of each Good they pay double.</summary>
    [Export] public int DoubleFirst { get; set; }

    /// <summary>What they ask for what they sell, in thousandths of what they pay.</summary>
    [Export] public int SellPerMille { get; set; }
    [Export] public int PerTrip { get; set; }

    /// <summary>How many of a Good one has to sell for it to count as a kind.</summary>
    [Export] public int LeastSold { get; set; }
    [Export] public int KindsRenown { get; set; }
    [Export] public float StonesRadius { get; set; }

    /// <summary>What tokens are changed into at the end.</summary>
    [Export] public string Change { get; set; } = string.Empty;
    [Export] public int ChangePerMille { get; set; }

    public override ContestRules ToRecord() => Fair;

    private HoldFair Fair => new([.. All.Select(ware => new FairWare(new DefinitionId(ware.Good), ware.Tokens, ware.Lot, ware.Stock))], Wares, DoubleFirst, SellPerMille, PerTrip, LeastSold, KindsRenown, StonesRadius,
        new DefinitionId(Change), ChangePerMille);

    private FairWareDefinition? WareOf(FieldPart part) => part.Good is DefinitionId good ? All.FirstOrDefault(ware => ware.Good == good.Value) : null;

    /// <summary>The Good on the table.</summary>
    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Good is DefinitionId good ? match.Config.Goods.GetDisplayName(good) : base.PartName(part, number, count, match);

    /// <summary>What one of it earns.</summary>
    public override string PartText(FieldPart part, int number, MatchController match) =>
        WareOf(part) is FairWareDefinition ware ? $"earns {ware.Tokens} {(ware.Tokens == 1 ? "token" : "tokens")} each" : base.PartText(part, number, match);

    /// <summary>The stalls of the Sides only stand there.</summary>
    public override bool IsListed(FieldPart part, int number) => part.Good != null;

    /// <summary>The tokens it has.</summary>
    public override string SaidText(int said) => said > 0 ? $"{said} {(said == 1 ? "token" : "tokens")}" : string.Empty;

    /// <summary>A row to buy each ware of which a lot lies there.</summary>
    public override IEnumerable<FieldAnswerDefinition> AnswersFor(FieldView view, MatchController match)
    {
        HoldFair fair = Fair;
        for (int i = 0; i < view.Parts.Count; i++)
        {
            if (WareOf(view.Parts[i]) is not FairWareDefinition ware || view.Parts[i].Count < ware.Lot)
            {
                continue;
            }

            int price = fair.PriceOf(new FairWare(view.Parts[i].Good!.Value, ware.Tokens, ware.Lot, ware.Stock));
            string name = match.Config.Goods.GetDisplayName(view.Parts[i].Good!.Value);
            yield return new FieldAnswerDefinition
            {
                Title = $"{ware.Lot} {name}",
                Text = $"for {price} tokens",
                Button = "Buy",
                Hint = $"They lie at your stall then, and somebody has to carry them home. Nobody fights among the stones, but the road is another matter.",
                Value = i,
            };
        }
    }
}
