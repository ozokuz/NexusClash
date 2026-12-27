using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What it does at each kind of contest.</summary>
internal sealed partial class FieldEventDirector
{
    /// <summary>True as long as those it holds at a place itself have something to be there for.</summary>
    private static bool Holds(FieldDesk desk, MapEventView now, FieldView view) => desk.Mode.Events!.Get(now.Event).Contest switch
    {
        EscortWagons => !desk.IsStormNear && AreOnTheirWay(view) > 0,
        HoldKeep => view.Phase <= (int)KeepPhase.Storm,
        LastInRing => view.Phase == (int)RingPhase.On,
        _ => false,
    };

    private static int AreOnTheirWay(FieldView view)
    {
        int wagons = 0;
        foreach (FieldPart wagon in view.Parts)
        {
            wagons += wagon.State <= (int)WagonState.Rolls ? 1 : 0;
        }

        return wagons;
    }

    /// <summary>One beside the wagons where they leave the Map is escort enough, for all of them.</summary>
    private void Escort(Call call, EscortWagons rules)
    {
        int left = AreOnTheirWay(call.View);
        if (_held.Count > 0 || left == 0 || call.View.Way.Count == 0 || call.Desk.IsStormNear)
        {
            return;
        }

        Vector3 exit = call.View.Way[^1];
        double way = call.Desk.WayTo(exit);
        if (way < call.Now.SecondsLeft && call.Desk.ThreatsNear(exit, call.Desk.Rules.FleeMeters) == 0
            && call.Desk.Pays(call.Renown(left * rules.EscortRenown) + call.Prize(rules.Tip, left), call.Desk.LabourOf(1, call.Now.SecondsLeft + way)))
        {
            Post(call, call.Desk.PickHands(1, exit), exit, fights: false);
        }
    }

    /// <summary>Somebody at the nearer lock turns its key again and again, until somebody turns the other in the same moment.</summary>
    private void Turn(Call call, TurnKeys rules)
    {
        if (call.View.Phase != (int)VaultPhase.Shut)
        {
            return;
        }

        int spot = -1;
        for (int i = 0; i < call.View.Parts.Count; i++)
        {
            FieldPart part = call.View.Parts[i];
            if (part.Side != null && part.Side != call.Desk.Side)
            {
                continue;
            }

            if (call.Desk.HandsAt(call.Now.Id, i) > 0)
            {
                spot = i;
                break;
            }

            spot = spot < 0 || call.Desk.MetersTo(part.Place) < call.Desk.MetersTo(call.View.Parts[spot].Place) ? i : spot;
        }

        if (spot < 0)
        {
            return;
        }

        if (call.Desk.HandsAt(call.Now.Id) == 0)
        {
            double half = call.Prize(rules.Crates, rules.Count / 2d / rules.Crates.Count);
            Stand(call, spot, call.View.Parts[spot].Place, 1, half, call.Now.SecondsLeft / 2d);
        }
        else if (call.Desk.HandsAt(call.Now.Id, spot) == 0)
        {
            // Somebody else has the key where it stands, so it takes the other.
            call.Desk.Does(MatchOrder.AttendEvent(call.Desk.Side, call.Desk.UnitsAt(call.Now.Id), call.Now.Id, spot));
        }
        else if (call.Desk.IsThere(call.Now.Id))
        {
            Say(call, _picks.Dares(call.Now.Id, EventPicks.Betrays, call.Desk.Daring.DeceitPerMille) ? TurnKeys.Grab : TurnKeys.Share);
        }
    }

    /// <summary>Fires the machine as far as others thank for it, or all the way, and sends one that is its own through the town of a rival.</summary>
    private void Drive(Call call, DriveHulk rules)
    {
        FieldPart hulk = call.View.Parts[0];
        if (hulk.State == (int)HulkPhase.Waits && hulk.Side == call.Desk.Side)
        {
            if (call.View.Way.Count > 1)
            {
                Say(call, DriveHulk.SetOut);
            }
            else if (call.Desk.RivalHome is Vector3 rival && call.Desk.MetersFromHome(hulk.Place, rival) > call.Desk.Rules.TownMeters)
            {
                Say(call, DriveHulk.GoThere, rival);
            }
        }
        else if (hulk.State == (int)HulkPhase.Cold)
        {
            int burnt = 0;
            foreach (FieldPart fuel in call.View.Parts)
            {
                burnt += fuel.Count;
            }

            // It is worth the drive to whoever gives most, and thanks to the others.
            bool leads = call.Own.Score + rules.Fuel - burnt > call.BestRival();
            int wanted = SimMath.Min(rules.Fuel - burnt, leads ? rules.Fuel - burnt : rules.LeastHelp - call.Own.Score);
            BringBest(call, rules.Fuels, wanted, rules.PerTrip, leads ? call.Worth : call.Renown(rules.HelpRenown));
        }
    }

