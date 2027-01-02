using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The cards in play, whatever they came from: a Scheme, a Patent, a shock. Whoever plays one calls <see cref="PutInPlay"/> and, for one that doesn't run out,
/// <see cref="EndCard"/>. A rule that a card can change asks for the effect where it applies (<see cref="CardOn{T}"/> for a building, Match.SideCards.cs for a Side), so it knows nothing of where the card came from.
/// Who played it is not kept here, as that may be a secret.
/// </summary>
public sealed partial class Match
{
    private readonly List<CardInPlay> _cards = new();

    /// <summary>True in a match that has any kind of card. What a card can start is only kept and walked then, so that the hashes of other modes don't know of it.</summary>
    private bool HasCards => SchemeRules != null || PatentRules != null || HasShocks || EventRules is { Open: null };

    /// <summary>The cards that work or are about to, in the order they were played.</summary>
    public IReadOnlyList<CardInPlay> CardsInPlay => _cards;

    /// <summary>What card <paramref name="id"/> does. The one place that knows every catalogue a card can come from.</summary>
    internal CardRecord CardRecordOf(DefinitionId id) =>
        Mode.Economy?.FindCard(id) ?? _shockCards.GetValueOrDefault(id) ?? _eventCards.GetValueOrDefault(id) ?? throw new KeyNotFoundException($"The match has no card \"{id}\".");

    /// <summary>
    /// Plays <paramref name="card"/> on <paramref name="target"/> now. It begins to work after its notice and ends by itself unless its time is 0. One without a notice works at once, in the same tick.
    /// </summary>
    /// <param name="until">The first tick in which it no longer works, for a card without a time of its own that is meant for something that ends then.</param>
    private CardInPlay PutInPlay(CardRecord card, CardTarget target, long until = long.MaxValue)
    {
        long startsAt = _tick + TicksOf(card.NoticeSeconds);
        long endsAt = card.Seconds > 0 ? startsAt + TicksOf(card.Seconds) : until;
        CardInPlay played = new(AllocateId(), card.Id, target, startsAt, endsAt)
        {
            GoneAt = card.Seconds > 0 ? endsAt + TicksOf(card.AfterSeconds) : until,
            UsesLeft = card.EffectOf<HideTrades>()?.Trades ?? 0,
        };
        _cards.Add(played);
        if (startsAt == _tick)
        {
            StartCard(_cards.Count - 1);
        }

        return played;
    }

    /// <summary>Does what a card does once, as it begins to work.</summary>
    private void StartCard(int index)
    {
        CardInPlay card = _cards[index];
        CardRecord record = CardRecordOf(card.Card);
        if (record.EffectOf<BringDeposits>() is BringDeposits bring)
        {
            Bring(bring);
        }

        if (record.EffectOf<CloseClaims>() is CloseClaims close)
        {
            CloseOneOfEach(close);
        }

        if (record.EffectOf<AddByProduct>() is AddByProduct more)
        {
            // Room for it in the trays.
            _buildings.FindAll(building => building.Definition == more.Building).ForEach(SizeTrays);
        }

        if (record.EffectOf<MovePrice>() is MovePrice price)
        {
            MovePriceBy(index, price.PerMille);
        }

        if (record.EffectOf<FreezePrice>() != null)
        {
            _cards[index] = card with { Imagined = _market!.PricedShelfOf(card.Target.Good!.Value) };
            MoveShelves();
        }

        if (record.EffectOf<SpreadFalseNews>() is SpreadFalseNews news)
        {
            Spread(news.Kind, card);
        }

        if (record.EffectOf<TakeHeldScheme>() is TakeHeldScheme search)
        {
            SearchPocket(card, search);
        }
    }

    /// <summary>Ends card <paramref name="id"/> at once, without its aftermath.</summary>
    private void EndCard(EntityId id)
    {
        int index = _cards.FindIndex(card => card.Id == id);
        if (index >= 0)
        {
            RemoveCard(index);
        }
    }

    private void RemoveCard(int index)
    {
        CardInPlay card = _cards[index];
        _cards.RemoveAt(index);
        MoveShelves();
        if (card.Target.Side is SideId side && CardRecordOf(card.Card).EffectOf<HideTrades>() != null)
        {
            ShowSharesOf(side);
        }
    }

    /// <summary>Ends what works on <paramref name="side"/> as a whole: it changes hands, and what it had written down is somebody else's now. Its Patents have a new owner instead (Match.Patents.cs).</summary>
    private void EndCardsOn(SideId side)
    {
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            if (_cards[i].Target.Side == side && !IsPatent(_cards[i].Card))
            {
                RemoveCard(i);
            }
        }
    }

    /// <summary>The first card that works on <paramref name="building"/> now and has an effect of type <typeparamref name="T"/>; null when there is none.</summary>
    internal CardInPlay? CardOn<T>(BuildingState building)
        where T : CardEffect => WorkingCard<T>(target => target.Building == building.Id);

    /// <summary>The same for a card on <paramref name="side"/> as a whole.</summary>
    internal CardInPlay? CardOn<T>(SideId side)
        where T : CardEffect => WorkingCard<T>(target => target.Side == side);

    private CardInPlay? WorkingCard<T>(System.Predicate<CardTarget> isOn)
        where T : CardEffect
    {
        foreach (CardInPlay card in _cards)
        {
            if (isOn(card.Target) && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<T>() != null)
            {
                return card;
            }
        }

        return null;
    }

    /// <summary>
    /// Tells whose cards begin to work with this tick, starts those that work from the next one on and begins the aftermath of those that no longer do, and takes away those that are over or whose
    /// building is gone. The last thing cards do in a tick.
    /// </summary>
    private void TickCards()
    {
        PayInsurances();
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            _cards[i] = WithoutLostBuildings(_cards[i]);
            CardInPlay card = _cards[i];
            bool isThere = IsThere(card.Target);
            if (isThere && card.StartsAt == _tick)
            {
                TellStarted(card);
            }

            if (card.GoneAt <= _tick + 1 || !isThere || TickPlace(i))
            {
                RemoveCard(i);
            }
            else if (card.StartsAt == _tick + 1)
            {
                StartCard(i);
            }
            else if (card.EndsAt == _tick + 1 && CardRecordOf(card.Card).EffectOf<MovePrice>() is MovePrice price)
            {
                MovePriceBy(i, price.AfterPerMille);
            }
        }
    }

    /// <summary>Tells the Team whose building, Construction site or stake <paramref name="card"/> is on that it begins to work there.</summary>
    private void TellStarted(CardInPlay card)
    {
        if (_buildingsById.TryGetValue(card.Target.Building, out BuildingState? building))
        {
            _tickEvents.Add(new CardStarted(_tick, building.Side, building.Position, building.Id, card.Card));
        }
        else if (TryGetStake(card.Target.Stake, out StakeState? stake))
        {
            _tickEvents.Add(new CardStarted(_tick, stake.Side, stake.Position, EntityId.None, card.Card));
        }
    }

    /// <summary>The cards in play, in a mode that has any kind of them. Where only Glades have some, nothing else of the economy goes with them.</summary>
    private void WalkCards(IStateWalker walker)
    {
        if (HasCards || GladeRules != null)
        {
            WalkList<CardInPlay>(walker, _cards, card => CardInPlay.Walk(walker, card));
            WalkCardEffects(walker);
            if (walker.IsReading)
            {
                MoveShelves();
            }
        }
    }

    private static long TicksOf(int seconds) => (long)seconds * TickRate.TicksPerSecond;
}
