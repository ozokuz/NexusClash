using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Choices of the Quiet Glades do that nothing else did before (<see cref="IEventHost"/>).</summary>
public sealed partial class Match
{
    /// <summary>Who is brought what again and again, in the order it came to that.</summary>
    private readonly List<GladeDelivery> _gladeDeliveries = [];

    /// <summary>Who knows Storms ahead, in the order they learnt how.</summary>
    private readonly List<StormReader> _stormReaders = [];

    /// <summary>How many of the next Storms <paramref name="side"/> knows, whatever the phase.</summary>
    internal int StormsKnownTo(SideId side)
    {
        int most = 0;
        foreach (StormReader reader in _stormReaders)
        {
            most = reader.Side == side ? SimMath.Max(most, reader.Storms) : most;
        }

        return most;
    }

    void IEventHost.KnowStorms(SideId side, int storms) => _stormReaders.Add(new StormReader(side, storms));

    /// <summary>The card <paramref name="id"/> of a Choice, which is known like those of Map events from then on; null when none plays it.</summary>
    private CardRecord? GladeCard(DefinitionId id)
    {
        CardRecord? card = GladeRules?.FindCard(id);
        if (card != null)
        {
            _eventCards.Add(id, card);
        }

        return card;
    }

    void IEventHost.PlayCardFor(ContestResult result, PlayCardFor play)
    {
        foreach (SideId side in result.Winners)
        {
            PutInPlay(play.Card, new CardTarget(Side: side));
        }
    }

    void IEventHost.ClearMiddle(ContestResult result)
    {
        if (result.Glade is GladeState { HasCentre: true } glade)
        {
            glade.HasCentre = false;
            PushCover(_glades.IndexOf(glade));
        }
    }

    void IEventHost.Deliver(ContestResult result, DeliverGoods goods)
    {
        long every = TicksOf(goods.EverySeconds);
        GoodAmount part = new(goods.Good, SimMath.Max(1, (int)((long)goods.Amount * result.PerMille / 1000)));
        foreach (SideId side in result.Winners)
        {
            _gladeDeliveries.Add(new GladeDelivery(side, part, every, _tick + every, goods.Times == 0 ? GladeDelivery.ForEver : goods.Times));
        }
    }

    /// <summary>What the Quiet Glades left behind and goes on by itself.</summary>
    private void TickQuietGlades()
    {
        TickGladeDeliveries();
        TickHerd();
    }

    private void TickGladeDeliveries()
    {
        for (int i = 0; i < _gladeDeliveries.Count;)
        {
            GladeDelivery delivery = _gladeDeliveries[i];
            if (IsOutOfPlay(delivery.Side) || delivery.Left == 0)
            {
                _gladeDeliveries.RemoveAt(i);
                continue;
            }

            if (_tick >= delivery.NextAt)
            {
                // Without an HQ nobody knows where to; the next time is as good.
                if (((IEventHost)this).HomeOf(delivery.Side) is Vector3 home)
                {
                    Goods.Deposit(delivery.Side, _stores == null ? GoodsContext.SideWide : new GoodsContext(EntityId.None, home), delivery.Goods.Good, delivery.Goods.Amount);
                    _tickEvents.Add(new GladeGoodsBrought(_tick, delivery.Side, home, delivery.Goods.Good, delivery.Goods.Amount));
                }

                _gladeDeliveries[i] = delivery with { NextAt = delivery.NextAt + delivery.EveryTicks, Left = delivery.Left == GladeDelivery.ForEver ? GladeDelivery.ForEver : delivery.Left - 1 };
            }

            i++;
        }
    }

    void IEventHost.WakeGlade(ContestResult result, GladeDanger danger)
    {
        if (NearestGlade(result.Glade?.Position ?? default, danger, glade => glade is { IsOver: false, ClockEndsAt: null, HasClockRun: false } && ContentOf(glade).Clock != null) is GladeState nearest)
        {
            StartGladeClock(nearest);
        }
    }

    /// <summary>The Glade with <paramref name="danger"/> nearest to <paramref name="from"/>, of those that <paramref name="fits"/>; null without one.</summary>
    internal GladeState? NearestGlade(Vector3 from, GladeDanger danger, System.Predicate<GladeState>? fits = null)
    {
        GladeState? nearest = null;
        foreach (GladeState glade in _glades)
        {
            if (glade.Danger == danger && fits?.Invoke(glade) != false && (nearest == null || SimMath.DistanceSquared(glade.Position, from) < SimMath.DistanceSquared(nearest.Position, from)))
            {
                nearest = glade;
            }
        }

        return nearest;
    }

    private void WalkQuietGlades(IStateWalker walker)
    {
        WalkList<GladeDelivery>(walker, _gladeDeliveries, delivery => GladeDelivery.Walk(walker, delivery));
        WalkList<StormReader>(walker, _stormReaders, reader => StormReader.Walk(walker, reader));
        WalkList<SurveyWay>(walker, _surveyWays, way => SurveyWay.Walk(walker, way));
        WalkHerds(walker);
    }
}
