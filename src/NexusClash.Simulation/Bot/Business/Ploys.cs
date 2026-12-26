using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>The best a Bot could do with a Scheme now.</summary>
/// <param name="Value">What that is worth to it, in Credits.</param>
/// <param name="Good">The Good whose price it moves; -1 for none.</param>
internal readonly record struct Ploy(SchemeRecord Scheme, double Value, MatchOrder Order, int Good = -1);

/// <summary>
/// Works out what a Scheme is worth to a Bot, on the target where it is worth most. It asks only for what the card does, so a new Scheme made of these effects needs nothing here. What a rival loses counts for something
/// too, most of all for one the Bot is buying out.
/// </summary>
internal sealed class Ploys
{
    private const int GatePlaces = 6;
    private const double GateSeconds = 10d;
    private readonly Doubts _doubts;
    private double _gateAt = double.NegativeInfinity;
    private (Vector3 Place, double Value)? _gate;

    public Ploys(Doubts doubts) => _doubts = doubts;

    /// <summary>How many Schemes others bought lately, as the ticker says.</summary>
    public int AroundOthers { get; set; }

    /// <summary>The target on which <paramref name="scheme"/> is worth most now, except those <paramref name="isRefused"/> knows of; null when it is worth nothing anywhere.</summary>
    public Ploy? BestOf(IDesk desk, SchemeRecord scheme, Predicate<MatchOrder> isRefused)
    {
        Ploy? best = null;
        foreach (Ploy ploy in All(desk, scheme))
        {
            if (ploy.Value > (best?.Value ?? 0d) && !isRefused(ploy.Order))
            {
                best = ploy;
            }
        }

        return best;
    }

    /// <summary>How much a loss of <paramref name="rival"/> counts for, as a share of what it loses.</summary>
    public static double HarmOf(IDesk desk, SideId rival)
    {
        rival = Sight.OwnerOf(desk.View, rival);
        List<SideView> rivals = RivalsOf(desk);
        if (rival == desk.Target || rivals.Count == 1)
        {
            return 1d;
        }

        foreach (SideView other in rivals)
        {
            if (WorthOf(other) > WorthOf(desk.View.SideOf(rival)))
            {
                return desk.Rules.OthersHarmPerMille / 1000d;
            }
        }

        return desk.Rules.LeaderHarmPerMille / 1000d;
    }

    /// <summary>The rivals that are still their own, in Seat order.</summary>
    public static List<SideView> RivalsOf(IDesk desk)
    {
        TeamId team = desk.View.SideOf(desk.Seat)!.Team;
        List<SideView> rivals = [];
        foreach (SideView side in desk.View.Sides)
        {
            if (side.Team != team && side.Owner == null && !side.IsDefeated)
            {
                rivals.Add(side);
            }
        }

        return rivals;
    }

    public static double WorthOf(SideView? side) => side?.Worth is { } worth ? BusinessWorld.ToDouble(worth.Worth) : 0d;

