using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What cards do to the Market and to what Sides know of each other. A price a card moved is the real one, for everybody and every line. What isn't true is only told: how much is on a Shelf
/// (<see cref="MovePrice"/> keeps the rest from sale), what the ticker says (<see cref="SpreadFalseNews"/>) and who traded (<see cref="HideTrades"/>). The Observer draws the line between the two.
/// </summary>
public sealed partial class Match
{
    /// <summary>For each Side, the first tick in which its Stockpile is private again after it opened its books.</summary>
    private readonly long[] _openBooksUntil = new long[SideIds.All.Count];

    /// <summary>What a Share of <paramref name="side"/> costs now, in thousandths of what its Worth makes it. Several cards are multiplied.</summary>
    internal int SharePricePerMilleOf(SideId side)
    {
        int perMille = 1000;
        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Side == side && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<MoveSharePrice>() is MoveSharePrice moved)
            {
                perMille = perMille * moved.PerMille / 1000;
            }
        }

        return perMille;
    }

    /// <summary>True while a card that a Side the Seat of <paramref name="seat"/> gives Orders for played opens the books of <paramref name="other"/> to it. Those of a Branch are its owner's.</summary>
    internal bool ReadsBooksOf(SideId seat, SideId other) =>
        CardOn<ReadBooks>(OwnerOf(other)) != null
        && _schemeHits.Exists(hit => hit.Victim == OwnerOf(other) && Control.MayOrder(seat, hit.Sender) && _cards.Exists(card => card.Id == hit.Id && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<ReadBooks>() != null));

    /// <summary>True while everybody may read the Stockpile of <paramref name="side"/>.</summary>
    internal bool HasOpenBooks(SideId side) => _tick < _openBooksUntil[(int)OwnerOf(side)];

    /// <summary>Has the price of the Good of card number <paramref name="index"/> go by as many pieces as make it <paramref name="perMille"/> thousandths of what it would be without the card.</summary>
    private void MovePriceBy(int index, int perMille)
    {
        const long PerMille = 1000;
        _cards[index] = _cards[index] with { Imagined = 0 };
        MoveShelves();

        // The price goes with the root of the Shelf.
        int priced = _market!.PricedShelfOf(_cards[index].Target.Good!.Value);
        long square = (long)perMille * perMille;
        int wanted = (int)SimMath.Max(1L, ((SimMath.Max(1, priced) * PerMille * PerMille) + (square / 2)) / square);
        _cards[index] = _cards[index] with { Imagined = perMille > PerMille ? SimMath.Min(0, wanted - priced) : perMille < PerMille ? SimMath.Max(0, wanted - priced) : 0 };
        MoveShelves();
    }

    private bool FreezesPrice(CardInPlay card) => CardRecordOf(card.Card).EffectOf<FreezePrice>() != null;

    /// <summary>Tells the Market what the cards in play add up to. It follows from them alone, so a Keyframe needs only the cards. A mode can have cards and no Market.</summary>
    private void MoveShelves()
    {
        foreach (GoodRecord good in _market?.Goods ?? [])
        {
            _market!.Imagine(good.Id, _cards.Sum(card => card.Target.Good == good.Id && !FreezesPrice(card) ? card.Imagined : 0));
            _market.Hold(good.Id, _cards.Find(card => card.Target.Good == good.Id && FreezesPrice(card))?.Imagined);
        }
    }

    /// <summary>Writes the false news of <paramref name="card"/> on the ticker. A ship brings as much as a true one would.</summary>
    private void Spread(FalseNewsKind kind, CardInPlay card)
    {
        TickerEntry shown;
        if (kind == FalseNewsKind.ShipComing)
        {
            GoodRecord good = Definitions.GetGood(card.Target.Good!.Value);
            int amount = TraderRules is TradersRecord rules ? DrawAmount(good, rules.LeastWorth, rules.MostWorth) : good.NormalShelf;
            shown = new TraderAnnounced(card.StartsAt, good.Id, amount, Wants: false);
        }
        else
        {
            shown = new SideInTrouble(card.StartsAt, card.Target.Side!.Value);
        }

        _ticker!.Add(new FalseNews(card.StartsAt, null, shown));
    }

    /// <summary>True when the next trade of <paramref name="side"/> that everybody hears of is a gentleman's.</summary>
    private bool HidesTrades(SideId side) => CardOn<HideTrades>(side) != null;

    /// <summary>Puts a <paramref name="trade"/> by hand on the ticker, under a gentleman's name when its Side has one do it.</summary>
    private void ReportByHand(TickerEntry trade)
    {
        SideId side = trade.Side!.Value;
        bool isDisguised = HidesTrades(side);
        _ticker!.Add(trade with { IsDisguised = isDisguised });
        if (isDisguised)
        {
            CountHiddenTrade(side);
        }
    }

    /// <summary>Counts a trade <paramref name="side"/> had a gentleman do. He leaves a Tell each time, and after the last one is seen no more.</summary>
    private void CountHiddenTrade(SideId side)
    {
        CardInPlay card = CardOn<HideTrades>(side)!;
        int hit = _schemeHits.FindIndex(hit => hit.Id == card.Id);
        if (hit >= 0)
        {
            _schemeHits[hit] = _schemeHits[hit] with { TellUntil = _tick + TicksOf(CardRecordOf(card.Card).EffectOf<HideTrades>()!.TellSeconds) };
        }

        if (card.UsesLeft <= 1)
        {
            EndCard(card.Id);
        }
        else
        {
            _cards[_cards.IndexOf(card)] = card with { UsesLeft = card.UsesLeft - 1 };
        }
    }

    /// <summary>Everybody sees again which Shares <paramref name="side"/> holds.</summary>
    private void ShowSharesOf(SideId side)
    {
        foreach (SideShares shares in _shares)
        {
            shares.Show(side);
        }
    }

    /// <summary>What cards have started that can't be told from them.</summary>
    private void WalkCardEffects(IStateWalker walker)
    {
        for (int i = 0; i < _openBooksUntil.Length; i++)
        {
            walker.Walk(ref _openBooksUntil[i]);
        }

        foreach (SideShares shares in _shares)
        {
            shares.WalkCardEffects(walker);
        }
    }
}
