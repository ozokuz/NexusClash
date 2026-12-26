using System;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>A Common Store (<see cref="Definitions.SharingRecord"/>): Goods go from store to store at once, without anybody who carries them.</summary>
public sealed partial class LocalStores
{
    /// <summary>
    /// What the buildings of <paramref name="circle"/> made goes into its store, and what they lack comes out of it: what the one with First call lacks first, then the nearest. What it hasn't got
    /// comes from a heap, a Granary or a Depot it shares with. A full store takes nothing in, so everything around it stands still.
    /// </summary>
    internal void Share(Circle circle, Func<EntityId, bool> isOpen)
    {
        foreach (BuildingStores at in circle.Served)
        {
            if (!isOpen(at.Building))
            {
                continue;
            }

            foreach (GoodsStore? from in new[] { at.OutTray, at.InTray, at.OnShelf })
            {
                for (int good = 0; from != null && good < _goods.Length; good++)
                {
                    // A shelf keeps what its player chose for it.
                    if (from.Fetchable(good) > 0 && (from != at.OnShelf || from.LimitOf(good) == 0))
                    {
                        PutBy(circle, (at, from), good, isOpen);
                    }
                }
            }
        }

        EntityId firstCall = FirstCallOf(circle.Depot.Side);
        if (circle.Served.Find(each => each.Building == firstCall) is BuildingStores first)
        {
            Fill(circle, first, isOpen);
        }

        foreach (BuildingStores at in circle.Served)
        {
            Fill(circle, at, isOpen);
        }

        foreach (BuildingStores at in circle.Neighbours)
        {
            Fill(circle, at, isOpen);
        }
    }

    /// <summary>Waste goes to a heap and food to a Granary while one has room, everything else into the store itself.</summary>
    private void PutBy(Circle circle, (BuildingStores At, GoodsStore Store) from, int good, Func<EntityId, bool> isOpen)
    {
        foreach (BuildingStores keeper in circle.Served)
        {
            if ((keeper.Heap ?? keeper.Larder) is GoodsStore keeps && keeper != from.At && isOpen(keeper.Building))
            {
                Shift(from, (keeper, keeps), good, from.Store.Fetchable(good));
            }
        }

        Shift(from, (circle.Depot, circle.Hub), good, from.Store.Fetchable(good));
    }

    private void Fill(Circle circle, BuildingStores at, Func<EntityId, bool> isOpen)
    {
        // The Bill of an HQ is a taker too; its own store pays into it by hand.
        if ((at.Taker ?? at.OnShelf) is not GoodsStore taker || !isOpen(at.Building))
        {
            return;
        }

        for (int good = 0; good < _goods.Length; good++)
        {
            if (taker.RoomFor(good) <= 0)
            {
                continue;
            }

            Shift((circle.Depot, circle.Hub), (at, taker), good, circle.Hub.Fetchable(good));
            foreach (BuildingStores each in circle.Served)
            {
                if ((each.Heap ?? each.Larder) is GoodsStore keeps && taker.RoomFor(good) > 0 && isOpen(each.Building))
                {
                    Shift((each, keeps), (at, taker), good, keeps.Fetchable(good));
                }
            }

            foreach (BuildingStores each in circle.Neighbours)
            {
                if (each != at && taker.RoomFor(good) > 0 && isOpen(each.Building))
                {
                    Shift((each, each.Depot!), (at, taker), good, each.Depot!.Fetchable(good) - each.KeepOf(good));
                }
            }
        }
    }

    /// <summary>Puts up to <paramref name="most"/> of a Good from one store into another, as far as there is room.</summary>
    private void Shift((BuildingStores At, GoodsStore Store) from, (BuildingStores At, GoodsStore Store) to, int good, int most)
    {
        int amount = SimMath.Min(most, to.Store.RoomFor(good));
        if (amount > 0)
        {
            Change(from, good, held: -amount);
            Change(to, good, held: amount);
        }
    }
}
