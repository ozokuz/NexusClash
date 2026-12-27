using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// How a Bot answers offers, simply: yes when it gets a little more than it gives, by <see cref="Match.ValueTo"/>, and can spare it, and to nobody who
/// robbed it lately. Its spare places in a Shelter it gives for nothing. The only offers it makes are about Glades (<see cref="Field.GladeDirector"/>), and it builds no Market Post.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public static void TickOffers(BotWorld w)
    {
        if (w.Match.Dealings is not { Cards.Count: > 0 } book)
        {
            return;
        }

        foreach (OfferCard card in book.Cards.ToArray())
        {
            if (card.Terms.To == w.Side && card.From is SideId from)
            {
                w.Submit(MatchOrder.AnswerOffer(w.Side, card.Id, isYes: IsWorthIt(w, card, from)));
            }
            else if (card.Terms.To == w.Side && OfferTerms.HelpIn(card.Terms.Asks) is EntityId mapEvent)
            {
                w.Submit(MatchOrder.AnswerOffer(w.Side, card.Id, isYes: CanHelp(w, mapEvent)));
            }
        }
    }

    private static bool IsWorthIt(BotWorld w, OfferCard card, SideId from)
    {
        if (w.Match.BearsGrudge(w.Side, from) || w.Match.CanAccept(card, w.Side) != OrderRejection.None)
        {
            return false;
        }

        if (OfferTerms.PlacesIn(card.Terms.Asks) is > 0 and int places && SparePlaces(w, isPlanned: false) < places)
        {
            return false;
        }

        if (OfferTerms.HelpIn(card.Terms.Asks) is EntityId mapEvent && !CanHelp(w, mapEvent))
        {
            return false;
        }

        if (OfferTerms.GoodOf(card.Terms.Asks) is not GoodAmount gives)
        {
            return true;
        }

        long worth = OfferTerms.GoodOf(card.Terms.Gives) is GoodAmount gets ? (long)w.Match.ValueTo(w.Side, gets.Good) * gets.Amount : 0;
        return worth * 1000 >= (long)w.Match.ValueTo(w.Side, gives.Good) * gives.Amount * w.Match.Mode.Offers!.BotGainPerMille
            && w.Stockpile[gives.Good] >= gives.Amount * card.Terms.Times * w.Tuning.OfferStockFactor;
    }
}
