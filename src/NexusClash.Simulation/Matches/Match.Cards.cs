using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The cards in play, whatever they came from: a Scheme, a Patent, later a shock. Whoever plays one calls <see cref="PutInPlay"/> and, for one that doesn't run out,
/// <see cref="EndCard"/>. A rule that a card can change asks for the effect where it applies (<see cref="CardOn{T}"/> for a building, Match.SideCards.cs for a Side), so it knows nothing of where the card came from.
/// Who played it is not kept here, as that may be a secret.
/// </summary>
public sealed partial class Match
{
    private readonly List<CardInPlay> _cards = new();

    /// <summary>The cards that work or are about to, in the order they were played.</summary>
    public IReadOnlyList<CardInPlay> CardsInPlay => _cards;

    /// <summary>What card <paramref name="id"/> does. The one place that knows every catalogue a card can come from.</summary>
    internal CardRecord CardRecordOf(DefinitionId id) =>
        SchemeRules?.Find(id)?.Card ?? PatentRules?.Find(id) ?? throw new KeyNotFoundException($"The match has no card \"{id}\".");

    /// <summary>Plays <paramref name="card"/> on <paramref name="target"/> now. It begins to work after its notice and ends by itself unless its time is 0.</summary>
    private CardInPlay PutInPlay(CardRecord card, CardTarget target)
    {
        long startsAt = _tick + TicksOf(card.NoticeSeconds);
        CardInPlay played = new(AllocateId(), card.Id, target, startsAt, card.Seconds > 0 ? startsAt + TicksOf(card.Seconds) : long.MaxValue);
        _cards.Add(played);
        return played;
    }

    /// <summary>Ends card <paramref name="id"/> at once.</summary>
    private void EndCard(EntityId id) => _cards.RemoveAll(card => card.Id == id);

    /// <summary>The first card that works on <paramref name="building"/> now and has an effect of type <typeparamref name="T"/>; null when there is none.</summary>
    internal CardInPlay? CardOn<T>(BuildingState building)
        where T : CardEffect
    {
        foreach (CardInPlay card in _cards)
        {
            if (card.Target.Building == building.Id && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<T>() != null)
            {
                return card;
            }
        }

        return null;
    }

    /// <summary>Tells whose cards begin to work with this tick, and takes away those that are over or whose building is gone. The last thing cards do in a tick.</summary>
    private void TickCards()
    {
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            CardInPlay card = _cards[i];
            bool isAt = _buildingsById.TryGetValue(card.Target.Building, out BuildingState? building) && building.IsAlive;
            if (isAt && card.StartsAt == _tick)
            {
                _tickEvents.Add(new CardStarted(_tick, building!.Side, building.Position, building.Id, card.Card));
            }

            if (card.EndsAt <= _tick + 1 || (!card.Target.Building.IsNone && !isAt))
            {
                _cards.RemoveAt(i);
            }
        }
    }

    /// <summary>The cards in play, in a mode that has any kind of them.</summary>
    private void WalkCards(IStateWalker walker)
    {
        if (SchemeRules != null || PatentRules != null)
        {
            WalkList<CardInPlay>(walker, _cards, card => CardInPlay.Walk(walker, card));
        }
    }

    private static long TicksOf(int seconds) => (long)seconds * TickRate.TicksPerSecond;
}
