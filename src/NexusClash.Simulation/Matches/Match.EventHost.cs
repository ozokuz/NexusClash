using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>What the match does for contests and event effects (<see cref="IEventHost"/>).</summary>
public sealed partial class Match : IEventHost
{
    /// <summary>What each Side got or gave by the effects of the event that is closing. Empty between ticks.</summary>
    private readonly Dictionary<SideId, EventGain> _eventGains = [];

    private readonly record struct EventGain(Credits Paid, int Goods, int Claims, int Renown);

    long IEventHost.Tick => _tick;

    MatchRandom IEventHost.Random => (_hosted ?? _event)?.Random ?? EventRandom;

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
        NoteGain(side, paid: credits);
    }

    void IEventHost.PlayCard(CardRecord card, DefinitionId good) => PutInPlay(card, new CardTarget(Good: good));

    void IEventHost.PlayCard(CardRecord card, SideId side, DefinitionId good)
    {
        PutInPlay(card, new CardTarget(Side: side));
        _cards[^1] = _cards[^1] with { Named = good };
    }

    Credits IEventHost.NormalPriceOf(DefinitionId good) => Credits.Of(Definitions.GetGood(good).Price);

    bool IEventHost.IsOut(SideId side) => IsOutOfPlay(side);

    int IEventHost.AmountOf(SideId side, DefinitionId good) => Goods.Available(side, GoodsContext.SideWide, good);

    bool IEventHost.WorksWith(SideId side, DefinitionId good) => _buildings.Exists(building => building.Side == side && building.IsOperational
        && (Definitions.GetBuilding(building.Definition).StationGood == good
            || (ActiveRecipeOf(building) is FactoryRecipeRecord recipe && (recipe.Outputs[good] > 0 || recipe.Inputs[good] > 0))));

    int IEventHost.TakeGoods(SideId side, DefinitionId good, int amount)
    {
        NoteUsed(side, good);
        int taken = SimMath.Min(amount, Goods.Available(side, GoodsContext.SideWide, good));
        Goods.TryCharge(side, GoodsContext.SideWide, good, taken);
        NoteGain(side, goods: -taken);
        return taken;
    }

    void IEventHost.GiveGoods(SideId side, DefinitionId good, int amount)
    {
        if (_market?.Trades(good) == true)
        {
            NoteBought(side, good, amount, PlainCostOf(good, amount));
        }

        Goods.Deposit(side, GoodsContext.SideWide, good, amount);
        NoteGain(side, goods: amount);
    }

    void IEventHost.GiveBack(SideId side, DefinitionId good, int amount) => Goods.Deposit(side, GoodsContext.SideWide, good, amount);

    void IEventHost.Pay(SideId side, Credits credits)
    {
        BooksOf(side)!.Receive(credits);
        NoteGain(side, paid: credits);
    }

    private void NoteGain(SideId side, Credits paid = default, int goods = 0, int claims = 0, int renown = 0)
    {
        EventGain gain = _eventGains.GetValueOrDefault(side);
        _eventGains[side] = new EventGain(gain.Paid + paid, gain.Goods + goods, gain.Claims + claims, gain.Renown + renown);
    }
}
