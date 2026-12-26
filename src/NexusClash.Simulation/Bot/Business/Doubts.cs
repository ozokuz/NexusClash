using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What a Bot makes of prices that somebody or something moved. It goes by a new price at first, whatever is behind it, and only after a while thinks better of it: then it plans with the price from before, holds on to
/// what is too cheap and buys some of it. Of a shock and of its own Schemes it knows at once.
/// </summary>
internal sealed class Doubts
{
    private readonly MarketOutlook _outlook;
    private readonly Stash _stash;
    private readonly Delays<EntityId> _cards;
    private readonly Delays<long> _news;
    private readonly HashSet<EntityId> _seen = [];
    private readonly HashSet<(long Tick, TickerEntryKind Kind)> _heard = [];
    private readonly Dictionary<int, Move> _moves = [];
    private readonly Dictionary<int, double> _movedAt = [];

    public Doubts(MatchRandom random, MarketOutlook outlook, Stash stash)
    {
        _outlook = outlook;
        _stash = stash;
        _cards = new Delays<EntityId>(random);
        _news = new Delays<long>(random);
    }

    /// <summary>A price that isn't what it was: from when the Bot doubts it, and when it is over.</summary>
    private readonly record struct Move(double DoubtAt, double Until, bool IsDear, bool IsDoubted);

    /// <summary>When the Good at <paramref name="good"/> last had its price moved as far as the Bot noticed; long ago when it never had.</summary>
    public double MovedAt(int good) => _movedAt.GetValueOrDefault(good, double.NegativeInfinity);

    public bool IsMoved(int good) => _moves.ContainsKey(good);

    public void Tick(IDesk desk)
    {
        double now = desk.Seconds;
        foreach (CardView card in desk.View.Cards)
        {
            if (card.IsWorking && card.Target.Good is DefinitionId id && desk.IndexOf(id) is >= 0 and int good && desk.CardOf(card.Card) is { } record && record.EffectOf<MovePrice>() is MovePrice move && _seen.Add(card.Id))
            {
                bool isNature = desk.Economy.Schemes?.Find(card.Card) == null;
                double doubtAt = isNature ? now : _cards.DueAt(card.Id, now, desk.Rules.DoubtLeastSeconds, desk.Rules.DoubtMostSeconds);
                Notice(good, move, doubtAt, now + (card.SecondsLeft ?? 0f) + record.AfterSeconds, now);
            }
        }

        foreach (TickerEntry entry in desk.View.Market?.Ticker ?? [])
        {
            if (_heard.Add((entry.Tick, entry.Kind)) && IsDoubtful(desk.View, entry) && desk.IndexOf(((TraderAnnounced)entry).Good) is >= 0 and int good && Lie(desk) is CardRecord lie && lie.EffectOf<MovePrice>() is MovePrice move)
            {
                Notice(good, move, _news.DueAt(entry.Tick, now, desk.Rules.DoubtLeastSeconds, desk.Rules.DoubtMostSeconds), now + lie.Seconds + lie.AfterSeconds, now);
            }
        }

        for (int good = 0; good < desk.GoodCount; good++)
        {
            if (!_moves.TryGetValue(good, out Move move))
            {
                _outlook.Remember(good);
            }
            else if (now >= move.Until)
            {
                _moves.Remove(good);
                _outlook.Trust(good);
            }
            else if (!move.IsDoubted && now >= move.DoubtAt)
            {
                _moves[good] = move with { IsDoubted = true };
                _outlook.Doubt(good, isTooCheap: !move.IsDear);
                if (!move.IsDear)
                {
                    _stash.Buy(desk, good, from: now, until: move.Until + desk.Rules.DoubtMostSeconds);
                }
            }
        }
    }

    /// <summary>Has it know from now on that the price of the Good at <paramref name="good"/> is one it moved itself.</summary>
    public void Know(int good, MovePrice move, double now, double until)
    {
        _moves.Remove(good);
        Notice(good, move, now, until, now);
    }

    /// <summary>True for news of a ship with Goods that nobody sees coming: everybody sees a true one.</summary>
    public static bool IsDoubtful(MatchView view, TickerEntry entry) =>
        entry is TraderAnnounced { Wants: false } ship && !(view.Market?.Trader is { Wants: false } trader && trader.Good == ship.Good);

    private void Notice(int good, MovePrice move, double doubtAt, double until, double now)
    {
        _movedAt[good] = now;
        _moves.TryAdd(good, new Move(doubtAt, until, move.PerMille > 1000, IsDoubted: false));
    }

    /// <summary>The Scheme that spreads such news; null when none does.</summary>
    private static CardRecord? Lie(IDesk desk)
    {
        foreach (SchemeRecord scheme in desk.Economy.Schemes?.Catalogue ?? [])
        {
            if (scheme.Card.EffectOf<SpreadFalseNews>() is { Kind: FalseNewsKind.ShipComing })
            {
                return scheme.Card;
            }
        }

        return null;
    }
}