    private void Mend(Call call, MendDam rules)
    {
        FieldPart? crack = null;
        foreach (FieldPart part in call.View.Parts)
        {
            crack = call.IsOurs(part) ? part : crack ?? (part.Side == null ? part : null);
        }

        if (call.View.Phase == (int)DamPhase.Leaks)
        {
            Bring(call, rules.Good, crack is FieldPart own ? own.Most - own.Count : 0, rules.PerTrip, call.Worth + call.Renown(rules.MendRenown));
        }
    }

    /// <summary>A crew at a drum, once somebody else beats one or the thing goes for a road near its own town.</summary>
    private static void Drum(Call call, EatRoads rules)
    {
        int spot = -1;
        bool isAnswered = false;
        for (int i = 1; i < call.View.Parts.Count; i++)
        {
            FieldPart drum = call.View.Parts[i];
            isAnswered |= drum.Side is SideId side && !call.Desk.IsFriend(side);
            spot = call.Desk.HandsAt(call.Now.Id, i) > 0 ? i : spot < 0 && drum.Side == null ? i : spot;
        }

        bool isNear = call.Desk.Seconds > 0d && BotWorld.HorizontalDistance(call.View.Parts[0].Place, call.Desk.Home) < call.Desk.Rules.TownMeters * 2f;
        if (call.View.Phase == (int)EaterPhase.Creeps && spot > 0 && (isAnswered || isNear))
        {
            Stand(call, spot, call.View.Parts[spot].Place, rules.Crew, call.Renown(rules.DrumRenown) + (isNear ? call.Worth : 0d), rules.BeatSeconds * 2d);
        }
    }

    /// <summary>Fighters go into the keep before the Storm and stay until it is over, when nobody else is in it or they are more.</summary>
    private void Hold(Call call, HoldKeep rules, BotCombatDirector combat)
    {
        FieldPart keep = call.View.Parts[0];
        int free = rules.Places - keep.Count;
        if (_held.Count > 0 || call.View.Phase != (int)KeepPhase.Omen || combat.IsHqRecallActive || free <= 0)
        {
            return;
        }

        int rivals = call.BestRival();
        List<UnitState> fighters = call.Desk.Fighters(combat.IsInAttackGroup);
        int wanted = SimMath.Max(2, rivals * call.Desk.Rules.FightersPerCreature);
        double way = call.Way * call.Desk.Rules.FightersWayPerMille / 1000d;
        if (fighters.Count >= wanted && wanted <= free && way < call.Now.SecondsLeft && call.Desk.Pays(call.Renown(rules.HoldRenown) + call.Prize(rules.Toll, 5d), call.Desk.LabourOf(wanted, call.Now.SecondsLeft) / 2d))
        {
            fighters.Sort((a, b) => a.Id.CompareTo(b.Id));
            Post(call, fighters.GetRange(0, wanted).ConvertAll(unit => unit.Id), keep.Place, fights: rivals > 0);
        }
    }

    /// <summary>A Hero in good health goes into the ring: whoever stays until the end has something even when it loses.</summary>
    private void Fight(Call call, LastInRing rules, BotCombatDirector combat)
    {
        if (_held.Count > 0 || call.View.Phase != (int)RingPhase.On || call.Own.Said >= 0 || combat.IsHqRecallActive || combat.WaveCenter != null || call.Desk.Hero is not UnitState hero)
        {
            return;
        }

        int rivals = 0;
        foreach (FieldSide side in call.View.Sides)
        {
            rivals += call.Desk.IsFriend(side.Side) ? 0 : 1;
        }

        double gain = call.Renown(((rules.WinRenown - rules.StayRenown) / (rivals + 1d)) + rules.StayRenown);
        if (hero.Hp * 1000L >= hero.MaxHp * (long)call.Desk.Rules.HeroHpPerMille && call.Way < call.Now.SecondsLeft && call.Desk.Pays(gain, call.Desk.LabourOf(1, call.Now.SecondsLeft)))
        {
            Post(call, [hero.Id], call.View.Parts[0].Place, fights: true);
        }
    }

