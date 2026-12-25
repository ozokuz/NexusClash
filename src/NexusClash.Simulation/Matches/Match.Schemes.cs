using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Back Market of a mode that has one (<see cref="SchemesRecord"/>): the stall, what each Side holds, and what a Scheme costs it. What lies on the stall is drawn from
/// <see cref="EventRandom"/> when it is put there and never before. A mode without one holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private BackMarket? _backMarket;

    private SchemesRecord? SchemeRules => Mode.Economy?.Schemes;

    /// <summary>The stall and what every Side holds; null in a mode without Schemes.</summary>
    public BackMarket? BackMarket => _backMarket;

    /// <summary>
    /// What <paramref name="side"/> pays for a Scheme now, in thousandths of its price: more when it is worth the most of all, less when it is worth the least.
    /// While two are even at an end, neither is at it.
    /// </summary>
    public int SchemePricePerMilleOf(SideId side)
    {
        const int Usual = 1000;
        if (SchemeRules is not SchemesRecord rules || WorthOf(side) is not WorthBreakdown worth)
        {
            return Usual;
        }

        Credits[] others = [.. _sides.Where(other => other != side && !IsOutOfPlay(other)).Select(other => WorthOf(other)?.Worth).OfType<Credits>()];
        return others.Length == 0 ? Usual
            : others.All(other => other < worth.Worth) ? rules.RichestPerMille
            : others.All(other => other > worth.Worth) ? rules.PoorestPerMille
            : Usual;
    }

    private void OpenBackMarket()
    {
        // It opens with the first tick, so that the HQs still have the first ids.
        _backMarket = SchemeRules is SchemesRecord rules ? new BackMarket(rules.Offers) : null;
    }

    private OrderOutcome SubmitSchemeOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = _backMarket is not BackMarket market || SchemeRules is not SchemesRecord rules ? OrderRejection.InvalidOrder
            : order.Kind switch
            {
                MatchOrderKind.BuyScheme => BuyScheme(market, rules, issuer, order.Target),
                MatchOrderKind.PlayScheme => PlayScheme(market, rules, issuer, order),
                MatchOrderKind.ExposeScheme => ExposeScheme(issuer, order.Target),
                MatchOrderKind.BuyOffScheme => BuyOffScheme(rules, issuer, order.Target),
                MatchOrderKind.LookIntoNews => LookIntoNews(issuer, order.Value),
                MatchOrderKind.OpenBooks => OpenBooks(rules, issuer),
                _ => OrderRejection.InvalidOrder,
            };
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection BuyScheme(BackMarket market, SchemesRecord rules, SideId side, EntityId offer)
    {
        for (int i = 0; i < market.Slots.Count; i++)
        {
            if (offer.IsNone || market.Slots[i].Offer != offer || market.Slots[i].Scheme is not DefinitionId id)
            {
                continue;
            }

            if (market.PocketOf(side).Count >= rules.MostHeld)
            {
                return OrderRejection.PocketFull;
            }

            Credits price = SchemePriceOf(side, rules.Find(id)!);
            OrderRejection rejection = Pay(side, price);
            if (rejection != OrderRejection.None)
            {
                return rejection;
            }

            BooksOf(side)!.HoldBack(price);
            market.PocketOf(side).Add(new HeldScheme(id, price));
            market.SetSlot(i, new StallSlot(EntityId.None, null, _tick + ((long)rules.RefillSeconds * TickRate.TicksPerSecond)));
            _ticker!.Add(new SchemeSold(_tick, id));
            return OrderRejection.None;
        }

        return OrderRejection.SchemeGone;
    }

    private Credits SchemePriceOf(SideId side, SchemeRecord scheme) => new(Credits.Of(scheme.Credits).Hundredths * SchemePricePerMilleOf(side) / 1000);

    private void TickBackMarket()
    {
        if (_backMarket is BackMarket market)
        {
            FillStall(market, SchemeRules!);
            EmptyPocketsOfTheGone(market);
            ForgetOldHits(SchemeRules!);
            TickCards();
        }
    }

    /// <summary>Puts a Scheme on every place that has been empty for long enough, one the stall hasn't got while there is any.</summary>
    private void FillStall(BackMarket market, SchemesRecord rules)
    {
        for (int i = 0; i < market.Slots.Count; i++)
        {
            StallSlot slot = market.Slots[i];
            if (slot.Scheme != null || slot.FillsAt > _tick)
            {
                continue;
            }

            SchemeRecord[] fresh = [.. rules.Catalogue.Where(scheme => market.Slots.All(other => other.Scheme != scheme.Id))];
            SchemeRecord drawn = fresh.Length > 0 ? EventRandom.Pick(fresh) : EventRandom.Pick([.. rules.Catalogue]);
            market.SetSlot(i, new StallSlot(AllocateId(), drawn.Id, 0));
        }
    }

    /// <summary>The Back Market, the cards in play and whom Schemes hit lately. Nothing at all in a mode without one.</summary>
    private void WalkSchemes(IStateWalker walker)
    {
        if (_backMarket is BackMarket market)
        {
            market.Walk(walker);
            WalkList<CardInPlay>(walker, _cards, card => CardInPlay.Walk(walker, card));
            WalkList<SchemeHit>(walker, _schemeHits, hit => SchemeHit.Walk(walker, hit));
            foreach (SideBooks books in _books)
            {
                books.WalkHeldBack(walker);
            }

            WalkCardEffects(walker);
        }
    }

    /// <summary>Puts <paramref name="scheme"/> in the pocket of <paramref name="side"/> as if it had paid the price in the middle, to stage a match.</summary>
    public void GiveScheme(SideId side, DefinitionId scheme)
    {
        SchemeRecord given = SchemeRules?.Find(scheme) ?? throw new System.ArgumentException($"The Back Market never has \"{scheme}\".");
        _backMarket!.PocketOf(side).Add(new HeldScheme(scheme, Credits.Of(given.Credits)));
    }
}
