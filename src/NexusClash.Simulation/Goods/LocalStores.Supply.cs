using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>What fighters take for themselves, what buildings mend with, and how a Depot at the front is filled.</summary>
public sealed partial class LocalStores
{
    /// <summary>What the haulers of a Depot at the front bring before anything else, and up to what share of its room: what the weapons of its Side fire, then food. They fetch that from an HQ or Depot within <paramref name="Reach"/> metres too.</summary>
    internal sealed record FrontNeeds(ValueList<DefinitionId> Shots, float ShotShare, ValueList<DefinitionId> Food, float FoodShare, float Reach)
    {
        internal bool Has(DefinitionId good) => Shots.Contains(good) || Food.Contains(good);
    }

    /// <summary>How much of <paramref name="good"/> a fighter can take at <paramref name="building"/>: what lies in its Out-tray, Depot or Granary or on its shelf and nobody was promised. An In-tray keeps what is in it for its building.</summary>
    internal int SupplyAt(EntityId building, DefinitionId good, bool withInTray = false)
    {
        int index = IndexOf(good);
        return At(building) is BuildingStores at ? (at.OutTray?.Usable(index) ?? 0) + (at.Depot?.Usable(index) ?? 0) + (at.Larder?.Usable(index) ?? 0) + (at.OnShelf?.Usable(index) ?? 0) + (withInTray ? at.InTray?.Usable(index) ?? 0 : 0) : 0;
    }

    /// <summary>Takes up to <paramref name="most"/> of <paramref name="good"/> out of <paramref name="building"/>. The caller has it in hand then.</summary>
    internal int TakeSupply(EntityId building, DefinitionId good, int most, bool withInTray = false)
    {
        int index = IndexOf(good);
        int left = most;
        if (At(building) is not BuildingStores at)
        {
            return 0;
        }

        foreach (GoodsStore? store in new[] { at.OutTray, at.Depot, at.Larder, at.OnShelf, withInTray ? at.InTray : null })
        {
            int taken = SimMath.Min(left, store?.Usable(index) ?? 0);
            if (store != null && taken > 0)
            {
                Change(at, store, index, held: -taken);
                left -= taken;
            }
        }

        return most - left;
    }

    /// <summary>What part of the room of a Depot at the front some Goods have together: <paramref name="There"/> of <paramref name="Most"/> are there or on their way, and <paramref name="Left"/> more fit.</summary>
    internal readonly record struct ShareOfFront(int There, int Most, int Left);

    /// <summary>The share that <paramref name="good"/> has at a Depot at the front: that of the shots, that of the food, or the rest for everything its fighters don't need.</summary>
    internal ShareOfFront ShareOf(GoodsStore hub, FrontNeeds needs, DefinitionId good)
    {
        if (needs.Has(good))
        {
            return needs.Shots.Contains(good) ? RoomForShare(hub, needs.Shots, needs.ShotShare) : RoomForShare(hub, needs.Food, needs.FoodShare);
        }

        int there = hub.TotalHeld();
        for (int each = 0; each < _goods.Length; each++)
        {
            there += hub.Coming(each) - (needs.Has(_goods[each]) ? hub.Held(each) + hub.Coming(each) : 0);
        }

        return ShareWith(hub, there, 1f - needs.ShotShare - needs.FoodShare);
    }

    private ShareOfFront RoomForShare(GoodsStore hub, ValueList<DefinitionId> goods, float share)
    {
        int there = 0;
        foreach (DefinitionId good in goods)
        {
            there += hub.Held(IndexOf(good)) + hub.Coming(IndexOf(good));
        }

        return ShareWith(hub, there, share);
    }

    private static ShareOfFront ShareWith(GoodsStore hub, int there, float share)
    {
        int most = (int)(hub.Room * share);
        return new ShareOfFront(there, most, SimMath.Clamp(most - there, 0, hub.FreeRoom));
    }

    /// <summary>
    /// What the haulers of the Depot at the front in <paramref name="circle"/> bring it next: of the Goods in <paramref name="needs"/>, in their
    /// order, the first that lacks some of its share and lies in an Out-tray of the circle, or in the nearest other HQ or Depot, which keeps what
    /// it is to keep. Null when there is none.
    /// </summary>
    private (EntityId From, int Good, int Amount)? NextSupply(Circle circle, FrontNeeds needs, JobConditions now)
    {
        foreach ((ValueList<DefinitionId> goods, float share) in new[] { (needs.Shots, needs.ShotShare), (needs.Food, needs.FoodShare) })
        {
            int most = SimMath.Min(Rules.HandLoad, RoomForShare(circle.Hub, goods, share).Left);
            foreach (DefinitionId wanted in most > 0 ? goods : [])
            {
                int good = IndexOf(wanted);
                foreach (BuildingStores at in circle.Served)
                {
                    if (at.OutTray?.Fetchable(good) > 0 && IsReachable(at))
                    {
                        return (at.Building, good, most);
                    }
                }

                if (NextDepotWith(good) is ({ } depot, GoodsStore held))
                {
                    return (depot.Building, good, SimMath.Min(most, held.Fetchable(good) - depot.KeepOf(good)));
                }
            }
        }

        return null;

        bool IsReachable(BuildingStores at) => now.IsReachable(at) && !now.LacksRoad(at.Building, circle.Depot.Building);

        (BuildingStores Depot, GoodsStore Held)? NextDepotWith(int good)
        {
            (BuildingStores Depot, GoodsStore Held)? nearest = null;
            float closest = needs.Reach * needs.Reach;
            foreach (BuildingStores each in _buildings)
            {
                if (each.Side == circle.Depot.Side && each is { IsFront: false, Depot: GoodsStore held } && held.Fetchable(good) > each.KeepOf(good)
                    && FlatDistanceSquared(each.Position, circle.Depot.Position) is float distance && distance <= closest && IsReachable(each))
                {
                    (nearest, closest) = ((each, held), distance);
                }
            }

            return nearest;
        }
    }
}
