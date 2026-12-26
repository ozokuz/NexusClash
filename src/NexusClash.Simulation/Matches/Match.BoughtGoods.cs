using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Goods that Sides bought or got from others, in a mode with cards, and what they bring. "Buying and selling in a circle never earns" has to hold round a price that a card moves too:
/// a piece bought at such a price, or sold while a card makes it dearer, brings no more than it cost and no more than it would without the card (<see cref="BoughtGoods"/>). What a Side made sells at the price everybody sees.
/// </summary>
public sealed partial class Match
{
    private SalesLedger? _sales;

    /// <summary>How many of <paramref name="good"/> in the Stockpile of <paramref name="side"/> it didn't make itself. It uses those last and sells them first. 0 in a mode without cards.</summary>
    public int BoughtOf(SideId side, DefinitionId good) =>
        _sales?.Of(good) is BoughtGoods bought ? SimMath.Min(bought.CountOf(side), Goods.Available(side, GoodsContext.SideWide, good)) : 0;

    /// <summary>What <paramref name="side"/> gets for selling <paramref name="amount"/> of <paramref name="good"/> now, after the fee and what a rival takes of it.</summary>
    public Credits EarnedBy(SideId side, DefinitionId good, int amount)
    {
        Credits earned = PriceOfSale(side, good, amount, out _);
        return earned - BrandShareOf(side, good, earned, isPaid: false);
    }

    /// <summary>What the Goods bring that <paramref name="side"/> has to sell first, where that isn't what the price everybody sees comes to or a card that delays its sales or a medal does nothing for them.</summary>
    internal ValueList<BoughtSale> BoughtSalesOf(SideId side)
    {
        if (_sales == null)
        {
            return [];
        }

        bool isDelayed = DelayOf(side) > 0;
        return [.. _market!.Goods
            .Where(good => BoughtOf(side, good.Id) > 0)
            .Select(good => new BoughtSale(good.Id, BoughtOf(side, good.Id), CappedSalesOf(side, good.Id)))
            .Where(sale => isDelayed || sale.Brings.Count > 0 || MedalPerMilleOf(side, sale.Good) > 1000)];
    }

    /// <param name="late">How many of them reach the Shelf later.</param>
    private Credits PriceOfSale(SideId side, DefinitionId good, int amount, out int late)
    {
        int bought = SimMath.Min(amount, BoughtOf(side, good));
        late = DelayOf(side) > 0 ? amount - bought : 0;
        Credits first = bought > 0 ? new Credits(_sales!.Of(good)!.SalesOf(side, TeamAround(side), PricesOf(good))[bought - 1]) : default;
        Credits made = MarketPrices.EarnedLateBy(Definitions.GetGood(good), _market!.PricedShelfOf(good) + bought, amount - bought - late, late, Mode.Economy!.SaleFeePerMille);
        return first + MedalGood.Raise(made, MedalPerMilleOf(side, good));
    }

    /// <summary>What <paramref name="side"/> gets for a <paramref name="good"/> it made, in thousandths of the price: more than all with a medal for it.</summary>
    private int MedalPerMilleOf(SideId side, DefinitionId good)
    {
        int best = 1000;
        foreach (CardInPlay card in _cards)
        {
            if (card.Named == good && WorksFor(card, side) && CardRecordOf(card.Card).EffectOf<MedalGood>() is MedalGood medal)
            {
                best = SimMath.Max(best, medal.PerMille);
            }
        }

        return best;
    }

    /// <summary>What the first one, two and so on of its bought <paramref name="good"/> bring; empty when that is what the price comes to anyway.</summary>
    private ValueList<Credits> CappedSalesOf(SideId side, DefinitionId good)
    {
        SalePrices prices = PricesOf(good);
        long[] brings = _sales!.Of(good)!.SalesOf(side, TeamAround(side), prices);
        long market = 0;
        for (int i = 0; i < brings.Length; i++)
        {
            market += MarketPrices.EarnedBy(prices.Good, prices.PricedShelf + i, 1, prices.FeePerMille).Hundredths;
            if (brings[i] != market)
            {
                return [.. brings.Select(each => new Credits(each))];
            }
        }

        return [];
    }

