using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Reasons;

/// <summary>Where the Good is that a building lacks: on its way, at another building, or not made yet, and by whom it would be.</summary>
internal static class SupplyReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        ReasonRule.OfGood(QuestionKind.Lacks, OnItsWay),
        ReasonRule.OfGood(QuestionKind.Lacks, LiesElsewhere),
        ReasonRule.OfGood(QuestionKind.Lacks, MadeSomewhere),
        ReasonRule.OfGood(QuestionKind.Lacks, NoStation),
        new(QuestionKind.Lacks, NobodyMakes),
    ];

    /// <summary>The Deposit of <paramref name="good"/> nearest to <paramref name="place"/> that the Team found and that had something left when it last saw it; none without one.</summary>
    public static EntityId NearestKnownDeposit(ReasonSearch search, Vector3 place, DefinitionId good)
    {
        EntityId nearest = EntityId.None;
        float closest = float.PositiveInfinity;
        Fog.TeamFog? fog = search.Match.Fog.Enabled ? search.Match.Fog.TeamOf(search.Side) : null;
        foreach (DepositState deposit in search.Match.Deposits)
        {
            bool isKnown = deposit.Good == good && deposit.IsForStations
                && (fog == null ? !deposit.IsDepleted : fog.HasDiscoveredDeposit(deposit.Id) && (!fog.TryGetLastSeenYield(deposit.Id, out int seen) || seen > 0));
            if (isKnown && UnitMover.FlatDistance(deposit.Position, place) is float distance && distance < closest)
            {
                (nearest, closest) = (deposit.Id, distance);
            }
        }

        return nearest;
    }

    public static Answer? OnItsWay(ReasonSearch search, Question question, DefinitionId good) =>
        search.Stores.At(question.At) is { } at && (at.Taker ?? at.Depot)?.Coming(search.Stores.IndexOf(good)) is int coming and > 0
            ? new Answer(new ReasonStep(ReasonKind.OnItsWay, question.At) { Good = question.Good, Amount = coming }, Weight: StandstillWeight.Passing)
            : null;

    /// <summary>The store its haulers would fetch it from: its Depot, then the fullest Out-tray or heap in its circle, then the nearest anywhere.</summary>
    public static Answer? LiesElsewhere(ReasonSearch search, Question question, DefinitionId wanted)
    {
        LocalStores stores = search.Stores;
        if (stores.At(question.At) is not BuildingStores taker)
        {
            return null;
        }

        int good = stores.IndexOf(wanted);
        LocalStores.Circle? circle = stores.CircleOf(taker.Building);
        (EntityId Building, int Fetchable)? best = null;
        (int Rank, float Order) lowest = (int.MaxValue, 0f);
        foreach (BuildingStores each in stores.Buildings)
        {
            // Where people eat already, food doesn't lack.
            if (each.Side != taker.Side || (each == taker && taker.Bill == null) || (question.Kind == QuestionKind.Unfed && each.Table != null) || (each.Depot ?? each.OutTray ?? each.Heap ?? each.Larder ?? each.OnShelf) is not GoodsStore store || store.Fetchable(good) <= 0)
            {
                continue;
            }

            (int, float) order = circle != null && each == circle.Depot ? (0, 0f)
                : circle != null && stores.CircleOf(each.Building) == circle ? (1, -store.Fetchable(good))
                : (2, UnitMover.FlatDistance(each.Position, taker.Position));
            if (order.CompareTo(lowest) < 0)
            {
                (best, lowest) = ((each.Building, store.Fetchable(good)), order);
            }
        }

        return best is (EntityId source, int fetchable)
            ? new Answer(
                new ReasonStep(ReasonKind.LiesAt, source) { Good = question.Good, Amount = fetchable },
                new Question(QuestionKind.NotCarried, taker.Building, question.Good, source))
            : null;
    }

    /// <summary>
    /// The building that makes it: the nearest that stands still, since that is where something can be done; else one that works, and last
    /// one this chain has been at already, which closes a circle.
    /// </summary>
    public static Answer? MadeSomewhere(ReasonSearch search, Question question, DefinitionId good)
    {
        if (search.BuildingAt(question.At) is not BuildingState taker)
        {
            return null;
        }

        List<(float Distance, BuildingState Maker)> makers = [];
        foreach (BuildingState building in search.Match.Buildings)
        {
            if (building.Side == search.Side && building is { IsAlive: true, IsDeconstructing: false } && Makes(search, building, good))
            {
                makers.Add((UnitMover.FlatDistance(building.Position, taker.Position), building));
            }
        }

        makers.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Maker.Id.CompareTo(b.Maker.Id));
        BuildingState? works = null;
        BuildingState? visited = null;
        foreach ((_, BuildingState maker) in makers)
        {
            Question behind = new(QuestionKind.StandsStill, maker.Id);
            if (search.HasAsked(behind))
            {
                visited ??= maker;
            }
            else if (search.AnswerTo(behind) != null)
            {
                return new Answer(new ReasonStep(ReasonKind.MadeAt, maker.Id) { Good = good }, behind);
            }
            else
            {
                works ??= maker;
            }
        }

        return works != null ? new Answer(new ReasonStep(ReasonKind.BeingMade, works.Id) { Good = good }, Weight: StandstillWeight.Mild)
            : visited != null ? new Answer(new ReasonStep(ReasonKind.MadeAt, visited.Id) { Good = good }, new Question(QuestionKind.StandsStill, visited.Id))
            : null;
    }

    /// <summary>True when <paramref name="building"/> makes <paramref name="good"/> now, or could once it is built.</summary>
    private static bool Makes(ReasonSearch search, BuildingState building, DefinitionId good)
    {
        if (search.Match.Definitions.GetBuilding(building.Definition).StationGood == good)
        {
            return true;
        }

        if (!building.IsUnderConstruction)
        {
            return search.Match.OutputsOf(building, search.Match.ActiveRecipeOf(building))[good] > 0;
        }

        foreach (FactoryRecipeRecord recipe in search.Match.Definitions.RecipesOf(building.Definition))
        {
            if (recipe.Outputs[good] > 0)
            {
                return true;
            }
        }

        return false;
    }

    public static Answer? NoStation(ReasonSearch search, Question question, DefinitionId good)
    {
        if (search.Match.Definitions.GetGood(good).DepositYield <= 0 || search.BuildingAt(question.At) is not BuildingState taker)
        {
            return null;
        }

        return new Answer(new ReasonStep(ReasonKind.NoStation, NearestKnownDeposit(search, taker.Position, good)) { Good = good });
    }

    public static Answer? NobodyMakes(ReasonSearch search, Question question) =>
        new Answer(new ReasonStep(ReasonKind.NobodyMakes, EntityId.None) { Good = question.Good });
}