    /// <summary>Promises as many as it has beds, clothes and food for, in whole points of Renown, and then keeps its word.</summary>
    private void Shelter(Call call, TakeInPeople rules)
    {
        FieldDesk desk = call.Desk;
        int promised = SimMath.Max(0, call.Own.Said);
        if (promised > 0)
        {
            if (!Bring(call, rules.Clothes.Good, (promised - call.Own.Score) * rules.Clothes.Amount, rules.PerTrip, 0d, isPromised: true))
            {
                Bring(call, rules.Food.Good, (promised - call.Own.Score) * rules.Food.Amount, rules.PerTrip, 0d, isPromised: true);
            }

            return;
        }

        int most = SimMath.Min(desk.SpareBeds, call.View.Parts[0].Most - call.View.Parts[0].Count);
        most = SimMath.Min(most, SimMath.Min(desk.SpareOf(rules.Clothes.Good) / rules.Clothes.Amount, desk.SpareOf(rules.Food.Good) / rules.Food.Amount));

        // What its people can carry there in time.
        double trips = SimMath.Max(0d, (call.Now.SecondsLeft / SimMath.Max(1d, call.Way * 2d)) - 1d) * SimMath.Max(1, SimMath.Min(desk.FreeHands, call.Record.RoughWorkers));
        most = SimMath.Min(most, (int)(trips * rules.PerTrip / (rules.Clothes.Amount + rules.Food.Amount)));
        most -= most % rules.PeoplePerRenown;
        double cost = desk.WorthOf(rules.Clothes with { Amount = rules.Clothes.Amount * most }) + desk.WorthOf(rules.Food with { Amount = rules.Food.Amount * most })
            + desk.LabourOf(1, call.Way * 2d * most * (rules.Clothes.Amount + rules.Food.Amount) / rules.PerTrip);
        if (most > 0 && desk.FreeHands > 0 && !desk.IsStormNear && desk.Pays(call.Renown(most / rules.PeoplePerRenown) + call.Prize([rules.Gift with { Amount = SimMath.Max(1, rules.Gift.Amount * most) }]), cost))
        {
            Say(call, most);
        }
    }

    /// <summary>Has the machine explain what it explains, as long as nobody jammed it and its Side doesn't know it.</summary>
    private void Learn(Call call, FeedMachine rules)
    {
        if (Jams(call, rules))
        {
            return;
        }

        int wanted = call.Own.Said >= 0 || call.View.Parts[0].Good is not DefinitionId idea || !call.Desk.CanLearn(idea) ? 0 : rules.Food.Amount - call.Own.Score;
        Bring(call, rules.Food.Good, wanted, rules.PerTrip, call.View.Parts[0].Good is DefinitionId known && call.Desk.KnowledgeOf(known) is > 0 and int knowledge
            ? knowledge * (rules.KnowledgePercent / 100d) * call.Desk.Guesses.KnowledgeCredits * call.Desk.Daring.NervePerMille / 1000d : call.Worth);
    }

    /// <summary>Has the machine chew on something else until the event is over, so that rivals who fed it hear nothing. That costs Renown, so it is for those who dare and only pays against several or for a costly answer.</summary>
    private bool Jams(Call call, FeedMachine rules)
    {
        double time = call.Now.SecondsLeft - (call.Way * 2d);
        bool isWaiting = call.Own.Score > 0 && call.Own.Said < 0;
        if (isWaiting || time <= 0d || time > rules.JamSeconds + rules.AnswerSeconds || call.View.Parts[0] is not { Good: DefinitionId idea, State: not (int)MachinePhase.Jammed } || !_picks.Dares(call.Now.Id, EventPicks.Betrays, call.Desk.Daring.DeceitPerMille))
        {
            return false;
        }

        int waiting = 0;
        foreach (FieldSide side in call.View.Sides)
        {
            waiting += !call.Desk.IsFriend(side.Side) && side is { Score: > 0, Said: < 0 } ? 1 : 0;
        }

        double answer = call.Desk.KnowledgeOf(idea) is > 0 and int knowledge ? knowledge * (rules.KnowledgePercent / 100d) * call.Desk.Guesses.KnowledgeCredits : call.Record.RoughWorth;
        double gain = (waiting * answer * call.Desk.Guesses.RivalPerMille / 1000d) - call.Renown(rules.JamRenown);
        return waiting > 0 && Bring(call, rules.Jam.Good, rules.Jam.Amount, rules.PerTrip, gain);
    }