    private IEnumerable<Ploy> All(IDesk desk, SchemeRecord scheme)
    {
        CardRecord card = scheme.Card;
        switch (card.Target)
        {
            case CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding:
                bool own = card.Target == CardTargetKind.OwnBuilding;
                foreach (BuildingView building in desk.View.Buildings)
                {
                    if (own ? desk.View.Controlled.Contains(building.Side) : IsRivals(desk, building.Side))
                    {
                        yield return new Ploy(scheme, building.IsUnderConstruction == true || building.IsDeconstructing == true || (own && IsOn(desk, card, building.Id, null)) ? 0d : OnBuilding(desk, card, building, own), MatchOrder.PlayScheme(desk.Seat, card.Id, building.Id));
                    }
                }

                break;
            case CardTargetKind.Good when card.EffectOf<MovePrice>() is MovePrice move:
                for (int good = 0; good < desk.GoodCount; good++)
                {
                    bool rests = _doubts.IsMoved(good) || desk.Seconds - _doubts.MovedAt(good) < desk.Economy.Schemes!.BuildingRestSeconds;
                    yield return new Ploy(scheme, rests ? 0d : OnGood(desk, card, move, good), MatchOrder.PlaySchemeOnGood(desk.Seat, card.Id, good), good);
                }

                break;
            case CardTargetKind.RivalSide:
                foreach (SideView rival in RivalsOf(desk))
                {
                    yield return new Ploy(scheme, OnRival(desk, card, rival), MatchOrder.PlaySchemeOnSide(desk.Seat, card.Id, rival.Side));
                }

                break;
            case CardTargetKind.AnySide when card.EffectOf<CloseShareTrade>() != null && FinalCallToStop(desk) is FinalCall call && desk.View.SideOf(call.Side)?.Shares is SideSharesView threatened:
                // That puts it off for as long as a Share taken back would, at best.
                yield return new Ploy(scheme, HarmOf(desk, call.Buyer) * BusinessWorld.ToDouble(threatened.Prices.Held), MatchOrder.PlaySchemeOnSide(desk.Seat, card.Id, call.Side));
                break;
            case CardTargetKind.OwnSide or CardTargetKind.AnySide:
                yield return new Ploy(scheme, IsOn(desk, card, EntityId.None, desk.Seat) ? 0d : OnItself(desk, card), MatchOrder.PlaySchemeOnSide(desk.Seat, card.Id, desk.Seat));
                break;
            case CardTargetKind.RivalPlace when card.EffectOf<HoldPlace>() != null:
                foreach (StakeView stake in desk.View.Land?.Stakes ?? [])
                {
                    if (IsRivals(desk, stake.Side) && stake.Building is DefinitionId planned)
                    {
                        yield return new Ploy(scheme, Delay(desk, card, stake.Side, planned), MatchOrder.PlayScheme(desk.Seat, card.Id, stake.Id));
                    }
                }

                foreach (BuildingView site in desk.View.Buildings)
                {
                    if (site.IsUnderConstruction == true && IsRivals(desk, site.Side))
                    {
                        yield return new Ploy(scheme, Delay(desk, card, site.Side, site.Definition), MatchOrder.PlayScheme(desk.Seat, card.Id, site.Id));
                    }
                }

                break;
            case CardTargetKind.Ground when card.EffectOf<TollFreight>() is TollFreight toll:
                if (BestGate(desk, toll) is (Vector3 place, double value))
                {
                    yield return new Ploy(scheme, value, MatchOrder.PlaySchemeOnGround(desk.Seat, card.Id, place));
                }

                break;
        }
    }

    /// <summary>A Final Call by which one rival buys another; null when none runs.</summary>
    private static FinalCall? FinalCallToStop(IDesk desk)
    {
        foreach (FinalCall call in desk.View.Buyouts?.FinalCalls ?? [])
        {
            if (IsRivals(desk, call.Side) && IsRivals(desk, call.Buyer))
            {
                return call;
            }
        }

        return null;
    }

    private double OnBuilding(IDesk desk, CardRecord card, BuildingView building, bool own)
    {
        double value = 0d;
        double earns = own ? desk.EarningsAt(building.Id) : 0d;
        foreach (CardEffect effect in card.Effects)
        {
            value += effect switch
            {
                StopWork when !own => HarmOf(desk, building.Side) * EarningsOf(desk, building) * card.Seconds / 60d,
                ChangeSpeed speed when own => earns * GainedMinutes(card, speed),
                GuardBuilding when own && AroundOthers > 0 && !IsGuarded(desk, building.Id) => (earns + desk.Economy.Schemes!.Catalogue[0].Credits) * desk.Rules.GuardPerMille / 1000d,
                _ => 0d,
            };
        }

        return value;
    }

    /// <summary>What it gets out of a moved price: for what it makes and has to spare, and for a lot it buys while that is cheap. What rivals make of the Good counts against it.</summary>
    private static double OnGood(IDesk desk, CardRecord card, MovePrice move, int good)
    {
        double factor = move.PerMille / 1000d;
        double after = move.AfterPerMille / 1000d;
        double kept = 1d - (desk.Economy.SaleFeePerMille / 1000d);
        double flow = desk.PaceOf(good);
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (IsRivals(desk, building.Side) && ShockSources.GoodOf(building, desk.Definitions) == desk.GoodAt(good).Id)
            {
                flow -= HarmOf(desk, building.Side) * MadeAt(desk, building, good);
            }
        }

