using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Contests that Workers go to for something there, and those where one only says something.</summary>
internal sealed partial class EventDirector
{
    /// <summary>Carries home the finest crates that will still be there when a Worker comes.</summary>
    private void Empty(Call call, EmptyRows rules, EmptyRowsView view)
    {
        if (call.FreeHands <= 0 || call.Ground is not Vector3 place)
        {
            return;
        }

        (int Row, double Gain) best = (-1, call.LabourOf(call.Way * 2d));
        double burnsIn = view.Seconds;
        for (int i = 0; i < view.Rows.Count; i++)
        {
            CrateRowView row = view.Rows[i];
            if (row.IsBurnt)
            {
                continue;
            }

            double worth = call.Values.WorthOf(new GoodAmount(row.Good, row.Amount)) * call.Nerve;
            if (row.Left > HandsAt(call.Desk, i) && burnsIn > call.Way && worth > best.Gain)
            {
                best = (i, worth);
            }

            burnsIn += rules.RowSeconds;
        }

        if (best.Row >= 0)
        {
            Sends(call, place, worker => MatchOrder.FetchFromEvent(call.Desk.Seat, [worker], call.Now.Id, best.Row));
        }
    }

    /// <summary>Has somebody stand wherever a stake is yet to come that is worth the wait until the end, the best first.</summary>
    private void Hold(Call call, PlantStakes rules, PlantStakesView view)
    {
        double claim = call.Values.ClaimWorth;
        foreach (EventEffect reward in call.Record.Rewards)
        {
            claim = reward is StakesToClaims stakes ? SimMath.Max(claim, stakes.ClaimCredits) : claim;
        }

        (int Stake, double Gain) best = (-1, 0d);
        double labour = call.LabourOf(call.Now.SecondsLeft + call.Way);
        for (int i = 0; i < view.Stakes.Count; i++)
        {
            // She takes her time to get to the later ones. Somebody else may stand there too, and then they share.
            double comesIn = i == 0 ? rules.LeadSeconds : rules.LeadSeconds + (i * rules.WaitSeconds);
            double gone = call.Record.StaySeconds - call.Now.SecondsLeft;
            double gain = (view.Stakes[i].Claims * claim * call.Nerve * call.Daring.GuessPerMille / 1000d) - labour;
            if (!view.Stakes[i].IsPlanted && HandsAt(call.Desk, i) == 0 && (i > 0 || comesIn - gone > call.Way) && gain > best.Gain)
            {
                best = (i, gain);
            }
        }

        if (best.Stake >= 0 && call.FreeHands > 0 && call.Desk.View.Events?.Grounds is { } grounds && best.Stake < call.Now.Grounds.Count)
        {
            Vector3 place = grounds[call.Now.Grounds[best.Stake]].Position;
            Sends(call, place, worker => MatchOrder.AttendEvent(call.Desk.Seat, [worker], call.Now.Id, best.Stake));
        }
    }

    /// <summary>Sends one Worker to try out what is in a closed lot, one test after the other, and bids at the end what those things are worth that it can still be.</summary>
    private void Test(Call call, SealedBid rules, SealedBidView view)
    {
        double worth = 0d;
        int possible = 0;
        foreach (LotContent content in rules.Contents)
        {
            if (view.CanBe(content))
            {
                worth += call.Values.WorthOf(new GoodAmount(content.Good, content.Amount));
                possible++;
            }
        }

        worth = possible == 0 ? 0d : worth / possible * call.Nerve * call.Desk.Character.BidPerMille / 1000d;
        if (worth < rules.LeastBid || call.Ground is not Vector3 place)
        {
            return;
        }

        int next = -1;
        for (int i = 0; i < rules.Tests; i++)
        {
            int test = (i + _picks.PickOf(call.Now.Id, Picks, rules.Tests)) % rules.Tests;
            bool isDone = false;
            foreach (TestView done in view.Tests)
            {
                isDone |= done.Test == test && done.Says != null;
            }

            next = next < 0 && !isDone ? test : next;
        }

        // Somebody at a Glade has nothing to do with it.
        EntityId tester = EntityId.None;
        foreach (ErrandHand hand in call.Desk.Errands)
        {
            tester = hand.Spot >= 0 ? hand.Unit : tester;
        }

        if (tester.IsNone)
        {
            if (view.Bids.Count == 0 && call.FreeHands > 0 && worth > rules.LeastBid + call.LabourOf(call.Now.SecondsLeft))
            {
                Sends(call, place, worker => MatchOrder.AttendEvent(call.Desk.Seat, [worker], call.Now.Id, SimMath.Max(0, next)));
            }

            return;
        }

        if (next >= 0 && HandsAt(call.Desk, next) == 0 && call.Now.SecondsLeft > rules.TestSeconds)
        {
            call.Desk.Does(MatchOrder.AttendEvent(call.Desk.Seat, [tester], call.Now.Id, next));
            return;
        }

        bool isTime = call.Now.SecondsLeft <= call.Desk.Rules.EventLastSeconds + _picks.PickOf(call.Now.Id, Lasts, call.Desk.Rules.EventLastSeconds);
        double bid = SimMath.Min(worth, call.Desk.QuickPurse);
        if (view.IsThere && isTime && view.Bids.Count == 0 && bid >= rules.LeastBid)
        {
            call.Desk.Does(MatchOrder.BidAtEvent(call.Desk.Seat, call.Now.Id, Economy.Credits.Of((int)bid)));
        }
    }

