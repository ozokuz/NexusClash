using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What was brought to buildings lately, for a Hero that smells it (<see cref="DeliveryScent"/>). Only what Units hand in counts, not
/// what a building makes, a refund or a reward. A match in which no Side can have such a Hero keeps none of it.
/// </summary>
public sealed partial class Match
{
    private readonly List<Delivery> _deliveries = [];

    /// <summary>How long a delivery is kept, in ticks; 0 when no Side can smell any.</summary>
    private readonly long _scentWindowTicks;

    private static long TicksOf(float seconds) => (long)SimMath.Ceiling(seconds * TickRate.TicksPerSecond);

    private long LongestScentWindow()
    {
        long longest = 0;
        foreach (FactionRecord faction in Factions)
        {
            foreach (DefinitionId building in faction.Buildings)
            {
                if (Definitions.GetBuilding(building).HeroHome is HeroHomeRecord home && Definitions.GetUnit(home.Hero).Hero?.EffectOf<DeliveryScent>() is DeliveryScent nose)
                {
                    longest = SimMath.Max(longest, TicksOf(nose.WindowSeconds));
                }
            }
        }

        return longest;
    }

    /// <summary>Notes that a Unit brought <paramref name="amount"/> of <paramref name="good"/> to <paramref name="building"/>, for as long as a Hero could smell it.</summary>
    private void LeaveScent(EntityId building, DefinitionId good, int amount)
    {
        if (_scentWindowTicks <= 0 || building.IsNone || amount <= 0)
        {
            return;
        }

        int old = 0;
        while (old < _deliveries.Count && _deliveries[old].Tick <= _tick - _scentWindowTicks)
        {
            old++;
        }

        _deliveries.RemoveRange(0, old);
        _deliveries.Add(new Delivery(_tick, building, good, amount));
    }

    /// <summary>For each enemy of <paramref name="side"/> in Seat order, the finished building that was brought the most lately, the one with the lower id of two alike.</summary>
    private List<Scent> StrongestScents(SideId side, DeliveryScent nose)
    {
        long since = _tick - TicksOf(nose.WindowSeconds);
        List<Scent> scents = [];
        foreach (SideId enemy in _sides)
        {
            if (AreAllies(enemy, side))
            {
                continue;
            }

            BuildingState? strongest = null;
            int most = 0;
            foreach (BuildingState building in _buildings)
            {
                int brought = building.Side == enemy && building.IsOperational ? BroughtTo(building.Id, since, null) : 0;
                if (brought > most)
                {
                    most = brought;
                    strongest = building;
                }
            }

            if (strongest != null)
            {
                scents.Add(new Scent(enemy, strongest.Position, MostBroughtTo(strongest.Id, since)));
            }
        }

        return scents;
    }

    /// <summary>The Good most of which was brought to <paramref name="building"/>, the first authored one of two alike.</summary>
    private DefinitionId MostBroughtTo(EntityId building, long since)
    {
        DefinitionId strongest = Definitions.Goods[0].Id;
        int most = 0;
        foreach (GoodRecord good in Definitions.Goods)
        {
            int brought = BroughtTo(building, since, good.Id);
            if (brought > most)
            {
                most = brought;
                strongest = good.Id;
            }
        }

        return strongest;
    }

    private int BroughtTo(EntityId building, long since, DefinitionId? good)
    {
        int brought = 0;
        foreach (Delivery delivery in _deliveries)
        {
            if (delivery.Building == building && delivery.Tick > since && (good == null || delivery.Good == good))
            {
                brought += delivery.Amount;
            }
        }

        return brought;
    }

    private void WalkDeliveries(IStateWalker walker)
    {
        int count = _deliveries.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _deliveries.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            Delivery delivery = walker.IsReading ? default : _deliveries[i];
            long tick = delivery.Tick;
            int building = delivery.Building.Value;
            DefinitionId good = delivery.Good;
            int amount = delivery.Amount;
            walker.Walk(ref tick);
            walker.Walk(ref building);
            walker.Walk(ref good);
            walker.Walk(ref amount);
            if (walker.IsReading)
            {
                _deliveries.Add(new Delivery(tick, new EntityId(building), good, amount));
            }
        }
    }

    private readonly record struct Delivery(long Tick, EntityId Building, DefinitionId Good, int Amount);
}
