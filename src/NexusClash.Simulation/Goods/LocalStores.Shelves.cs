using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Posts with a shelf (<see cref="Definitions.ShelfRecord"/>) in the circles. A post hangs on every HQ and Depot close enough to it, and on every post that does, so a line of them reaches
/// from one circle far out, or into the next. Goods go along it from where there is more to where there is less, a leg at a time.
/// </summary>
public sealed partial class LocalStores
{
    /// <summary>The post each building is served from, whether it stands in a circle or not. Drawn with <see cref="_circles"/>.</summary>
    private readonly Dictionary<EntityId, BuildingStores> _postOf = [];

    /// <summary>True once some building had a shelf: without one none of this looks at anything.</summary>
    private bool _hasPosts;

    /// <summary>Two ends of a leg that a hauler of a circle walks with Goods; one of them may be its HQ or Depot.</summary>
    internal readonly record struct Leg(BuildingStores A, BuildingStores B);

    private void HangPosts(List<Circle> circles)
    {
        _postOf.Clear();
        List<BuildingStores> posts = _buildings.FindAll(each => each.OnShelf != null);
        foreach (BuildingStores post in posts)
        {
            post.Shelf ??= _recordOf(post.Building)?.Shelf;
        }

        _hasPosts = posts.Count > 0;
        if (!_hasPosts)
        {
            return;
        }

        foreach (Circle circle in circles)
        {
            HashSet<BuildingStores> hung = [];
            Queue<BuildingStores> ends = new([circle.Depot]);
            while (ends.TryDequeue(out BuildingStores? end))
            {
                // What comes over a link is carried on from there, but not where another HQ or Depot does that.
                if (!end.JoinedTo.IsNone && At(end.JoinedTo) is BuildingStores { OnShelf: not null } far && far.Side == circle.Depot.Side && !circles.Exists(each => each.Depot.Side == far.Side && IsHungOn(far, each.Depot)) && hung.Add(far))
                {
                    ends.Enqueue(far);
                }

                foreach (BuildingStores post in posts)
                {
                    if (post != end && post.JoinedTo != end.Building && post.Side == circle.Depot.Side && IsHungOn(post, end))
                    {
                        // Two posts beside each other find this leg from both ends.
                        if (!circle.Legs.Contains(new Leg(post, end)))
                        {
                            circle.Legs.Add(new Leg(end, post));
                        }

                        if (hung.Add(post))
                        {
                            ends.Enqueue(post);
                        }
                    }
                }
            }
        }

        foreach (BuildingStores each in _buildings)
        {
            if (each.Depot != null || each.OnShelf != null)
            {
                continue;
            }

            BuildingStores? nearest = null;
            float closest = float.PositiveInfinity;
            foreach (BuildingStores post in posts)
            {
                float distance = FlatDistanceSquared(each.Position, post.Position);
                if (post.Side == each.Side && IsOnItsLevel(post, each) && distance < closest && distance <= post.Shelf!.Reach * post.Shelf.Reach)
                {
                    (nearest, closest) = (post, distance);
                }
            }

            if (nearest == null)
            {
                continue;
            }

            _postOf.Add(each.Building, nearest);
            if (!_circleOf.ContainsKey(each.Building) && circles.Find(circle => circle.Legs.Exists(leg => leg.A == nearest || leg.B == nearest)) is Circle into)
            {
                into.Beside.Add(each);
                _circleOf.Add(each.Building, into);
            }
        }
    }

    /// <summary>Whether <paramref name="post"/> is filled from <paramref name="end"/>, an HQ, a Depot or another post.</summary>
    private static bool IsHungOn(BuildingStores post, BuildingStores end) =>
        FlatDistanceSquared(post.Position, end.Position) <= post.Shelf!.LinkReach * post.Shelf.LinkReach && IsOnItsLevel(post, end) && (end.Shelf == null || IsOnItsLevel(end, post));

    private static bool IsOnItsLevel(BuildingStores post, BuildingStores other) => !post.Shelf!.IsForItsLevel || SimMath.Abs(post.Position.Y - other.Position.Y) < 1f;

    /// <summary>The post that <paramref name="taker"/> is served from, when it has some of <paramref name="good"/>.</summary>
    private BuildingStores? PostWith(BuildingStores taker, int good, JobConditions now) =>
        _hasPosts && _postOf.TryGetValue(taker.Building, out BuildingStores? post) && post.OnShelf!.Fetchable(good) > 0 && now.IsReachable(post) && !now.LacksRoad(post.Building, taker.Building) ? post : null;

    /// <summary>
    /// The leg of <paramref name="circle"/> with the greatest difference between its ends, and what to carry along it; null when they are even enough. A Depot gives what is over what it is to
    /// keep, and takes a Good back only when it has run out of it itself or its player took it off the shelf.
    /// </summary>
    private (EntityId From, EntityId To, int Good, int Amount)? NextLeg(Circle circle, int[] hubRooms, JobConditions now)
    {
        (EntityId, EntityId, int, int)? best = null;
        int most = 0;
        foreach (Leg leg in circle.Legs)
        {
            for (int good = 0; good < Ledger.InPlay; good++)
            {
                Consider(leg.A, leg.B, good);
                Consider(leg.B, leg.A, good);
            }
        }

        return best;

        void Consider(BuildingStores from, BuildingStores to, int good)
        {
            GoodsStore gives = from.Depot ?? from.OnShelf!;
            GoodsStore takes = to.Depot ?? to.OnShelf!;
            int room = to.Depot != null ? hubRooms[good] : takes.RoomFor(good);
            int spare = from.Depot == null ? gives.Fetchable(good) : gives.Fetchable(good) - now.KeptAtHub(_goods[good]);
            if (room <= 0 || spare <= 0)
            {
                return;
            }

            bool isCleared = from.OnShelf != null && gives.LimitOf(good) == 0;
            int there = takes.Usable(good) + takes.Coming(good);
            int difference = isCleared ? int.MaxValue : spare + (from.OnShelf == null ? 0 : gives.Coming(good)) - there;
            bool isWanted = isCleared || (difference >= 2 * Rules.HandLoad && (to.Depot == null || there < Rules.HandLoad));
            if (!isWanted || difference <= most || !now.IsReachable(from) || !now.IsReachable(to) || now.LacksRoad(from.Building, to.Building))
            {
                return;
            }

            (best, most) = ((from.Building, to.Building, good, SimMath.Min(Rules.HandLoad, SimMath.Min(room, spare))), difference);
        }
    }
}