        double lot = desk.CostOf(good, Stash.LotOf(desk, good, desk.Character.ShockCredits));
        double trade = lot * (factor > 1d ? (factor * kept) - 1d : (after * kept) - factor);
        double spare = factor > 1d ? desk.SaleOf(good, desk.SpareOf(good)) * (factor - 1d) : 0d;
        return (flow * desk.PriceOf(good) * (factor - 1d) * card.Seconds / 60d) + SimMath.Max(0d, trade) + spare;
    }

    private double OnRival(IDesk desk, CardRecord card, SideView rival)
    {
        double value = 0d;
        foreach (CardEffect effect in card.Effects)
        {
            switch (effect)
            {
                case MoveSharePrice { PerMille: < 1000 } move when rival.Shares is SideSharesView shares && desk.Economy is { Shares: ShareRecord rules, Buyouts: BuyoutRecord buyouts }:
                    int held = HeldBy(shares, desk.Seat);
                    int wanted = rival.Side == desk.Target ? buyouts.SharesNeeded - held : desk.Character.RivalShares - held;
                    value += SimMath.Clamp(wanted, 0, 1 + (card.Seconds / SimMath.Max(1, rules.WaitSeconds))) * BusinessWorld.ToDouble(shares.Prices.Open) * (1000 - move.PerMille) / 1000d;
                    break;
                case ReadBooks when rival.Books == null:
                    value += desk.Rules.ReadGain * HarmOf(desk, rival.Side);
                    break;
                case TakeHeldScheme search:
                    double likely = rival.Pocket is PocketView pocket ? (pocket.Held.Count > 0 ? 1d : 0d) : SimMath.Min(1d, (double)AroundOthers / RivalsOf(desk).Count);
                    value += (likely * MeanPrice(desk) * HarmOf(desk, rival.Side)) - ((1d - likely) * search.NoneCredits);
                    break;
            }
        }

        return value;
    }

    private double OnItself(IDesk desk, CardRecord card)
    {
        SideSharesView? shares = desk.View.SideOf(desk.Seat)?.Shares;
        double open = shares == null ? 0d : BusinessWorld.ToDouble(shares.Prices.Open);
        double value = 0d;
        foreach (CardEffect effect in card.Effects)
        {
            switch (effect)
            {
                case MoveSharePrice { PerMille: > 1000 } move when shares != null && MostHeldByRival(desk, shares) >= desk.Rules.WorryingShares:
                    value += (1 + (card.Seconds / SimMath.Max(1, desk.Economy.Shares!.WaitSeconds))) * open * (move.PerMille - 1000) / 1000d;
                    break;
                case ChangeSpeed speed:
                    value += desk.EarningsOfAll * GainedMinutes(card, speed);
                    break;
                case HideTrades hidden when desk.Target is SideId target && desk.View.SideOf(target)?.Shares is SideSharesView theirs && desk.Economy.Buyouts is BuyoutRecord buyouts:
                    value += SimMath.Clamp(buyouts.SharesNeeded - HeldBy(theirs, desk.Seat), 0, hidden.Trades) * BusinessWorld.ToDouble(theirs.Prices.Open) * desk.Rules.StrawPerMille / 1000d;
                    break;
                case CloseShareTrade when shares != null && desk.View.Buyouts?.FinalCallOn(desk.Seat) != null && desk.Cash < BusinessWorld.ToDouble(shares.Prices.Held):
                    // It gets the time to find the Credits for a Share.
                    value += WorthOf(desk.View.SideOf(desk.Seat));
                    break;
                case InsureClosings insurance:
                    value += insurance.Credits * SimMath.Max(ShockDirector.ClosesSomething(desk), AroundOthers > 0 ? desk.Rules.GuardPerMille / 1000d : 0d);
                    break;
            }
        }

        return value;
    }

    private static double Delay(IDesk desk, CardRecord card, SideId side, DefinitionId building) =>
        HarmOf(desk, side) * SimMath.Max(EarningsOf(desk, desk.Definitions.GetBuilding(building), null, 1), desk.EarningsOfAll / SimMath.Max(1, desk.View.Buildings.Count)) * card.Seconds / 60d;

    /// <summary>The place for a gate that most of the rivals' Freight passes and least of its own: halfway between a building and its HQ, for a few of them.</summary>
    private (Vector3 Place, double Value)? BestGate(IDesk desk, TollFreight toll)
    {
        if (desk.Seconds - _gateAt < GateSeconds)
        {
            return _gate;
        }

        _gateAt = desk.Seconds;
        _gate = null;
        int tried = 0;
        foreach (SideView rival in RivalsOf(desk))
        {
            BuildingView? hq = null;
            foreach (BuildingView building in desk.View.Buildings)
            {
                hq ??= building.Side == rival.Side && desk.Definitions.GetBuilding(building.Definition).IsHq ? building : null;
            }

            int tries = GatePlaces;
            foreach (BuildingView building in desk.View.Buildings)
            {
                if (hq == null || tries == 0 || building.Side != rival.Side || building.Id == hq.Id || building.IsUnderConstruction == true || !desk.Definitions.GetBuilding(building.Definition).IsAutomaticFactory)
                {
                    continue;
                }

                tries--;
                tried++;
                Vector3 place = (building.Position + hq.Position) * 0.5f;
                (int own, int others) = desk.FreightPassing(place, toll.Width);
                double value = (others - own) * desk.Rules.TollGain;
                if (value > (_gate?.Value ?? 0d))
                {
                    _gate = (place, value);
                }
            }
        }

        return tried == 0 ? null : _gate;
    }

    /// <summary>What the building of a rival is thought to earn a minute.</summary>
    private static double EarningsOf(IDesk desk, BuildingView building) =>
        EarningsOf(desk, desk.Definitions.GetBuilding(building.Definition), building.Detail?.AutomaticFactory?.Recipe, building.Bigger?.IsClosed == false ? desk.Economy.Bigger?.Times ?? 1 : 1);

    private static double EarningsOf(IDesk desk, BuildingRecord record, DefinitionId? known, int times)
    {
        double best = 0d;
        foreach (FactoryRecipeRecord recipe in desk.Definitions.RecipesOf(record.Id))
        {
            if (known is DefinitionId id && recipe.Id != id)
            {
                continue;
            }

            double margin = 0d;
            foreach (GoodAmount output in recipe.Outputs)
            {
                margin += desk.IndexOf(output.Good) is >= 0 and int good ? output.Amount * desk.PriceOf(good) : 0d;
            }

            foreach (GoodAmount input in recipe.Inputs)
            {
                margin -= desk.IndexOf(input.Good) is >= 0 and int good ? input.Amount * desk.PriceOf(good) : 0d;
            }

            best = SimMath.Max(best, margin * 60d / recipe.CycleSeconds);
        }

        return best * times * SimMath.Max(1, record.Places) * desk.Rules.RivalPacePerMille / 1000d;
    }

    /// <summary>How many of the Good a rival's factory is thought to make a minute; 0 for a Station, whose Workers nobody can count.</summary>
    private static double MadeAt(IDesk desk, BuildingView building, int good)
    {
        BuildingRecord record = desk.Definitions.GetBuilding(building.Definition);
        double most = 0d;
        foreach (FactoryRecipeRecord recipe in desk.Definitions.RecipesOf(record.Id))
        {
            most = SimMath.Max(most, recipe.Outputs[desk.GoodAt(good).Id] * 60d / recipe.CycleSeconds);
        }

        return most * SimMath.Max(1, record.Places) * desk.Rules.RivalPacePerMille / 1000d;
    }

    /// <summary>How many minutes of usual work a building gains by <paramref name="speed"/>, its aftermath included.</summary>
    private static double GainedMinutes(CardRecord card, ChangeSpeed speed) => ((card.Seconds * (speed.PerMille - 1000)) + (card.AfterSeconds * (speed.AfterPerMille - 1000))) / 60_000d;

    private static double MeanPrice(IDesk desk)
    {
        double all = 0d;
        foreach (SchemeRecord scheme in desk.Economy.Schemes!.Catalogue)
        {
            all += scheme.Credits;
        }

        return all / desk.Economy.Schemes.Catalogue.Count;
    }

    /// <summary>True while the same card is already there: twice does no more.</summary>
    private static bool IsOn(IDesk desk, CardRecord card, EntityId building, SideId? side)
    {
        foreach (CardView played in desk.View.Cards)
        {
            if (played.Card == card.Id && played.Target.Building == building && played.Target.Side == side)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGuarded(IDesk desk, EntityId building)
    {
        foreach (CardView card in desk.View.Cards)
        {
            if (card.Target.Building == building && desk.CardOf(card.Card).EffectOf<GuardBuilding>() != null)
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasOneTeam(MatchView view, SideId one, SideId other) => view.SideOf(one)?.Team == view.SideOf(other)?.Team;

    private static bool IsRivals(IDesk desk, SideId side) => side != SideId.Neutral && !HasOneTeam(desk.View, side, desk.Seat);

    /// <summary>The most Shares any one rival is known to hold.</summary>
    public static int MostHeldByRival(IDesk desk, SideSharesView shares)
    {
        int most = 0;
        foreach (SideView rival in RivalsOf(desk))
        {
            most = SimMath.Max(most, HeldBy(shares, rival.Side));
        }

        return most;
    }

    private static int HeldBy(SideSharesView shares, SideId side)
    {
        int held = 0;
        foreach (SideId? holder in shares.Holders)
        {
            held += holder == side ? 1 : 0;
        }

        return held;
    }
}
