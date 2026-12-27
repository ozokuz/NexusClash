using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// The Survey parties of a Bot. When a Glade is called it works out which Good on the cart pays for most of what can be inside, by the signs until it knows, and goes when that beats the Worker's time. On its turn it takes the
/// Choice that brings most for what is on the cart.
/// </summary>
internal sealed class SurveyDirector(MatchRandom random)
{
    private readonly Delays<EntityId> _calls = new(random);
    private readonly Delays<EntityId> _turns = new(random);

    /// <summary>The Glades it has been to: what it left there once isn't worth the way a second time.</summary>
    private readonly HashSet<EntityId> _been = [];

    public void Tick(IDesk desk, IValuer values)
    {
        if (desk.Mode.Glades is not { Survey: GladeSurveyRecord survey } rules || desk.View.Glades is not GladesView glades)
        {
            return;
        }

        foreach (GladeView glade in glades.All)
        {
            if (glade.Call is not GladeCallView call)
            {
                continue;
            }

            SurveyPartyView? own = null;
            bool hasPartner = false;
            foreach (SurveyPartyView party in call.Parties)
            {
                own = party.Side == desk.Seat ? party : own;
                hasPartner |= party.Side != desk.Seat && Ploys.HasOneTeam(desk.View, party.Side, desk.Seat);
            }

            if (own is SurveyPartyView mine)
            {
                Choose(desk, values, rules, glade, mine);
            }
            else if (!hasPartner)
            {
                Send(desk, values, rules, survey, glade, call);
            }
        }
    }

    /// <summary>What a cart with <paramref name="amount"/> of <paramref name="good"/> brings on average, whatever of <paramref name="contents"/> is there.</summary>
    internal static double ExpectedOf(List<GladeRecord> contents, DefinitionId good, int amount, IValuer values)
    {
        double sum = 0d;
        foreach (GladeRecord content in contents)
        {
            double best = 0d;
            foreach (GladeChoiceRecord choice in content.Choices)
            {
                if (choice.IsPeaceful && PriceIn(choice, good, amount) is int price)
                {
                    best = SimMath.Max(best, EffectWorth.Of(choice.Effects, values) - values.WorthOf(new GoodAmount(good, price)));
                }
            }

            sum += best;
        }

        return contents.Count == 0 ? 0d : sum / contents.Count;
    }

    /// <summary>How much of <paramref name="good"/> <paramref name="choice"/> takes from a cart with that much; null when it can't pay for it.</summary>
    private static int? PriceIn(GladeChoiceRecord choice, DefinitionId good, int amount)
    {
        int price = 0;
        foreach (GladePriceRecord part in choice.Price)
        {
            int asked = part.Good == good ? part.Amount : part.Otherwise is GoodAmount other && other.Good == good ? other.Amount : -1;
            if (asked < 0)
            {
                return null;
            }

            price += asked;
        }

        return price <= amount ? price : choice.LeastShare > 0 && amount >= choice.LeastShare ? amount : null;
    }