    /// <summary>Sells what it has too much of for the lot that is worth most to it.</summary>
    private void Trade(Call call, HoldFair rules)
    {
        int tokens = SimMath.Max(0, call.Own.Said);
        int best = -1;
        FairWare goods = default;
        double most = 0d;
        for (int i = 0; i < call.View.Parts.Count; i++)
        {
            if (call.View.Parts[i] is not { Good: DefinitionId good, Side: null } part || WareOf(rules, good) is not FairWare lot || part.Count < lot.Lot)
            {
                continue;
            }

            double worth = call.Desk.WorthOf(new GoodAmount(good, lot.Lot));
            if (rules.PriceOf(lot) <= tokens && worth > most)
            {
                (best, most) = (i, worth);
            }
        }

        if (best >= 0)
        {
            Say(call, best);
            return;
        }

        foreach (FieldPart table in call.View.Parts)
        {
            if (table is not { Good: DefinitionId wanted, Side: null } || WareOf(rules, wanted) is not FairWare lot || table.Count < lot.Lot)
            {
                continue;
            }

            foreach (FieldPart other in call.View.Parts)
            {
                if (other is not { Good: DefinitionId good, Side: null } || good == wanted || WareOf(rules, good) is not FairWare ware)
                {
                    continue;
                }

                int amount = (rules.PriceOf(lot) - tokens + ware.Tokens - 1) / ware.Tokens;
                double gain = (call.Desk.WorthOf(new GoodAmount(wanted, lot.Lot)) * call.Desk.Daring.NervePerMille / 1000d) - call.Desk.WorthOf(new GoodAmount(good, amount));
                if (gain > most && call.Desk.CanSpare(new GoodAmount(good, amount)))
                {
                    (goods, most) = (ware with { Lot = amount }, gain);
                }
            }
        }

        if (goods.Lot > 0 && call.Desk.HandsAt(call.Now.Id) == 0)
        {
            Bring(call, goods.Good, goods.Lot, rules.PerTrip, most + call.Desk.WorthOf(new GoodAmount(goods.Good, goods.Lot)) + (call.Own.Score == 0 ? call.Renown(rules.KindsRenown) / 2d : 0d));
        }
        else if (goods.Lot == 0)
        {
            Leave(call);
        }
    }

    private static FairWare? WareOf(HoldFair rules, DefinitionId good)
    {
        foreach (FairWare ware in rules.All)
        {
            if (ware.Good == good)
            {
                return ware;
            }
        }

        return null;
    }

    /// <summary>A little more than the kindest rival brought since it last walked.</summary>
    private void Tend(Call call, TendWalker rules)
    {
        // It takes whatever it is brought, also while it walks, so somebody has to say when that is enough.
        int brought = SimMath.Max(0, call.Own.Said);
        BringBest(call, rules.Gifts, call.View.Phase == (int)WalkerPhase.Rests ? call.BestRival(said: true) + rules.PerTrip - brought : 0, rules.PerTrip, call.Worth, brought);
    }

    /// <summary>A line behind a herd that is near home: it drives it into the town and catches it there.</summary>
    private static void Herd(Call call, TurnHerd rules)
    {
        FieldPart herd = call.View.Parts[0];
        float meters = BotWorld.HorizontalDistance(herd.Place, call.Desk.Home);
        if (herd.State >= (int)HerdPhase.Caught || meters > rules.HomeRadius + rules.DriveMetres)
        {
            Leave(call);
            return;
        }

        if (call.Desk.HandsAt(call.Now.Id) < rules.Line)
        {
            Stand(call, TurnHerd.Herd, herd.Place, rules.Line, call.Prize(rules.Catch), rules.CatchSeconds + rules.EatSeconds + rules.DriveSeconds);
        }
        else if (meters > rules.HomeRadius * call.Desk.Rules.DrivePerMille / 1000f && herd.State != (int)HerdPhase.Runs)
        {
            Say(call, TurnHerd.Drive, call.Desk.Home + (Vector3.Normalize(herd.Place - call.Desk.Home) * (rules.HomeRadius * 0.6f)));
        }
    }

