using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>What a Side gets for Goods on the Market, and sales that move the price later (<see cref="DelaySales"/>). Nothing here is kept in a mode without Patents.</summary>
public sealed partial class Match
{
    private SalesLedger? _sales;

    /// <summary>How many of <paramref name="good"/> in the Stockpile of <paramref name="side"/> it didn't make itself. It sells those first, and they always move the price at once. 0 in a mode without Patents.</summary>
    public int BoughtOf(SideId side, DefinitionId good) => _sales?.BoughtOf(side, good, Goods.Available(side, GoodsContext.SideWide, good)) ?? 0;

    /// <summary>All it didn't make itself, while a card that delays its sales makes that matter.</summary>
    internal GoodAmounts BoughtToShow(SideId side) =>
        _market is Market market && DelayOf(side) > 0 ? [.. market.Goods.Select(good => new GoodAmount(good.Id, BoughtOf(side, good.Id))).Where(bought => bought.Amount > 0)] : [];

    /// <summary>What <paramref name="side"/> gets for selling <paramref name="amount"/> of <paramref name="good"/> now, after the fee and what a rival takes of it.</summary>
    public Credits EarnedBy(SideId side, DefinitionId good, int amount)
    {
        Credits earned = PriceOfSale(side, good, amount, out _);
        return earned - BrandShareOf(side, good, earned, isPaid: false);
    }

    /// <param name="late">How many of them reach the Shelf later.</param>
    private Credits PriceOfSale(SideId side, DefinitionId good, int amount, out int late)
    {
        late = DelayOf(side) > 0 ? SimMath.Max(0, amount - BoughtOf(side, good)) : 0;
        return MarketPrices.EarnedLateBy(Definitions.GetGood(good), _market!.PricedShelfOf(good), amount - late, late, Mode.Economy!.SaleFeePerMille);
    }

    /// <summary>How long what <paramref name="side"/> sells takes to its Shelf, in seconds: the longest of its cards. 0 without one.</summary>
    private int DelayOf(SideId side)
    {
        int longest = 0;
        foreach (DelaySales delay in EffectsFor<DelaySales>(side))
        {
            longest = SimMath.Max(longest, delay.Seconds);
        }

        return longest;
    }

    /// <summary>Notes that <paramref name="amount"/> of <paramref name="good"/> come to <paramref name="side"/>, before they do, and how many of them it <paramref name="made"/> itself.</summary>
    private void NoteArrival(SideId side, DefinitionId good, int amount, bool made) =>
        _sales?.Note(side, good, Goods.Available(side, GoodsContext.SideWide, good), made ? 0 : amount);

    /// <summary>Puts what was sold long enough ago on its Shelf.</summary>
    private void LandLateSales(Market market)
    {
        for (int i = 0; i < _sales?.Late.Count;)
        {
            LateSale sale = _sales.Late[i];
            if (sale.LandsAt > _tick)
            {
                i++;
                continue;
            }

            market.Put(sale.Good, sale.Amount);
            _sales.Late.RemoveAt(i);
        }
    }

    private void WalkLateSales(IStateWalker walker)
    {
        if (_sales is SalesLedger ledger)
        {
            ledger.Walk(walker);
            WalkList<LateSale>(walker, ledger.Late, sale => LateSale.Walk(walker, sale));
        }
    }
}
