using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Who hauls for which HQ or Depot, what stands in its circle, and which job is next. Every choice of a job is made in
/// <see cref="NextJob"/>: a setting of a Depot that changes what its haulers do belongs there.
/// </summary>
public sealed partial class LocalStores
{
    /// <summary>The HQ or Depot each hauler works for.</summary>
    private readonly SortedDictionary<EntityId, EntityId> _haulers = [];

    /// <summary>The building of each Side that gets every Good first; none for a Side without one.</summary>
    private readonly EntityId[] _firstCalls;

    /// <summary>Every circle in entity-id order of its HQ or Depot; null once a building came or went. Worked out from the stores, so not walked.</summary>
    private List<Circle>? _circles;

    /// <summary>The circle each served building stands in, drawn with <see cref="_circles"/>.</summary>
    private readonly Dictionary<EntityId, Circle> _circleOf = [];

    /// <summary>An HQ or Depot with the buildings it serves, the nearest first.</summary>
    internal sealed record Circle(BuildingStores Depot, List<BuildingStores> Served);

    /// <summary>How much a job matters, the most first.</summary>
    private enum JobRank
    {
        FirstCall,
        Crate,
        Supply,
        Mending,
        ToLiveBy,
        EmptyTray,
        FullTray,
        Leftover,
        ToKeep,
        None,
    }

    internal List<Circle> Circles => _circles ??= DrawCircles();

    /// <summary>The circle <paramref name="building"/> stands in; null for one in none, and for an HQ or a Depot.</summary>
    internal Circle? CircleOf(EntityId building)
    {
        _ = Circles;
        return _circleOf.GetValueOrDefault(building);
    }

    /// <summary>The building of <paramref name="side"/> with First call; none without one, and for what is neutral.</summary>
    internal EntityId FirstCallOf(SideId side) => side == SideId.Neutral ? EntityId.None : _firstCalls[IndexOf(side)];

    internal void SetFirstCall(SideId side, EntityId building) => _firstCalls[IndexOf(side)] = building;

    /// <summary>The HQ or Depot that <paramref name="unit"/> hauls for; none when it doesn't.</summary>
    internal EntityId DepotOfHauler(EntityId unit) => _haulers.GetValueOrDefault(unit);

    internal void SetHauler(EntityId unit, EntityId depot) => _haulers[unit] = depot;

