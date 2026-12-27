using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>Choices of called Glades that Sides pay for together (<see cref="GladeChoiceRecord.LeastShare"/>): each party puts down what it has, whoever paid gets all of what it brings, and what was put down for nothing comes home.</summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="party"/> would put down for <paramref name="choice"/> now: all of its price, or its part of one that Sides pay together; null when its cart can't.</summary>
    private int? PartOf(GladeState glade, SurveyParty party, GladeChoiceRecord choice)
    {
        ValueList<GoodAmount> prices = PriceOf(choice);
        if (prices.Any(price => price.Good != party.Good))
        {
            return null;
        }

        int missing = prices.Sum(price => price.Amount) - PaidFor(glade, choice);
        int part = SimMath.Min(party.Load, missing);
        return part >= (choice.LeastShare > 0 ? SimMath.Min(choice.LeastShare, missing) : missing) ? part : null;
    }

    private static int PaidFor(GladeState glade, GladeChoiceRecord choice) => glade.Payments.Where(payment => payment.Choice == choice.Id).Sum(payment => payment.Paid.Amount);

    /// <summary>Puts <paramref name="part"/> of <paramref name="party"/> down for <paramref name="choice"/>, and gives the answer for everybody who paid once nothing is missing.</summary>
    private void PutDown(GladeState glade, SurveyParty party, GladeChoiceRecord choice, int part)
    {
        int before = glade.Payments.FindIndex(payment => payment.Choice == choice.Id && payment.Side == party.Side);
        if (before < 0)
        {
            glade.Payments.Add(new GladePayment(choice.Id, party.Side, new GoodAmount(party.Good, part)));
        }
        else
        {
            glade.Payments[before] = glade.Payments[before] with { Paid = new GoodAmount(party.Good, glade.Payments[before].Paid.Amount + part) };
        }

        if (PaidFor(glade, choice) < PriceOf(choice).Sum(price => price.Amount))
        {
            return;
        }

        foreach (GoodAmount price in PriceOf(choice))
        {
            NoteUsedFromHand(price);
        }

        ValueList<SideId> payers = [.. glade.Payments.Where(payment => payment.Choice == choice.Id).OrderByDescending(payment => payment.Paid.Amount).Select(payment => payment.Side)];
        AnswerGlade(glade, choice, payers[0], payers.Count > 1 ? payers[1] : null, together: payers);
    }

    /// <summary>What was put down for Choices that nobody finished comes home.</summary>
    /// <param name="of">Whose; null for everybody's.</param>
    private void ReturnPayments(GladeState glade, List<SideId>? of = null)
    {
        foreach (GladePayment payment in glade.Payments.FindAll(payment => !IsAnswered(glade, payment.Choice) && of?.Contains(payment.Side) != false))
        {
            GiveBack(payment.Side, payment.Paid, glade.Position);
            glade.Payments.Remove(payment);
        }
    }

    private static bool IsAnswered(GladeState glade, DefinitionId choice) => glade.Answers.Exists(answer => answer.Choice == choice);

    /// <summary>What lies in Glades for a Choice that isn't paid in full.</summary>
    private IEnumerable<GoodAmount> GoodsPutDown() => _glades.SelectMany(glade => glade.Payments.Where(payment => !IsAnswered(glade, payment.Choice))).Select(payment => payment.Paid);
}
