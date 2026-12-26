using System.Collections.Generic;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>How the Goods that come to an HQ or a Depot by themselves share its room, so that none of them crowds out the others.</summary>
public sealed partial class LocalStores
{
    /// <summary>
    /// How much more of each Good haulers, Carts and gatherers may bring to the Depot of <paramref name="circle"/>. It keeps
    /// <see cref="LocalStoresRecord.RoomPerGood"/> for each Good that a line of <paramref name="lines"/> brings there or that is gathered or made
    /// in its circle, or an equal part when they are too many for that. Beyond its own a Good takes only what is kept for no other.
    /// Whoever is told to carry something there may use all the room there is.
    /// </summary>
    internal int[] RoomsToBring(Circle circle, LocalStoresRecord rules, IReadOnlyList<CartLine> lines)
    {
        GoodsStore hub = circle.Depot.Depot!;
        bool[] comes = ComesTo(circle, lines);
        int kinds = 0;
        int others = 0;
        for (int good = 0; good < comes.Length; good++)
        {
            kinds += comes[good] ? 1 : 0;
            others += comes[good] ? 0 : hub.Held(good) + hub.Coming(good);
        }

        int each = kinds == 0 ? 0 : SimMath.Min(rules.RoomPerGood, SimMath.Max(0, hub.Room - others) / kinds);
        int kept = 0;
        for (int good = 0; good < comes.Length; good++)
        {
            kept += Lacking(good);
        }

        int[] rooms = new int[comes.Length];
        for (int good = 0; good < comes.Length; good++)
        {
            int unclaimed = hub.FreeRoom - (kept - Lacking(good));
            rooms[good] = SimMath.Min(hub.RoomFor(good), SimMath.Max(Lacking(good), unclaimed));
        }

        return rooms;

        int Lacking(int good) => comes[good] ? SimMath.Max(0, each - hub.Held(good) - hub.Coming(good)) : 0;
    }

    /// <summary>
    /// How much more of each Good the haulers of <paramref name="circle"/> bring to its Depot. At the front, <paramref name="front"/>, what fighters need
    /// has its share of the room, and everything else together gets only the rest.
    /// </summary>
    internal int[] RoomsForHaulers(Circle circle, LocalStoresRecord rules, FrontNeeds? front, IReadOnlyList<CartLine> lines)
    {
        int[] rooms = RoomsToBring(circle, rules, lines);
        for (int good = 0; front != null && good < rooms.Length; good++)
        {
            ShareOfFront share = ShareOf(circle.Depot.Depot!, front, _goods[good]);
            rooms[good] = front.Has(_goods[good]) ? share.Left : SimMath.Min(rooms[good], share.Left);
        }

        return rooms;
    }

    /// <summary>The same for one Good at <paramref name="building"/>; what any other building than an HQ or a Depot takes, it takes from everybody.</summary>
    internal int RoomToBring(EntityId building, DefinitionId good, LocalStoresRecord rules, IReadOnlyList<CartLine> lines, bool gathered = false) =>
        Circles.Find(circle => circle.Depot.Building == building) is Circle circle ? RoomsToBring(circle, rules, lines)[IndexOf(good)] : RoomAt(building, good, gathered);

    /// <summary>For each Good whether it comes to the Depot of <paramref name="circle"/> again and again.</summary>
    private bool[] ComesTo(Circle circle, IReadOnlyList<CartLine> lines)
    {
        bool[] comes = new bool[_goods.Length];
        foreach (BuildingStores at in circle.Served)
        {
            for (int good = 0; at.OutTray != null && good < comes.Length; good++)
            {
                comes[good] |= at.OutTray.LimitOf(good) > 0;
            }
        }

        // Whoever gathers for a Station in no circle walks to the nearest Depot, wherever that is.
        foreach (BuildingStores at in _buildings)
        {
            for (int good = 0; at is { IsStation: true, OutTray: not null } && at.Side == circle.Depot.Side && CircleOf(at.Building) == null && good < comes.Length; good++)
            {
                comes[good] |= at.OutTray.LimitOf(good) > 0;
            }
        }

        foreach (CartLine line in lines)
        {
            if (line.To == circle.Depot.Building)
            {
                comes[IndexOf(line.Good)] = true;
            }
            else if (line.From == circle.Depot.Building && line.ReturnGood is DefinitionId back)
            {
                comes[IndexOf(back)] = true;
            }
        }

        return comes;
    }
}