    private void Send(IDesk desk, IValuer values, GladesRecord rules, GladeSurveyRecord survey, GladeView glade, GladeCallView call)
    {
        BotDaringRecord daring = desk.Character.Daring;
        Vector3 place = glade.Position;
        double way = desk.MetersTo(place) / desk.WorkerSpeed;
        if (_been.Contains(glade.Id) || !GladeGuess.Dares(glade, rules, daring) || desk.Errands.Count >= daring.MostHands || way >= call.SecondsToCall + call.SecondsLeft
            || !_calls.IsDue(glade.Id, desk.Seconds, daring.LeastSeconds, daring.MostSeconds, daring.HeedPerMille))
        {
            return;
        }

        List<GladeRecord> contents = GladeGuess.ContentsOf(glade, rules, desk.World, desk.Format, daring, desk.Faction);
        double seconds = call.SecondsToCall + (way * 2d) + survey.OpenSeconds + survey.TurnSeconds;
        double least = desk.HandWorth * seconds / 60d;
        double trust = (glade.Content == null ? daring.GuessPerMille : 1000) / 1000d * daring.NervePerMille / 1000d;
        (int Good, int Amount) best = (-1, 0);
        foreach ((int good, int amount) in LoadsFor(desk, contents, survey.CartLoad))
        {
            int missing = SimMath.Max(0, amount - desk.StockOf(desk.Seat, good));
            double cost = desk.CostOf(good, missing);
            if (missing > desk.ShelfOf(good) || cost > desk.QuickPurse)
            {
                continue;
            }

            // What isn't spent comes home, but sells for less than it was bought for.
            double gain = (trust * ExpectedOf(contents, desk.GoodAt(good).Id, amount, values)) - SimMath.Max(0d, cost - desk.SaleOf(good, missing));
            if (gain > least)
            {
                (least, best) = (gain, (good, amount));
            }
        }

        if (best.Good >= 0)
        {
            DefinitionId good = desk.GoodAt(best.Good).Id;
            if (desk.SendWorker(place, worker => MatchOrder.SendSurvey(desk.Seat, worker, glade.Id, good, best.Amount)))
            {
                _been.Add(glade.Id);
            }
            else
            {
                _calls.Forget(glade.Id);
            }
        }
    }

    /// <summary>Each Good that one of the Choices takes, with as much of it as the dearest of them asks for and the cart holds, in the order of the Market.</summary>
    private static List<(int Good, int Amount)> LoadsFor(IDesk desk, List<GladeRecord> contents, int cartLoad)
    {
        int[] most = new int[desk.GoodCount];
        void Note(DefinitionId good, int amount)
        {
            if (desk.IndexOf(good) is >= 0 and int index && amount <= cartLoad)
            {
                most[index] = SimMath.Max(most[index], amount);
            }
        }

        foreach (GladeRecord content in contents)
        {
            foreach (GladeChoiceRecord choice in content.Choices)
            {
                foreach (GladePriceRecord price in choice.Price)
                {
                    Note(price.Good, choice.LeastShare > 0 ? SimMath.Min(cartLoad, price.Amount) : price.Amount);
                    if (price.Otherwise is GoodAmount other)
                    {
                        Note(other.Good, choice.LeastShare > 0 ? SimMath.Min(cartLoad, other.Amount) : other.Amount);
                    }
                }
            }
        }

        List<(int, int)> loads = [];
        for (int i = 0; i < most.Length; i++)
        {
            if (most[i] > 0)
            {
                loads.Add((i, most[i]));
            }
        }

        return loads;
    }

    private void Choose(IDesk desk, IValuer values, GladesRecord rules, GladeView glade, SurveyPartyView party)
    {
        if (party.TurnSeconds is not float left || glade.Content is not GladeContentView content
            || (left > desk.Rules.EventLastSeconds && !_turns.IsDue(glade.Id, desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds)))
        {
            return;
        }

        GladeRecord record = GladeGuess.ContentOf(content, rules, desk.Faction);
        GladeChoiceView? best = null;
        double most = 0d;
        foreach (GladeChoiceView choice in content.Choices)
        {
            if (choice.Blocked != OrderRejection.None || record.Find(choice.Id) is not GladeChoiceRecord rule)
            {
                continue;
            }

            int price = 0;
            bool pays = true;
            foreach (GoodAmount part in choice.Price)
            {
                pays &= part.Good == party.Good;
                price += part.Amount;
            }

            int least = rule.LeastShare > 0 ? SimMath.Min(rule.LeastShare, price) : price;
            double worth = (EffectWorth.Of(rule.Effects, values) * content.KeepsPerMille / 1000d) - values.WorthOf(new GoodAmount(party.Good, SimMath.Min(price, party.Load)));
            if (pays && least <= party.Load && worth > most)
            {
                (best, most) = (choice, worth);
            }
        }

        if (best is GladeChoiceView chosen)
        {
            desk.Does(MatchOrder.ChooseInGlade(desk.Seat, glade.Id, chosen.Id));
        }
    }
}
