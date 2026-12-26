using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;

namespace NexusClash.Simulation.Matches;

/// <summary>What the match does for contests and event effects (<see cref="IEventHost"/>).</summary>
public sealed partial class Match : IEventHost
{
    /// <summary>What each Side was paid by the effects of the event that is closing. Empty between ticks.</summary>
    private readonly Dictionary<SideId, Credits> _eventPaid = [];

    long IEventHost.Tick => _tick;

    MatchRandom IEventHost.Random => _event?.Random ?? EventRandom;

    IReadOnlyList<SideId> IEventHost.Sides => _sides;

    TeamId IEventHost.TeamOf(SideId side) => TeamOf(side);

    Credits IEventHost.PriceOf(DefinitionId good) => _market!.PriceOf(good);

    IReadOnlyList<DefinitionId> IEventHost.GoodsForAll(int least, int most)
    {
        List<HashSet<DefinitionId>> made = MakeableBySide();
        return [.. _market!.Goods.Where(good => good.Price >= least && good.Price <= most && made.TrueForAll(side => side.Contains(good.Id))).Select(good => good.Id)];
    }

    void IEventHost.PayForGoods(SideId side, Credits credits)
    {
        BooksOf(side)!.ReceiveForGoods(credits);
        _eventPaid[side] = _eventPaid.GetValueOrDefault(side) + credits;
    }

    void IEventHost.PlayCard(CardRecord card, DefinitionId good) => PutInPlay(card, new CardTarget(Good: good));
}