    /// <summary>True when somebody hauls for <paramref name="depot"/>.</summary>
    internal bool HasHaulers(EntityId depot)
    {
        foreach (EntityId place in _haulers.Values)
        {
            if (place == depot)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The haulers of <paramref name="depot"/> in entity-id order.</summary>
    internal List<EntityId> HaulersOf(EntityId depot)
    {
        List<EntityId> haulers = [];
        foreach ((EntityId unit, EntityId place) in _haulers)
        {
            if (place == depot)
            {
                haulers.Add(unit);
            }
        }

        return haulers;
    }

    /// <summary>The HQ or Depot of <paramref name="side"/> in whose circle <paramref name="position"/> lies (<see cref="DepotCircles.Serving"/>); null without one.</summary>
    internal BuildingStores? DepotServing(SideId side, Vector3 position)
    {
        List<BuildingStores> depots = [];
        List<Vector3> places = [];
        foreach (Circle circle in Circles)
        {
            if (circle.Depot.Side == side)
            {
                depots.Add(circle.Depot);
                places.Add(circle.Depot.Position);
            }
        }

        int serving = DepotCircles.Serving(places, position, _depotReach);
        return serving < 0 ? null : depots[serving];
    }

    /// <summary>
    /// What a hauler of <paramref name="circle"/> should carry next, not reserved yet; null when nothing needs carrying or nobody can.
    /// First what the building with First call lacks, then the nearest crate on the ground, which will be gone soon, then for a Depot at the front what fighters need (<see cref="FrontNeeds"/>), then what mends a broken Cart, then what people live by while there is little of it, then the emptiest In-tray or
    /// bill, then the fullest Out-tray, then what an In-tray no longer takes, and last the waste and the food in the Depot. What a building lacks comes from the
    /// Depot, or straight from an Out-tray, a heap or a Granary in the circle when the Depot has none; waste goes to a heap and food to a Granary as long as one has room,
    /// everything else to the Depot. Of equal jobs the one nearest the Depot comes first. What is on its way counts as there.
    /// </summary>
    /// <param name="crates">The crates in the circle its Side sees.</param>
    /// <param name="isOpen">Whether Goods can be brought to a building and fetched from it now.</param>
    /// <param name="front">What fighters need, when the Depot is at the front; everything else then gets only the rest of its room.</param>
    /// <param name="lines">The lines of the match, some of which end here (<see cref="RoomsToBring"/>).</param>
    /// <param name="mends">How much of a Good a building has to have to mend a Cart that is broken now.</param>
    /// <param name="lacksRoad">Whether nothing may be carried between two buildings because no road joins them.</param>
    /// <param name="keptAtHub">How much of a Good stays in the Depot itself, for its Side or for the Carts that fetch it there.</param>
    /// <param name="livesBy">Whether the people of the Side eat a Good or are cared for with it.</param>
    internal Haul? NextJob(EntityId carrier, Circle circle, IReadOnlyList<GroundPile> crates, LocalStoresRecord rules, FrontNeeds? front, IReadOnlyList<CartLine> lines, Func<EntityId, int, int> mends, long tick, Func<EntityId, bool> isOpen, Func<EntityId, EntityId, bool> lacksRoad, Func<DefinitionId, int> keptAtHub, Func<DefinitionId, bool> livesBy)
    {
        GoodsStore hub = circle.Depot.Depot!;
        int[] hubRooms = RoomsToBring(circle, rules, lines);
        int mostOfTheRest = front == null ? int.MaxValue : RoomForTheRest(hub, front);
        EntityId firstCall = FirstCallOf(circle.Depot.Side);
        (JobRank Rank, float Order) best = (JobRank.None, 0f);
        (EntityId From, EntityId To, int Good) job = default;
        // The HQ itself lacks what its Bill asks for: haulers bring it from its own store too, so it stands in its own line.
        foreach (BuildingStores at in circle.Depot.Bill == null ? circle.Served : [circle.Depot, .. circle.Served])
        {
            if (tick < at.UnreachableUntil || !isOpen(at.Building))
            {
                continue;
            }

            if (at.Taker is GoodsStore taker)
            {
                for (int good = 0; good < _goods.Length; good++)
                {
                    JobRank rank = at.Building == firstCall ? JobRank.FirstCall : JobRank.EmptyTray;
                    int room = taker.RoomFor(good);
                    if (room <= 0)
                    {
                        continue;
                    }

                    // Without its Carts a colony doesn't get what the others lack, so a scarce Good goes there first.
                    if (rank > JobRank.Mending && taker.Held(good) + taker.Coming(good) < mends(at.Building, good))
                    {
                        rank = JobRank.Mending;
                    }

                    float filled = 1f - (room / (float)taker.LimitOf(good));
                    if (Beats((rank, filled), best) && SourceIn(circle, at, good, tick, isOpen, lacksRoad) is BuildingStores source)
                    {
                        // A walk with one plank to a tray that is nearly full would keep hands from the rest.
                        bool isWorthIt = rank < JobRank.EmptyTray || taker.IsSpokenFor || filled < rules.LowTrayShare
                            || SimMath.Min(room, FetchableAt(source.Building, _goods[good])) >= rules.HandLoad;
                        (best, job) = isWorthIt ? ((rank, filled), (source.Building, at.Building, good)) : (best, job);
                    }
                }
            }

            if (at == circle.Depot || best.Rank < JobRank.ToLiveBy)
            {
                continue;
            }

            bool reachesHub = !lacksRoad(at.Building, circle.Depot.Building);

            for (int good = 0; good < _goods.Length; good++)
            {
                bool hasHubRoom = reachesHub && SimMath.Min(hubRooms[good], mostOfTheRest) > 0 && front?.Has(_goods[good]) != true;

                // Fullest first, so the order counts down.
                if (at.OutTray is GoodsStore full && full.Fetchable(good) > 0
                    && (ClearingRank(good), -full.Fetchable(good) / (float)SimMath.Max(1, full.LimitOf(good))) is var clearing && Beats(clearing, best))
                {
                    EntityId to = KeeperFor(circle, at, good, tick, isOpen, lacksRoad);
                    to = !to.IsNone && hasHubRoom && !_isWaste[good] && hub.Held(good) + hub.Coming(good) < keptAtHub(_goods[good]) ? EntityId.None : to;
                    if (!to.IsNone || hasHubRoom)
                    {
                        (best, job) = (clearing, (at.Building, to.IsNone ? circle.Depot.Building : to, good));
                    }
                }
                else if (hasHubRoom && at.InTray?.Fetchable(good) > 0 && Beats((JobRank.Leftover, 0f), best) && at.OutTray?.Fetchable(good) is null or 0)
                {
                    (best, job) = ((JobRank.Leftover, 0f), (at.Building, circle.Depot.Building, good));
                }
            }
        }

        if (best.Rank > JobRank.Crate && NearestCrate(circle, crates) is GroundPile crate)
        {
            int lies = crate.Amount - PromisedOf(crate.Id, circle.Depot.Side);
            return new Haul(carrier, crate.Good, SimMath.Min(rules.HandLoad, lies), crate.Id, StoreRole.Ground, circle.Depot.Building, default);
        }

        if (best.Rank > JobRank.Supply && front != null && NextSupply(circle, front, rules, tick, isOpen, lacksRoad) is var (from, supply, amount))
        {
            return new Haul(carrier, _goods[supply], amount, from, default, circle.Depot.Building, default);
        }

        for (int good = 0; best.Rank == JobRank.None && good < _goods.Length; good++)
        {
            if (hub.Fetchable(good) > 0 && front?.Has(_goods[good]) != true && KeeperFor(circle, circle.Depot, good, tick, isOpen, lacksRoad) is { IsNone: false } keeper
                && (_isWaste[good] || hub.Fetchable(good) > keptAtHub(_goods[good])))
            {
                (best, job) = ((JobRank.ToKeep, 0f), (circle.Depot.Building, keeper, good));
            }
        }

        return best.Rank == JobRank.None ? null : new Haul(carrier, _goods[job.Good], rules.HandLoad, job.From, default, job.To, default);

        // With more trays than hands, the one farthest away would never be cleared, and people would starve beside their food.
        JobRank ClearingRank(int good) =>
            livesBy(_goods[good]) && HeldToLiveBy(circle, good) < rules.RoomPerGood / 2 ? JobRank.ToLiveBy : JobRank.FullTray;
    }

    /// <summary>How much of <paramref name="good"/> the Depot and the Granaries of <paramref name="circle"/> hold, with what is on its way there.</summary>
    private static int HeldToLiveBy(Circle circle, int good)
    {
        int held = circle.Depot.Depot!.Held(good) + circle.Depot.Depot.Coming(good);
        foreach (BuildingStores each in circle.Served)
        {
            held += each.Larder is GoodsStore larder ? larder.Held(good) + larder.Coming(good) : 0;
        }

        return held;
    }

    /// <summary>The crate nearest to the Depot that it has room for and that isn't promised to its Side's haulers already; null without one.</summary>
    private GroundPile? NearestCrate(Circle circle, IReadOnlyList<GroundPile> crates)
    {
        GroundPile? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (GroundPile crate in crates)
        {
            float distance = FlatDistanceSquared(crate.Position, circle.Depot.Position);
            if (distance < closest && circle.Depot.Depot!.RoomFor(IndexOf(crate.Good)) > 0 && crate.Amount > PromisedOf(crate.Id, circle.Depot.Side))
            {
                (nearest, closest) = (crate, distance);
            }
        }

        return nearest;
    }

    /// <summary>True when a heap in the circle of <paramref name="depot"/> takes <paramref name="good"/>.</summary>
    internal bool HasHeapFor(EntityId depot, int good) =>
        Circles.Find(circle => circle.Depot.Building == depot)?.Served.Exists(each => each.Heap?.RoomFor(good) > 0) == true;

    /// <summary>The heap or Granary in <paramref name="circle"/> nearest to its Depot that takes <paramref name="good"/> from <paramref name="source"/>; none without one.</summary>
    private static EntityId KeeperFor(Circle circle, BuildingStores source, int good, long tick, Func<EntityId, bool> isOpen, Func<EntityId, EntityId, bool> lacksRoad)
    {
        foreach (BuildingStores each in circle.Served)
        {
            if ((each.Heap ?? each.Larder)?.RoomFor(good) > 0 && tick >= each.UnreachableUntil && isOpen(each.Building) && !lacksRoad(source.Building, each.Building))
            {
                return each.Building;
            }
        }

        return EntityId.None;
    }

    private static bool Beats((JobRank Rank, float Order) job, (JobRank Rank, float Order) best) =>
        job.Rank < best.Rank || (job.Rank == best.Rank && job.Order < best.Order);

    /// <summary>Where in <paramref name="circle"/> a hauler gets <paramref name="good"/> for <paramref name="taker"/>: its Depot, else the Out-tray with the most, else the heap or Granary with the most; null when there is none that may be carried from there.</summary>
    private static BuildingStores? SourceIn(Circle circle, BuildingStores taker, int good, long tick, Func<EntityId, bool> isOpen, Func<EntityId, EntityId, bool> lacksRoad)
    {
        if (circle.Depot.Depot!.Fetchable(good) > 0 && !lacksRoad(circle.Depot.Building, taker.Building))
        {
            return circle.Depot;
        }

        BuildingStores? richest = null;
        (bool IsTray, int Amount) most = default;
        foreach (BuildingStores each in circle.Served)
        {
            (bool IsTray, int Amount) has = (each.OutTray != null, (each.OutTray ?? each.Heap ?? each.Larder)?.Fetchable(good) ?? 0);
            if (each != taker && has.Amount > 0 && has.CompareTo(most) > 0 && tick >= each.UnreachableUntil && isOpen(each.Building)
                && !lacksRoad(each.Building, taker.Building))
            {
                (richest, most) = (each, has);
            }
        }

        return richest;
    }

    private void ForgetCircles() => _circles = null;

    private List<Circle> DrawCircles()
    {
        // DepotServing reads the circles while they are drawn, so they are there, still empty, before anything is sorted into them.
        List<Circle> circles = [];
        foreach (BuildingStores each in _buildings)
        {
            if (each.Depot != null)
            {
                circles.Add(new Circle(each, []));
            }
        }

        _circles = circles;
        _circleOf.Clear();
        foreach (BuildingStores each in _buildings)
        {
            if (each.Depot == null && DepotServing(each.Side, each.Position) is BuildingStores depot)
            {
                Circle circle = circles.Find(drawn => drawn.Depot == depot)!;
                circle.Served.Add(each);
                _circleOf.Add(each.Building, circle);
            }
        }

        foreach (Circle circle in circles)
        {
            circle.Served.Sort((a, b) =>
            {
                int byDistance = FlatDistanceSquared(a.Position, circle.Depot.Position).CompareTo(FlatDistanceSquared(b.Position, circle.Depot.Position));
                return byDistance != 0 ? byDistance : a.Building.CompareTo(b.Building);
            });
        }

        return circles;
    }

    /// <summary><paramref name="depot"/> is gone: its haulers work for nobody. One on its way between two other buildings still finishes that trip.</summary>
    private void LetHaulersGo(EntityId depot)
    {
        foreach (EntityId unit in HaulersOf(depot))
        {
            _haulers.Remove(unit);
        }
    }

    private void WalkHaulers(IStateWalker walker)
    {
        List<KeyValuePair<EntityId, EntityId>> haulers = [.. _haulers];
        int count = haulers.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _haulers.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            (EntityId unit, EntityId depot) = walker.IsReading ? default : haulers[i];
            unit = WalkId(walker, unit);
            depot = WalkId(walker, depot);
            _haulers[unit] = depot;
        }

        for (int i = 0; i < _firstCalls.Length; i++)
        {
            _firstCalls[i] = WalkId(walker, _firstCalls[i]);
        }
    }
}