    /// <summary>Feeds beasts that nobody leads, or that somebody else leads with worse food, as long as what is on their backs is worth the meals.</summary>
    private void Lead(Call call, LeadBeasts rules, LeadBeastsView view)
    {
        double speed = SimMath.Max(0.5d, call.Desk.Definitions.GetUnit(rules.Beast).Speed);
        double meals = SimMath.Max(1d, SimMath.Ceiling(call.Way * call.Desk.WorkerSpeed / speed / rules.MealSeconds));
        int own = 0;
        foreach (BeastView beast in view.Beasts)
        {
            own += beast.Side == call.Desk.Seat && !beast.IsHome ? 1 : 0;
        }

        int food = -1;
        double cost = double.PositiveInfinity;
        for (int i = 0; i < rules.Foods.Count; i++)
        {
            int good = call.Desk.IndexOf(rules.Foods[i]);
            double price = good < 0 ? double.PositiveInfinity : call.CostOf(good, (int)meals * rules.Meal);

            // Better food keeps others from turning the beast round, so it goes for the best that isn't much dearer.
            if (price < cost * 0.7d)
            {
                (food, cost) = (i, price);
            }
        }

        double worth = rules.Load * (rules.LeastPrice + rules.MostPrice) / 2d * call.Nerve * call.Daring.GuessPerMille / 1000d;
        if (food < 0)
        {
            return;
        }

        int meal = call.Desk.IndexOf(rules.Foods[food]);
        int hungry = SimMath.Max(own, call.Desk.Errands.Count) + (call.FreeHands > 0 ? 1 : 0);
        _kept[meal] = hungry * rules.Meal * 2;
        if (worth < cost + call.LabourOf((call.Way * 2d) + (call.Way * call.Desk.WorkerSpeed / speed)) || call.FreeHands <= 0 || call.Now.SecondsLeft < call.Way * (1d + (call.Desk.WorkerSpeed / speed)))
        {
            if (call.Desk.Errands.Count > 0)
            {
                BuyFor(call, meal, _kept[meal]);
            }

            return;
        }

        for (int i = 0; i < view.Beasts.Count; i++)
        {
            BeastView beast = view.Beasts[i];
            bool isFree = beast.Side == null || (!IsMine(call.Desk, beast.Side) && FoodIndex(rules, beast.Food) > food);
            if (beast.Unit.IsNone || beast.IsHome || !isFree || IsSomebodyAt(call.Desk, i, rules.Count))
            {
                continue;
            }

            BuyFor(call, meal, _kept[meal]);
            Vector3 place = PlaceOf(call.Desk, beast.Unit) ?? call.Ground ?? default;
            Sends(call, place, worker => MatchOrder.AttendEvent(call.Desk.Seat, [worker], call.Now.Id, rules.SpotOf(i, food)));
            return;
        }
    }

    private static Vector3? PlaceOf(IDesk desk, EntityId unit)
    {
        foreach (UnitView seen in desk.View.Units)
        {
            if (seen.Id == unit)
            {
                return seen.Position;
            }
        }

        return null;
    }

    private static int FoodIndex(LeadBeasts rules, DefinitionId? food)
    {
        for (int i = 0; i < rules.Foods.Count; i++)
        {
            if (rules.Foods[i] == food)
            {
                return i;
            }
        }

        return rules.Foods.Count;
    }

    private static bool IsSomebodyAt(IDesk desk, int beast, int count)
    {
        foreach (ErrandHand hand in desk.Errands)
        {
            if (hand.Spot >= 0 && hand.Spot % count == beast)
            {
                return true;
            }
        }

        return false;
    }

    private static int HandsAt(IDesk desk, int spot)
    {
        int count = 0;
        foreach (ErrandHand hand in desk.Errands)
        {
            count += hand.Spot == spot ? 1 : 0;
        }

        return count;
    }

    /// <summary>Takes the strangers' Credits for land it doesn't use, if it is one to ask no questions.</summary>
    private void Sign(Call call, FieldView view)
    {
        foreach (FieldPart plot in view.Parts)
        {
            if (plot.Side == call.Desk.Seat && plot.State == OfferPlotsContest.Free && _picks.Dares(call.Now.Id, EventPicks.Trusts, call.Daring.TrustPerMille))
            {
                call.Desk.Does(MatchOrder.ChooseAtEvent(call.Desk.Seat, call.Now.Id, OfferPlotsContest.Sign));
            }
        }
    }

    /// <summary>Buys what is for sale there, or tops the bid for it, while it is cheaper than what it takes it to be worth.</summary>
    private void Buy(Call call, FieldView view)
    {
        double most = SimMath.Min(call.Record.RoughWorth * call.Nerve * call.Desk.Character.BidPerMille / 1000d, call.Desk.BasePurse);
        for (int i = 0; i < view.Parts.Count; i++)
        {
            FieldPart lot = view.Parts[i];
            if (lot.State == 0 && lot.Most > 0 && lot.Most <= most
                && _picks.Delays.IsDue((call.Now.Id, Offers + (i * Offers) + lot.Most), call.Desk.Seconds, call.Desk.Rules.AnswerLeastSeconds, call.Desk.Rules.AnswerMostSeconds)
                && call.Desk.Does(MatchOrder.ChooseAtEvent(call.Desk.Seat, call.Now.Id, i)))
            {
                return;
            }
        }
    }

    /// <summary>Fetches what was left for it.</summary>
    private void Fetch(Call call, LeaveTable rules, FieldView view)
    {
        for (int i = 1; i < view.Parts.Count; i++)
        {
            if (view.Parts[i].Side == call.Desk.Seat && view.Parts[i].State == LeaveTableContest.Waits && call.Desk.Errands.Count == 0
                && call.Values.WorthOf(rules.Crate) > call.LabourOf(call.Way * 2d) && call.Now.SecondsLeft > call.Way)
            {
                Sends(call, view.Parts[i].Place, worker => MatchOrder.FetchFromEvent(call.Desk.Seat, [worker], call.Now.Id, 0));
            }
        }
    }
}
