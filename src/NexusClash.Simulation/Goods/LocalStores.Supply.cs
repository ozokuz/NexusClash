using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>What fighters take for themselves, what buildings mend with, and how a Depot at the front is filled.</summary>
public sealed partial class LocalStores
{
    /// <summary>What the haulers of a Depot at the front bring before anything else, and up to what share of its room: what the weapons of its Side fire, then food.</summary>
    internal sealed record FrontNeeds(ValueList<DefinitionId> Shots, float ShotShare, ValueList<DefinitionId> Food, float FoodShare)
    {
        internal bool Has(DefinitionId good) => Shots.Contains(good) || Food.Contains(good);
    }

    /// <summary>How much of <paramref name="good"/> a fighter can take at <paramref name="building"/>: what lies in its Out-tray, Depot or Granary and nobody was promised. An In-tray keeps what is in it for its building.</summary>
    internal int SupplyAt(EntityId building, DefinitionId good)
    {
        int index = IndexOf(good);
        return At(building) is BuildingStores at ? (at.OutTray?.Usable(index) ?? 0) + (at.Depot?.Usable(index) ?? 0) + (at.Larder?.Usable(index) ?? 0) : 0;
    }

    /// <summary>Takes up to <paramref name="most"/> of <paramref name="good"/> out of <paramref name="building"/>. The caller has it in hand then.</summary>
    internal int TakeSupply(EntityId building, DefinitionId good, int most)
    {
        int index = IndexOf(good);
        int left = most;
        foreach (GoodsStore? store in At(building) is BuildingStores at ? new[] { at.OutTray, at.Depot, at.Larder } : [])
        {
            int taken = SimMath.Min(left, store?.Usable(index) ?? 0);
            if (taken > 0)
            {
                Change(At(building)!, store!, index, held: -taken);
                left -= taken;
            }
        }

        return most - left;
    }

    /// <summary>How much more of <paramref name="goods"/> together a Depot at the front takes before they have their <paramref name="share"/> of its room.</summary>
    private int RoomForShare(GoodsStore hub, ValueList<DefinitionId> goods, float share)
    {
        int there = 0;
        foreach (DefinitionId good in goods)
        {
            there += hub.Held(IndexOf(good)) + hub.Coming(IndexOf(good));
        }

        return SimMath.Clamp((int)(hub.Room * share) - there, 0, hub.FreeRoom);
    }

    /// <summary>How much more a Depot at the front takes of everything its fighters don't need.</summary>
    private int RoomForTheRest(GoodsStore hub, FrontNeeds needs)
    {
        int there = hub.TotalHeld();
        for (int good = 0; good < _goods.Length; good++)
        {
            there += hub.Coming(good) - (needs.Has(_goods[good]) ? hub.Held(good) + hub.Coming(good) : 0);
        }

        return SimMath.Clamp((int)(hub.Room * (1f - needs.ShotShare - needs.FoodShare)) - there, 0, hub.FreeRoom);
    }

    /// <summary>
    /// What the haulers of the Depot at the front in <paramref name="circle"/> bring it next: of the Goods in <paramref name="needs"/>, in their
    /// order, the first that lacks some of its share and lies in an Out-tray of the circle, or in the Depot of the next circle, which keeps what
    /// it is to keep. Null when there is none.
    /// </summary>
    private (EntityId From, int Good, int Amount)? NextSupply(Circle circle, FrontNeeds needs, LocalStoresRecord rules, long tick, Func<EntityId, bool> isOpen, Func<EntityId, EntityId, bool> lacksRoad)
    {
        foreach ((ValueList<DefinitionId> goods, float share) in new[] { (needs.Shots, needs.ShotShare), (needs.Food, needs.FoodShare) })
        {
            int most = SimMath.Min(rules.HandLoad, RoomForShare(circle.Depot.Depot!, goods, share));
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

                if (NextDepotWith(good) is BuildingStores depot)
                {
                    return (depot.Building, good, SimMath.Min(most, depot.Depot!.Fetchable(good) - depot.KeepOf(good)));
                }
            }
        }

        return null;

        bool IsReachable(BuildingStores at) => tick >= at.UnreachableUntil && isOpen(at.Building) && !lacksRoad(at.Building, circle.Depot.Building);

        BuildingStores? NextDepotWith(int good)
        {
            BuildingStores? nearest = null;
            float closest = 4f * _depotReach * _depotReach;
            foreach (BuildingStores each in _buildings)
            {
                if (each.Side == circle.Depot.Side && each is { IsFront: false, Depot: GoodsStore held } && held.Fetchable(good) > each.KeepOf(good)
                    && FlatDistanceSquared(each.Position, circle.Depot.Position) is float distance && distance <= closest && IsReachable(each))
                {
                    (nearest, closest) = (each, distance);
                }
            }

            return nearest;
        }
    }
}
