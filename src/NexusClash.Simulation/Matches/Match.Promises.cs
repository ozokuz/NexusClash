using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Offers;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Promises (<see cref="PromiseGoods"/>): deals over Goods for which one Side is paid in part before it has them, and which it has to bring before the next Storm breaks. What it was
/// paid stays with it whatever becomes of them. What it loses is its word: nobody signs with a Side that has broken more deals with it than it kept.
/// </summary>
public sealed partial class Match
{
    /// <summary>How much of <paramref name="pay"/> <paramref name="side"/> gets at once for what it promises; always some, and never all.</summary>
    internal int AdvanceOf(SideId side, GoodAmount pay) =>
        SimMath.Clamp(((pay.Amount * AdvancePercentOf(side)) + 99) / 100, 1, SimMath.Max(1, pay.Amount - 1));

    /// <summary>What part that is in percent; 0 for a Side that can't promise anything.</summary>
    internal int AdvancePercentOf(SideId side) => LearnedEffect<PromiseGoods>(side)?.AdvancePercent ?? 0;

    /// <summary>True when <paramref name="side"/> pays nothing to <paramref name="other"/> before it has its Goods.</summary>
    internal bool Distrusts(SideId side, SideId other) => _offers?.Of(side, other) is SideTies ties && ties.Broken > ties.Kept;

    /// <summary>The first part of the pay changes hands as soon as it is there, and is its owner's from then on.</summary>
    private void PayAdvance(OfferBook book, DealState deal)
    {
        LocalStores stores = _stores!;
        if (deal.PromisedBy == deal.Driver && deal.Fetches is GoodAmount part)
        {
            if (FreeOnCounter(book, deal.Place, part.Good) < part.Amount)
            {
                return;
            }

            stores.HandOver(deal.Place, StoreRole.Counter, StoreRole.Guests, part.Good, part.Amount);
            deal.Bought += part.Amount;
        }
        else if (deal.Brought + deal.Forgiven < deal.Brings.Amount)
        {
            return;
        }
        else
        {
            stores.HandOver(deal.Place, StoreRole.Guests, StoreRole.OutTray, deal.Brings.Good, deal.Brought);
            (deal.Brought, deal.Forgiven) = (0, 0);
        }

        deal.PayRest();
        Progress(book, deal);
    }

    /// <summary>
    /// Who is to blame that the Storm broke before the promise in <paramref name="deal"/> was kept: whoever pays while the first part was never there, or while the Goods wait for its Carts or for the rest of
    /// its pay; else whoever promised them.
    /// </summary>
    private SideId LateIn(OfferBook book, DealState deal)
    {
        SideId promised = deal.PromisedBy!.Value;
        GoodAmount onCounter = deal.Fetches!.Value;
        bool isSetOut = deal.IsSetOut || FreeOnCounter(book, deal.Place, onCounter.Good) >= onCounter.Amount;
        bool waitsForPayer = promised == deal.Host ? isSetOut : !isSetOut && Goods.Available(promised, GoodsContext.SideWide, deal.Brings.Good) >= deal.Brings.Amount;
        return deal.Rest > 0 || waitsForPayer ? deal.OtherThan(promised) : promised;
    }

    /// <summary>The Good that is promised at Market Post <paramref name="building"/> now; null without one.</summary>
    internal (DefinitionId Good, SideId By)? PromisedAt(EntityId building)
    {
        foreach (DealState deal in _offers?.Deals ?? [])
        {
            if (deal is { End: null, PromisedBy: SideId by, TakesMore: true } && deal.Place == building)
            {
                return (by == deal.Driver ? deal.Brings.Good : deal.Fetches!.Value.Good, by);
            }
        }

        return null;
    }

    /// <summary><paramref name="side"/> gave <paramref name="good"/> to another for something. Whatever they are on, <b>Papers</b> count as one Good.</summary>
    private void NoteTraded(SideId side, DefinitionId good)
    {
        if (WantsDeed(side, DeedKind.TradeGood))
        {
            bool isPaper = Definitions.GetGood(good).IsPaper;
            int number = 0;
            while (Definitions.Goods[number].Id != good && !(isPaper && Definitions.Goods[number].IsPaper))
            {
                number++;
            }

            NoteDeed(side, DeedKind.TradeGood, what: number + 1, good: good);
        }
    }
}
