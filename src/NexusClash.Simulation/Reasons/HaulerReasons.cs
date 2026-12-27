using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why the haulers of a Depot leave the Good where it is. Both ends are in its circle.</summary>
internal static class HaulerReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        ReasonRule.OfGood(QuestionKind.NotCarried, DepotFull),
        OfDepot(NoHaulersWanted),
        OfDepot(HaulersInside),
        OfDepot(NoHaulers),
        new(QuestionKind.NotCarried, NoWayThere),
        OfDepot(HaulersBusy),
        ReasonRule.OfGood(QuestionKind.NotCarried, WaitsForLoad),
        OfDepot(HaulerComes),
    ];

    private static Answer? DepotFull(ReasonSearch search, Question question, DefinitionId good) =>
        !search.Stores.HasHeapFor(question.At, search.Stores.IndexOf(good))
            ? FrontShareFull(search, question.At, good) ?? NoRoomFor(search, question.At, good)
            : null;

    /// <summary>A Depot at the front that has room, but whose haulers bring it no more <paramref name="good"/>, as it has its share there.</summary>
    private static Answer? FrontShareFull(ReasonSearch search, EntityId at, DefinitionId good)
    {
        if (search.Stores.Circles.Find(each => each.Depot.Building == at) is not LocalStores.Circle { Hub: { FreeRoom: > 0 } store, Depot: BuildingStores depot } circle
            || search.Match.FrontNeedsOf(depot) is not LocalStores.FrontNeeds needs || search.Match.RoomForHaulers(circle, good) > 0)
        {
            return null;
        }

        // It may keep its room for other Goods that come there too, as any Depot does: then it would take no more away from the front either.
        return search.Match.RoomToBring(at, good) > 0 && search.Stores.ShareOf(store, needs, good) is { Left: 0 } share
            ? new Answer(new ReasonStep(ReasonKind.FrontShareFull, at) { Good = good, Amount = share.There, OutOf = share.Most }) { Helps = [MatchOrder.SetFront(search.Side, at, false)] }
            : null;
    }

    /// <summary>Why nobody brings <paramref name="good"/> to the HQ or Depot <paramref name="at"/> by himself; null when there is room for it, and for any other building.</summary>
    internal static Answer? NoRoomFor(ReasonSearch search, EntityId at, DefinitionId good)
    {
        if (search.Stores.At(at)?.Depot is not GoodsStore store || search.Match.RoomToBring(at, good) > 0)
        {
            return null;
        }

        return store.FreeRoom <= 0
            ? new Answer(new ReasonStep(ReasonKind.DepotFull, at) { Amount = store.TotalHeld(), OutOf = store.Room })
            : new Answer(new ReasonStep(ReasonKind.EnoughThere, at) { Good = good, Amount = store.Held(search.Stores.IndexOf(good)) }, Weight: StandstillWeight.Mild);
    }

    private static Answer? NoHaulersWanted(ReasonSearch search, Question question, BuildingStores depot)
    {
        return depot.Haulers > 0 ? null : new Answer(new ReasonStep(ReasonKind.NoHaulersWanted, depot.Building)) { Helps = depot.Sharing != null ? [] : [OneMore(search, depot)] };
    }

    private static Answer? HaulersInside(ReasonSearch search, Question question, BuildingStores depot) =>
        search.Match.IsBellOn(search.Side) && !search.Stores.HasHaulers(depot.Building)
            ? new Answer(new ReasonStep(ReasonKind.WaitsOutStorm, depot.Building), Weight: StandstillWeight.Passing)
            : null;

    private static Answer? NoHaulers(ReasonSearch search, Question question, BuildingStores depot)
    {
        if (search.Stores.HasHaulers(depot.Building))
        {
            return null;
        }

        // Whoever stands idle in the circle is taken by itself, so only one from outside helps.
        float reach = search.Stores.Rules.DepotReach;
        EntityId worker = search.NearestIdle(depot.Position, unit => ReasonSearch.IsWorker(unit) && !search.Match.IsHauler(unit.Id) && UnitMover.FlatDistance(unit.Position, depot.Position) > reach);
        return new Answer(new ReasonStep(ReasonKind.NoHaulers, depot.Building) { Amount = depot.Haulers })
        {
            Helps = [worker.IsNone || SpotBeside(search, depot, worker) is not System.Numerics.Vector3 spot ? null : MatchOrder.GroupMove(MatchOrderKind.Move, search.Side, [worker], spot, 0f, 0.4f)],
        };
    }

    private static Answer? NoWayThere(ReasonSearch search, Question question)
    {
        foreach (EntityId end in new[] { question.From, question.At })
        {
            if (search.Stores.At(end) is BuildingStores at && search.Match.Tick < at.UnreachableUntil)
            {
                return new Answer(new ReasonStep(ReasonKind.NoWayThere, end));
            }
        }

        return null;
    }

    private static Answer? HaulersBusy(ReasonSearch search, Question question, BuildingStores depot)
    {
        List<EntityId> haulers = search.Stores.HaulersOf(depot.Building);
        EntityId? goal = null;
        foreach (EntityId hauler in haulers)
        {
            if (search.Stores.HaulOf(hauler) is not Haul haul)
            {
                return null;
            }

            goal = goal is EntityId same && same != haul.To ? EntityId.None : haul.To;
        }

        return new Answer(new ReasonStep(ReasonKind.HaulersBusy, depot.Building) { Amount = haulers.Count, Other = goal ?? EntityId.None })
        {
            Helps = [OneMore(search, depot), FirstCall(search, question)],
        };
    }

    private static Answer? WaitsForLoad(ReasonSearch search, Question question, DefinitionId wanted)
    {
        LocalStores stores = search.Stores;
        int good = stores.IndexOf(wanted);
        if (stores.At(question.At)?.InTray is not GoodsStore tray || stores.FirstCallOf(search.Side) == question.At || tray.LimitOf(good) <= 0)
        {
            return null;
        }

        int fetchable = stores.FetchableAt(question.From, wanted);
        return stores.IsWorthTheWalk(tray, good, fetchable)
            ? null
            : new Answer(new ReasonStep(ReasonKind.WaitsForLoad, question.From) { Good = question.Good, Amount = fetchable }) { Helps = [FirstCall(search, question)] };
    }

    private static Answer? HaulerComes(ReasonSearch search, Question question, BuildingStores depot) =>
        new Answer(new ReasonStep(ReasonKind.HaulerComes, depot.Building) { Good = question.Good }, Weight: StandstillWeight.Passing);

    /// <summary>A rule about the Depot whose haulers would fetch it, which it is handed.</summary>
    private static ReasonRule OfDepot(Func<ReasonSearch, Question, BuildingStores, Answer?> find) => new(QuestionKind.NotCarried,
        (search, question) => CircleReasons.DepotOf(search, question.From) is BuildingStores depot ? find(search, question, depot) : null);

    private static MatchOrder? OneMore(ReasonSearch search, BuildingStores depot) =>
        depot.Haulers < search.Stores.Rules.MaxHaulers ? MatchOrder.SetHaulers(search.Side, depot.Building, depot.Haulers + 1) : null;

    private static MatchOrder? FirstCall(ReasonSearch search, Question question) =>
        search.Stores.At(question.At) is { Depot: null } && search.Stores.FirstCallOf(search.Side) != question.At ? MatchOrder.SetFirstCall(search.Side, question.At, true) : null;

    /// <summary>A place in front of the Depot on the side <paramref name="worker"/> comes from.</summary>
    private static System.Numerics.Vector3? SpotBeside(ReasonSearch search, BuildingStores depot, EntityId worker)
    {
        if (search.BuildingAt(depot.Building) is not BuildingState building || !search.Match.TryGetUnit(worker, out UnitState unit))
        {
            return null;
        }

        System.Numerics.Vector3 way = unit.Position - depot.Position;
        float half = (SimMath.Max(building.Footprint.X, building.Footprint.Y) * 0.5f) + 1.5f;
        return depot.Position + (SimMath.Normalize(way with { Y = 0f }) * half * SimMath.Sqrt(2f));
    }
}
