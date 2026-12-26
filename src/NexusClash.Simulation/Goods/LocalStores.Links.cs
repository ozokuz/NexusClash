using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>Goods that go from one end of a link to the other without anybody who walks (<see cref="Links.GoodsLink"/>).</summary>
public sealed partial class LocalStores
{
    /// <summary>Says that something brings Goods from the shelf of <paramref name="a"/> to that of <paramref name="b"/> and back, so that nobody walks that way; or that nothing does any more.</summary>
    internal void Join(EntityId a, EntityId b, bool isJoined)
    {
        (BuildingStores? one, BuildingStores? other) = (At(a), At(b));
        if (one != null)
        {
            one.JoinedTo = isJoined ? b : EntityId.None;
        }

        if (other != null)
        {
            other.JoinedTo = isJoined ? a : EntityId.None;
        }

        ForgetCircles();
    }

    /// <summary>Whether what lies on the shelf of <paramref name="end"/> gets to <paramref name="building"/>, and the other way round: it is served from there, or from the HQ or Depot whose haulers fill it.</summary>
    internal bool IsServedFrom(EntityId building, EntityId end)
    {
        if (building == end)
        {
            return true;
        }

        Circle? circle = Circles.Find(each => each.Depot.Building == building) ?? CircleOf(building);
        return _postOf.GetValueOrDefault(building)?.Building == end || circle?.Legs.Exists(leg => leg.A.Building == end || leg.B.Building == end) == true;
    }

    /// <summary>
    /// What to bring from the shelf at <paramref name="from"/> to that at <paramref name="to"/>: the Good of which there is so much more here, up to <paramref name="load"/>, and half the difference
    /// at most. What its player took off the shelf goes first. Null while a way isn't worth it.
    /// </summary>
    internal (int Good, int Amount)? LoadBetween(EntityId from, EntityId to, int load)
    {
        if (At(from)?.OnShelf is not GoodsStore gives || At(to)?.OnShelf is not GoodsStore takes)
        {
            return null;
        }

        (int Good, int Amount)? best = null;
        int most = 0;
        for (int good = 0; good < _goods.Length; good++)
        {
            int amount = SimMath.Min(load, SimMath.Min(gives.Fetchable(good), takes.RoomFor(good)));
            if (amount <= 0)
            {
                continue;
            }

            int there = takes.Usable(good) + takes.Coming(good);
            bool isCleared = gives.LimitOf(good) == 0;
            int difference = isCleared ? int.MaxValue : gives.Fetchable(good) - there;
            amount = isCleared ? amount : SimMath.Min(amount, (difference + 1) / 2);
            if (difference > most && (isCleared || (amount > 0 && (there == 0 || amount * 2 >= load))))
            {
                (best, most) = ((good, amount), difference);
            }
        }

        return best;
    }

    /// <summary>How much of a Good flows from <paramref name="from"/> to <paramref name="to"/>, up to <paramref name="most"/>: what is made there and what is lacking here at once, and between two that keep it, half of what one has more.</summary>
    /// <param name="room">How much of it <paramref name="to"/> may be brought.</param>
    internal int FlowBetween(EntityId from, EntityId to, int good, int most, int room)
    {
        if (At(from) is not BuildingStores giver || At(to) is not BuildingStores taker || FetchStore(from, good) is not GoodsStore gives || gives == giver.InTray)
        {
            return 0;
        }

        int spare = gives.Fetchable(good) - (gives == giver.Depot ? giver.KeepOf(good) : 0);
        if (gives != giver.OutTray && taker.Taker?.LimitOf(good) is null or 0 && taker.Table is GoodsStore keeps)
        {
            spare = SimMath.Min(spare, (gives.Fetchable(good) - keeps.Usable(good) - keeps.Coming(good)) / 2);
        }

        return SimMath.Max(0, SimMath.Min(most, SimMath.Min(spare, room)));
    }
}
