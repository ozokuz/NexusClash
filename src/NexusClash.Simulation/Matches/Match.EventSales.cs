using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;

namespace NexusClash.Simulation.Matches;

/// <summary>What Map events know of the sales on the Market: when each Side last sold each Good, and each sale while one is open. Only a mode with events keeps this.</summary>
public sealed partial class Match
{
    private readonly record struct LastSale(SideId Side, DefinitionId Good, long Tick);

    /// <summary>One for each Side and Good, in the order of the first sale.</summary>
    private readonly List<LastSale> _lastSales = [];

    IReadOnlyList<DefinitionId> IEventHost.SoldLately(SideId side, int seconds) =>
        [.. _market!.Goods.Select(good => good.Id).Where(good => _lastSales.Exists(sale => sale.Side == side && sale.Good == good && sale.Tick >= _tick - TicksOf(seconds)))];

    EntityId IEventHost.PlayCardMeanwhile(CardRecord card, DefinitionId good) => PutInPlay(card, new CardTarget(Good: good), _event!.CloseAt).Id;

    void IEventHost.EndCard(EntityId card) => EndCard(card);

    private void TellEventOfSale(SideId side, DefinitionId good)
    {
        if (EventRules == null)
        {
            return;
        }

        int index = _lastSales.FindIndex(sale => sale.Side == side && sale.Good == good);
        if (index < 0)
        {
            _lastSales.Add(new LastSale(side, good, _tick));
        }
        else
        {
            _lastSales[index] = _lastSales[index] with { Tick = _tick };
        }

        _event?.Contest?.Sold(this, side, good);
    }

    private void WalkEventSales(IStateWalker walker) => WalkList<LastSale>(walker, _lastSales, sale =>
    {
        SideId side = sale.Side;
        DefinitionId good = sale.Good;
        long tick = sale.Tick;
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref tick);
        return new LastSale(side, good, tick);
    });
}