    /// <summary>Cuts along and leaves before the seam may break: the careful early, the bold a little late.</summary>
    private static void Cut(Call call, CutSeam rules)
    {
        FieldPart seam = call.View.Parts[0];
        int enough = SimMath.Min(rules.BreaksTo - 1, (int)(rules.BreaksFrom * SimMath.Min(1.2d, call.Desk.Daring.NervePerMille / 1000d)));
        if (seam.State != (int)SeamPhase.Hums || seam.Count >= enough)
        {
            Leave(call);
            return;
        }

        double share = (enough - seam.Count) / (call.BestRival() > 0 ? 2d : 1d);
        int hands = SimMath.Max(1, SimMath.Min(call.Desk.HandsAt(call.Now.Id, 0) + call.Desk.FreeHands, call.Record.RoughWorkers));
        Stand(call, 0, seam.Place, hands, call.Prize([new GoodAmount(rules.Good, SimMath.Max(1, (int)share))]), share * rules.CutSeconds / hands, isAllOrNone: false);
    }

    /// <summary>A crew at the ropes. The bold haul it home, the others sell it where it lies.</summary>
    private static void Haul(Call call, LieInCrater rules)
    {
        FieldPart egg = call.View.Parts[0];
        if (egg.State >= (int)EggPhase.Home)
        {
            return;
        }

        bool isBold = call.Desk.Daring.NervePerMille >= 1000;
        if (egg.Side == call.Desk.Side)
        {
            if (!isBold)
            {
                Say(call, LieInCrater.Sell);
            }

            return;
        }

        int crew = SimMath.Max(rules.Crew, call.IsOurs(egg) ? int.MaxValue : egg.Side == null ? 0 : egg.Count + 1);
        Stand(call, LieInCrater.Ropes, egg.Place, crew, isBold ? call.Worth * 2d : call.Prize([rules.Payment]), isBold ? call.Way * 2d : 10d);
    }

    private void Lure(Call call, LureChild rules)
    {
        FieldPart heap = call.View.Parts[0];
        int wanted = heap.Side == call.Desk.Side ? 0 : SimMath.Max(rules.Least, heap.Count + 1) - call.Own.Score;
        Bring(call, rules.Food, UpTo(call, rules.Food, wanted, call.Own.Score, call.Worth), rules.PerTrip, call.Worth);
    }

    private void Apologize(Call call, VisitOwners rules)
    {
        foreach (FieldPart part in call.View.Parts)
        {
            if (part.Side == call.Desk.Side && part.Good == rules.Apology.Good && part.Most > 0)
            {
                Bring(call, rules.Apology.Good, part.Most - part.Count, rules.PerTrip, call.Desk.Guesses.HarmCredits * 2d);
                return;
            }
        }
    }

