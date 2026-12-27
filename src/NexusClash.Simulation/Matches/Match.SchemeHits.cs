using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Schemes once they leave a pocket: what they may be played on, the guard that catches them, the Tell each leaves, and how long its target is left alone. What a Scheme does
/// is up to its card (Match.Cards.cs). A sender is a secret of the match until its victim looks into the Tell or a guard catches it.
/// </summary>
public sealed partial class Match
{
    private readonly List<SchemeHit> _schemeHits = new();

    /// <summary>Whom Schemes hit lately and who sent them, in the order they were played. Secret.</summary>
    internal IReadOnlyList<SchemeHit> SchemeHits => _schemeHits;

    /// <summary>
    /// True while <paramref name="hit"/> has a Tell to look into: not exposed yet, in time, its building still there, and victim and sender not on one Team by now, as they are once one bought the other.
    /// </summary>
    internal bool HasTell(SchemeHit hit) =>
        !hit.IsExposed && _tick < hit.TellUntil && !(hit.Victim is SideId victim && AreAllies(hit.Sender, victim)) && IsThere(hit.Target);

    /// <summary>Whether <paramref name="side"/> may look into the Tell of <paramref name="hit"/>: it is the victim's, or for one that hit nobody more than others that of any rival of the sender.</summary>
    internal bool MayLookInto(SideId side, SchemeHit hit) =>
        HasTell(hit) && (hit.Victim is SideId victim ? OwnerOf(victim) == OwnerOf(side) : !AreAllies(side, hit.Sender) && !IsOutOfPlay(side));

    /// <summary>Where the Tell of Scheme <paramref name="card"/> is; null for a card that is no Scheme.</summary>
    internal TellPlace? SchemePlaceOf(DefinitionId card) => SchemeRules?.Find(card)?.Tell;

    internal TellPlace TellPlaceOf(SchemeHit hit) => SchemeRules!.Find(hit.Scheme)!.Tell;

    /// <summary>The building at which the Tell of <paramref name="hit"/> is found; none for one at the Exchange or in the news.</summary>
    internal EntityId TellBuildingOf(SchemeHit hit) => TellPlaceOf(hit) != TellPlace.Hq ? hit.Target.Building
        : _buildings.Find(building => building.Side == hit.Victim && building.IsAlive && IsHq(building))?.Id ?? EntityId.None;

    /// <summary>True when the Team of <paramref name="side"/> has a Unit or a building within <paramref name="metres"/> of <paramref name="building"/>.</summary>
    internal bool HasSomebodyNear(SideId side, BuildingState building, float metres) =>
        _units.Exists(unit => unit.IsAlive && AreAllies(unit.Side, side) && DistanceToEdge(building, unit.Position) <= metres)
        || _buildings.Exists(other => other.IsAlive && other.Side != SideId.Neutral && AreAllies(other.Side, side) && DistanceToEdge(building, other.Position) <= metres);

    private bool IsStanding(EntityId building) => _buildingsById.TryGetValue(building, out BuildingState? found) && found.IsAlive;