    private SalePrices PricesOf(DefinitionId good) =>
        new(Definitions.GetGood(good), _market!.PlainShelfOf(good), _market.PricedShelfOf(good), Mode.Economy!.SaleFeePerMille);

    private SideId[] TeamAround(SideId side) => [.. _sides.Where(other => AreAllies(other, side))];

    /// <summary>Forgets what <paramref name="side"/> used up of <paramref name="good"/> since the last trade. Comes before anything that reads or adds to its bought Goods.</summary>
    /// <param name="building">What it was used for, if that was a building.</param>
    private void NoteUsed(SideId side, DefinitionId good, EntityId building = default)
    {
        if (_sales?.Of(good) is not BoughtGoods bought)
        {
            return;
        }

        // What is at a Map event or on the way there may come back, and must not come back as its own.
        int stock = Goods.Available(side, GoodsContext.SideWide, good);
        bought.UseDownTo(side, bought.CountOf(side) > stock ? stock + AtEventOf(side, good) : stock, building);
    }

    /// <summary>Notes that <paramref name="amount"/> of <paramref name="good"/> that <paramref name="side"/> didn't make come to it, before they do.</summary>
    /// <param name="cost">What they cost it.</param>
    /// <param name="isMarked">Whether a card moved that price.</param>
    private void NoteBought(SideId side, DefinitionId good, int amount, Credits cost, bool isMarked = false)
    {
        NoteUsed(side, good);
        _sales?.Of(good)?.Add(new BoughtLot(side, amount, cost.Hundredths, isMarked));
    }

    /// <summary>Notes that <paramref name="amount"/> of <paramref name="good"/> come back to <paramref name="side"/> from <paramref name="building"/>, before they do. They may have been bought, by it or by whoever built that, and taking them back must not make them its own.</summary>
    private void NoteBroughtBack(SideId side, EntityId building, DefinitionId good, int amount)
    {
        NoteUsed(side, good);
        if (_sales?.Of(good) is BoughtGoods bought)
        {
            int others = bought.TakeBackBuilt(side, building, amount);
            bought.Add(new BoughtLot(side, others, PlainCostOf(good, others).Hundredths, IsMarked: false));
        }
    }

    /// <summary>Takes <paramref name="cost"/> out of the Stockpile of <paramref name="side"/> for a building. <see cref="NoteBuiltIn"/> has to follow at once. False when it isn't there.</summary>
    private bool ChargeForBuilding(SideId side, GoodsContext at, GoodAmounts cost)
    {
        foreach (GoodAmount amount in cost)
        {
            NoteUsed(side, amount.Good);
        }

        return Goods.TryCharge(side, at, cost);
    }

    /// <summary>Notes that <paramref name="cost"/>, which <paramref name="side"/> was just charged, went into <paramref name="building"/>: whoever takes that back gets it.</summary>
    private void NoteBuiltIn(SideId side, EntityId building, GoodAmounts cost)
    {
        foreach (GoodAmount amount in cost)
        {
            NoteUsed(side, amount.Good, building);
        }
    }

    /// <summary>What <paramref name="amount"/> of <paramref name="good"/> would cost now if no card moved the price.</summary>
    private Credits PlainCostOf(DefinitionId good, int amount) => MarketPrices.CostOf(Definitions.GetGood(good), _market!.PlainShelfOf(good), amount);

    /// <summary>Forgets what every Side used up in this tick.</summary>
    private void TickBoughtGoods()
    {
        if (_sales == null)
        {
            return;
        }

        foreach (GoodRecord good in _market!.Goods)
        {
            foreach (SideId side in _sides)
            {
                NoteUsed(side, good.Id);
            }
        }
    }
}