    /// <summary>Those who read signs look at the clues first and go by what most of them say. The others give, or don't, as they trust people.</summary>
    private void Support(Call call, AskSupport rules)
    {
        if (call.Own.Said >= 0)
        {
            return;
        }

        int real = 0;
        int fraud = 0;
        int next = -1;
        for (int i = AskSupport.FirstClue; i < call.View.Parts.Count; i++)
        {
            FieldPart clue = call.View.Parts[i];
            real += clue.State == AskSupportContest.SaysReal ? 1 : 0;
            fraud += clue.State == AskSupportContest.SaysFraud ? 1 : 0;
            next = clue.State == AskSupportContest.Unread && (next < 0 || call.Desk.MetersTo(clue.Place) < call.Desk.MetersTo(call.View.Parts[next].Place)) ? i : next;
        }

        if (call.Desk.Daring.ReadsSigns && SimMath.Max(real, fraud) < 2 && next > 0 && call.Own.Score == 0)
        {
            if (call.Desk.HandsAt(call.Now.Id) == 0 && _picks.IsFirst(call.Now.Id, Clue + next))
            {
                Stand(call, next, call.View.Parts[next].Place, 1, call.Worth, rules.ClueSeconds);
            }

            if (call.Desk.HandsAt(call.Now.Id) > 0 || call.Desk.HasActed)
            {
                return;
            }
        }

        if (fraud > real)
        {
            Say(call, AskSupportContest.Fraud);
        }
        else if (real > 0 || _picks.Dares(call.Now.Id, EventPicks.Trusts, call.Desk.Daring.TrustPerMille))
        {
            bool canPay = call.Own.Score > 0 || (call.Desk.CanSpare(rules.Clothes) && call.Desk.CanSpare(rules.Steel));
            for (int i = 0; canPay && i < AskSupport.FirstClue && !call.Desk.HasActed; i++)
            {
                FieldPart pile = call.View.Parts[i];
                Bring(call, pile.Good!.Value, pile.Most - pile.Count, rules.PerTrip, call.Worth);
            }
        }
    }

    private void Sign(Call call)
    {
        foreach (FieldPart plot in call.View.Parts)
        {
            if (plot.Side == call.Desk.Side && plot.State == OfferPlotsContest.Free && _picks.Dares(call.Now.Id, EventPicks.Trusts, call.Desk.Daring.TrustPerMille))
            {
                Say(call, OfferPlotsContest.Sign);
                return;
            }
        }
    }

    /// <summary>Buys what is for sale there, or tops the bid for it, while that costs it less than it takes it to be worth.</summary>
    private void Buy(Call call)
    {
        for (int i = 0; i < call.View.Parts.Count; i++)
        {
            FieldPart lot = call.View.Parts[i];
            if (lot is { State: 0, Good: DefinitionId good, Most: > 0 } && call.Desk.CanSpare(new GoodAmount(good, lot.Most)) && call.Desk.Pays(call.Worth, call.Desk.WorthOf(new GoodAmount(good, lot.Most)))
                && _picks.Delays.IsDue((call.Now.Id, ((i + 1) * 1000) + lot.Most), call.Desk.Seconds, call.Desk.Daring.LeastSeconds / 2, call.Desk.Daring.MostSeconds / 2) && Say(call, i))
            {
                return;
            }
        }
    }

    /// <summary>Fetches what lies there for its own Side.</summary>
    private static void Fetch(Call call)
    {
        foreach (FieldPart part in call.View.Parts)
        {
            if (part is { Good: DefinitionId good, Count: > 0 } && part.Side == call.Desk.Side && !call.Desk.IsStormNear && call.Desk.HandsAt(call.Now.Id) == 0
                && call.Desk.Pays(call.Prize([new GoodAmount(good, part.Count)]), call.Desk.LabourOf(1, call.Way * 2d)))
            {
                List<EntityId> hands = call.Desk.PickHands(SimMath.Max(1, SimMath.Min(2, call.Record.RoughWorkers)), part.Place);
                if (hands.Count > 0)
                {
                    call.Desk.Does(MatchOrder.FetchFromEvent(call.Desk.Side, hands, call.Now.Id, 0));
                }

                return;
            }
        }
    }

    /// <summary>Brings the one of <paramref name="goods"/> that costs it least, until that and what it <paramref name="brought"/> are worth more than the <paramref name="gain"/>.</summary>
    private void BringBest(Call call, ValueList<DefinitionId> goods, int amount, int perTrip, double gain, int brought = 0)
    {
        DefinitionId? best = null;
        double least = double.PositiveInfinity;
        foreach (DefinitionId good in goods)
        {
            double worth = call.Desk.WorthOf(new GoodAmount(good, 1)) - (call.Desk.UnitsBringing(call.Now.Id, good).Count > 0 ? 1e6d : 0d);
            if (worth < least && (amount <= 0 || worth < 0d || call.Desk.CanSpare(new GoodAmount(good, amount))))
            {
                (best, least) = (good, worth);
            }
        }

        if (best is DefinitionId cheapest)
        {
            Bring(call, cheapest, UpTo(call, cheapest, amount, brought, gain), perTrip, gain);
        }
    }
}