    private OrderRejection PlayScheme(BackMarket market, SchemesRecord rules, SideId side, MatchOrder order)
    {
        List<HeldScheme> pocket = market.PocketOf(side);
        int index = pocket.FindIndex(held => held.Scheme == order.Definition);
        if (index < 0)
        {
            return OrderRejection.SchemeNotHeld;
        }

        HeldScheme held = pocket[index];
        CardRecord card = rules.Find(held.Scheme)!.Card;
        OrderRejection rejection = FindTarget(side, rules, card, order, out CardTarget target, out SideId? victim, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        // What a Side does for itself can't be done twice at once: it would pay, or save it a price, twice.
        if (card.Target is CardTargetKind.OwnBuilding or CardTargetKind.OwnSide && _cards.Exists(played => played.Card == card.Id && played.Target == target))
        {
            return OrderRejection.AlreadySet;
        }

        if (card.Target == CardTargetKind.OwnBuilding)
        {
            PutInPlay(card, target);
        }
        else if ((rejection = CheckRest(rules, card, victim, target)) != OrderRejection.None)
        {
            return rejection;
        }
        else if (building != null && GuardOf(building) is CardInPlay guard)
        {
            EndCard(guard.Id);
            Expose(new SchemeHit(guard.Id, card.Id, side, building.Side, target, held.Paid, _tick, _tick), building.Side, wasCaught: true);
        }
        else
        {
            // The Tell is there from the notice for as long as the card would work, even if that is ended sooner. A gentleman leaves his only once he has traded.
            CardInPlay played = PutInPlay(card, target);
            _schemeHits.Add(new SchemeHit(played.Id, card.Id, side, victim, target, held.Paid, played.StartsAt,
                card.EffectOf<HideTrades>() != null || rules.Find(card.Id)!.Tell == TellPlace.None ? _tick : played.EndsAt));
            NameSchemer(_schemeHits[^1]);
            NoteHarm(side, victim ?? SideId.Neutral, good: null, (int)held.Paid.Hundredths);
        }

        pocket.RemoveAt(index);
        BooksOf(side)!.ShowSoon(held.Paid, last: pocket.Count == 0);
        return OrderRejection.None;
    }

    /// <summary>What <paramref name="order"/> has <paramref name="side"/> play <paramref name="card"/> on, and whom that hits, null for nobody more than others; or why it can't, however lately that was hit.</summary>
    private OrderRejection FindTarget(SideId side, SchemesRecord rules, CardRecord card, MatchOrder order, out CardTarget target, out SideId? victim, out BuildingState? building)
    {
        building = null;
        victim = null;
        target = default;
        switch (card.Target)
        {
            case CardTargetKind.Good:
                if (order.Value < 0 || order.Value >= _market!.Goods.Count)
                {
                    return OrderRejection.NotOnMarket;
                }

                target = new CardTarget(Good: _market.Goods[order.Value].Id);
                return OrderRejection.None;
            case CardTargetKind.RivalPlace:
                return FindRivalPlace(side, order.Target, out target, out victim, out building);
            case CardTargetKind.Ground:
                return FindGround(side, rules, card, order.Point, out target);
            case CardTargetKind.RivalSide or CardTargetKind.OwnSide or CardTargetKind.AnySide:
                var named = (SideId)order.Value;
                if (!_sides.Contains(named) || IsBranch(named) || IsOutOfPlay(named) || (card.Target == CardTargetKind.OwnSide && named != side))
                {
                    return OrderRejection.InvalidTarget;
                }

                if (card.Target == CardTargetKind.RivalSide && AreAllies(named, side))
                {
                    return OrderRejection.FriendlyTarget;
                }

                target = new CardTarget(Side: named);
                victim = card.Target == CardTargetKind.OwnSide ? null : named;
                return card.EffectOf<MoveSharePrice>() != null && SharesOf(named) == null ? OrderRejection.NothingToAffect : OrderRejection.None;
            default:
                OrderRejection rejection = CheckTarget(side, card, order.Target, out building);
                target = new CardTarget(order.Target);
                victim = building?.Side;
                return rejection;
        }
    }

    /// <summary>Whether <paramref name="side"/> may play <paramref name="card"/> on building <paramref name="id"/>, however lately that was hit.</summary>
    private OrderRejection CheckTarget(SideId side, CardRecord card, EntityId id, out BuildingState? building)
    {
        building = null;
        if (!Fog.HasDiscovered(side, id) || !_buildingsById.TryGetValue(id, out BuildingState? found) || !found.IsAlive || found.Side == SideId.Neutral)
        {
            return OrderRejection.InvalidTarget;
        }

        building = found;
        if (card.Target == CardTargetKind.OwnBuilding ? OwnerOf(found.Side) != side : AreAllies(found.Side, side))
        {
            return card.Target == CardTargetKind.OwnBuilding ? OrderRejection.NotOwned : OrderRejection.FriendlyTarget;
        }

        if (!found.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (card.Effects.Any(effect => effect.NeedsWork) && found.AutomaticFactory == null && found.ProductionBuilding == null)
        {
            return OrderRejection.NothingToAffect;
        }

        if (card.EffectOf<StopWork>() != null && RunsByItself(found))
        {
            return OrderRejection.RunsByItself;
        }

        return OrderRejection.None;
    }

    /// <summary>Whether <paramref name="target"/> and <paramref name="victim"/> have been left alone for long enough. A Side and its Branches count as one.</summary>
    private OrderRejection CheckRest(SchemesRecord rules, CardRecord card, SideId? victim, CardTarget target)
    {
        foreach (SchemeHit hit in _schemeHits)
        {
            if (((!target.Building.IsNone && hit.Target.Building == target.Building) || (!target.Stake.IsNone && hit.Target.Stake == target.Stake)) && _tick < hit.StartsAt + TicksOf(rules.BuildingRestSeconds))
            {
                return OrderRejection.BuildingHitLately;
            }

            if (target.Good != null && hit.Target.Good == target.Good && _tick < hit.StartsAt + TicksOf(rules.BuildingRestSeconds))
            {
                return OrderRejection.GoodHitLately;
            }

            if (hit.Scheme == card.Id && hit.Victim is SideId before && victim is SideId now && OwnerOf(before) == OwnerOf(now) && _tick < hit.StartsAt + TicksOf(rules.SameSchemeRestSeconds))
            {
                return OrderRejection.SideHitLately;
            }
        }

        return OrderRejection.None;
    }

    /// <summary>The guard that catches a Scheme on <paramref name="building"/>: its own, or that of a building of its Team it touches.</summary>
    private CardInPlay? GuardOf(BuildingState building)
    {
        CardInPlay? guard = CardOn<GuardBuilding>(building);
        for (int i = 0; guard == null && i < _buildings.Count; i++)
        {
            BuildingState other = _buildings[i];
            guard = other.IsAlive && other.Side != SideId.Neutral && AreAllies(other.Side, building.Side) && Touch(building, other) ? CardOn<GuardBuilding>(other) : null;
        }

        return guard;
    }

    private OrderRejection ExposeScheme(SideId side, EntityId tell)
    {
        // One answer for all, so that trying numbers tells nobody anything.
        int index = _schemeHits.FindIndex(hit => hit.Id == tell && TellPlaceOf(hit) != TellPlace.News && MayLookInto(side, hit));
        return ExposeHit(side, index) ? OrderRejection.None : OrderRejection.TellGone;
    }

    /// <summary>Whether <paramref name="hit"/> made up the news of tick <paramref name="tick"/> about <paramref name="subject"/>. Two Sides may spread news in one tick, but nobody can play a Scheme on what was just hit.</summary>
    internal bool IsBehind(SchemeHit hit, long tick, CardTarget subject) => hit.StartsAt == tick && hit.Target == subject && TellPlaceOf(hit) == TellPlace.News;

    /// <summary>Looks for a Scheme behind the news of tick <paramref name="tick"/> about <paramref name="subject"/>. True news gets the same answer as false news about somebody else.</summary>
    private OrderRejection LookIntoNews(SideId side, long tick, CardTarget subject)
    {
        int index = _schemeHits.FindIndex(hit => IsBehind(hit, tick, subject) && MayLookInto(side, hit));
        return ExposeHit(side, index) ? OrderRejection.None : OrderRejection.NewsHolds;
    }

    private bool ExposeHit(SideId finder, int index)
    {
        if (index < 0)
        {
            return false;
        }

        _schemeHits[index] = _schemeHits[index] with { IsExposed = true };
        Expose(_schemeHits[index], _schemeHits[index].Victim ?? finder, wasCaught: false);
        return true;
    }

    /// <summary>
    /// Tells everybody who sent <paramref name="hit"/> and has the sender pay <paramref name="victim"/>, or whoever found it out, what the Scheme had cost, whether or not it has the Credits, as with any
    /// other penalty. A sender that was bought is still the one named, and its owner pays; one that is out of the match pays nothing.
    /// </summary>
    private void Expose(SchemeHit hit, SideId victim, bool wasCaught)
    {
        Credits paid = IsOutOfPlay(hit.Sender) ? default : hit.Paid;
        BooksOf(hit.Sender)!.Owe(paid);
        BooksOf(victim)!.Receive(paid);
        _ticker!.Add(new SenderExposed(_tick, hit.Sender, victim, hit.Scheme, wasCaught));
        _tickEvents.Add(new SchemeExposed(_tick, victim, System.Numerics.Vector3.Zero, hit.Sender, hit.Scheme, paid, wasCaught));
    }

    /// <summary>Lets everybody read the Stockpile of <paramref name="side"/> for a while, which ends the first card on it that this can end. Its Tell stays.</summary>
    private OrderRejection OpenBooks(SchemesRecord rules, SideId side)
    {
        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Side == side && card.WorksAt(_tick) && rules.Find(card.Card) is { OpenBooksSeconds: > 0 } scheme)
            {
                EndCard(card.Id);
                _openBooksUntil[(int)side] = _tick + TicksOf(scheme.OpenBooksSeconds);
                _ticker!.Add(new BooksOpened(_tick, side));
                return OrderRejection.None;
            }
        }

        return OrderRejection.NothingToAffect;
    }

