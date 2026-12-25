using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Cards on a Side that do something with a Good the Side names: one that stands in for other Raw resources, and one that is a brand rivals pay for.</summary>
public sealed partial class Match
{
    private OrderRejection NameGood(SideId side, EntityId id, DefinitionId? named)
    {
        int index = _cards.FindIndex(card => card.Id == id && card.Target.Side == side && card.WorksAt(_tick));
        if (named is not DefinitionId good || index < 0)
        {
            return OrderRejection.NoSuchPatent;
        }

        CardInPlay card = _cards[index];
        CardRecord record = CardRecordOf(card.Card);
        if (record.EffectOf<BrandGood>() != null)
        {
            if (card.Named != null || _market?.Trades(good) != true)
            {
                return card.Named != null ? OrderRejection.AlreadyNamed : OrderRejection.NotOnMarket;
            }

            _cards[index] = card with { Named = good };
            return OrderRejection.None;
        }

        if (record.EffectOf<ReplaceRawGoods>() is not ReplaceRawGoods replace)
        {
            return OrderRejection.NoSuchPatent;
        }

        if (!Definitions.HasGood(good) || !ReplaceRawGoods.IsRaw(good, Definitions))
        {
            return OrderRejection.NotARawResource;
        }

        if (card.Named == good || _tick < card.NextNamingAt)
        {
            return card.Named == good ? OrderRejection.AlreadySet : OrderRejection.NamingWait;
        }

        _cards[index] = card with { Named = good, NextNamingAt = _tick + TicksOf(replace.EverySeconds) };
        return OrderRejection.None;
    }

    /// <summary>
    /// What a batch takes of <paramref name="inputs"/> with what is there: of each Raw resource that <paramref name="building"/> lacks, the missing pieces come from the Good its Side named, as far as there
    /// are more of that than the batch needs anyway. Of several named Goods the one named by the older card goes first. Unchanged when nothing is missing.
    /// </summary>
    private GoodAmounts WithReplacements(BuildingState building, GoodsContext at, GoodAmounts inputs)
    {
        foreach (CardInPlay card in _cards)
        {
            if (card.Named is not DefinitionId named || !WorksFor(card, building.Side) || CardRecordOf(card.Card).EffectOf<ReplaceRawGoods>() == null)
            {
                continue;
            }

            int spare = Goods.Available(building.Side, at, named) - inputs[named];
            foreach (GoodAmount input in inputs)
            {
                int missing = SimMath.Min(spare, input.Amount - Goods.Available(building.Side, at, input.Good));
                if (missing > 0 && input.Good != named && ReplaceRawGoods.IsRaw(input.Good, Definitions))
                {
                    inputs = inputs.Less(input.Good, missing).Plus(named, missing);
                    spare -= missing;
                }
            }
        }

        return inputs;
    }

    /// <summary>
    /// What rivals with a brand get of the <paramref name="earned"/> that <paramref name="seller"/> gets for <paramref name="good"/> on the Market. Several of them add up, but never to more than there is.
    /// Pays them when <paramref name="isPaid"/>.
    /// </summary>
    private Credits BrandShareOf(SideId seller, DefinitionId good, Credits earned, bool isPaid)
    {
        long taken = 0;
        foreach (CardInPlay card in _cards)
        {
            if (card.Named == good && card.Target.Side is SideId owner && card.WorksAt(_tick) && !AreAllies(owner, seller) && CardRecordOf(card.Card).EffectOf<BrandGood>() is BrandGood brand)
            {
                long share = SimMath.Min(earned.Hundredths - taken, earned.Hundredths * brand.PerMille / 1000);
                taken += share;
                if (isPaid)
                {
                    BooksOf(owner)!.Receive(new Credits(share));
                }
            }
        }

        return new Credits(taken);
    }
}