    private OrderRejection BuyOffScheme(SchemesRecord rules, SideId side, EntityId id)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, id, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Building == building.Id && card.WorksAt(_tick) && rules.Find(card.Card) is { BuyOffCredits: > 0 } scheme)
            {
                rejection = Pay(side, Credits.Of(scheme.BuyOffCredits));
                if (rejection == OrderRejection.None)
                {
                    EndCard(card.Id);
                }

                return rejection;
            }
        }

        return OrderRejection.NothingToAffect;
    }

    /// <summary>
    /// Gives the Schemes that bought <paramref name="side"/> holds to <paramref name="buyer"/>, as far as that has room for them; the rest are lost. Those already played stay as they are:
    /// a Tell belongs to whoever owns the victim now, and whoever owns the sender now pays for it.
    /// </summary>
    private void PassSchemes(SideId side, SideId buyer)
    {
        if (_backMarket is BackMarket market)
        {
            List<HeldScheme> pocket = market.PocketOf(side);
            List<HeldScheme> buyers = market.PocketOf(buyer);
            int kept = SimMath.Clamp(SchemeRules!.MostHeld - buyers.Count, 0, pocket.Count);
            buyers.AddRange(pocket.GetRange(0, kept));
            foreach (HeldScheme lost in pocket.GetRange(kept, pocket.Count - kept))
            {
                BooksOf(buyer)!.ShowSoon(lost.Paid, last: false);
            }

            pocket.Clear();
        }
    }

    /// <summary>The new owner of <paramref name="building"/> is the victim of what hit it: it bears that, and so the Tell and what it brings are its own.</summary>
    private void PassHits(EntityId building, SideId owner)
    {
        for (int i = 0; i < _schemeHits.Count; i++)
        {
            _schemeHits[i] = _schemeHits[i].Target.Building == building ? _schemeHits[i] with { Victim = owner } : _schemeHits[i];
        }
    }

    /// <summary>What a Side that is out of the match held is lost.</summary>
    private void EmptyPocketsOfTheGone(BackMarket market)
    {
        foreach (SideId side in _sides)
        {
            if (IsOutOfPlay(side))
            {
                market.PocketOf(side).Clear();
            }
        }
    }

    private void ForgetOldHits(SchemesRecord rules) => _schemeHits.RemoveAll(hit =>
        _tick >= hit.TellUntil && !_cards.Exists(card => card.Id == hit.Id) && _tick >= hit.StartsAt + TicksOf(SimMath.Max(rules.BuildingRestSeconds, rules.SameSchemeRestSeconds)));
}
