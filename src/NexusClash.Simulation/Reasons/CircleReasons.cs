using System.Collections.Generic;
using System.Collections.Immutable;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Reasons;

/// <summary>Whether haulers would carry the Good at all: only within one Depot's circle.</summary>
internal static class CircleReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        ReasonRule.OfGood(QuestionKind.NotCarried, BeingFetched),
        new(QuestionKind.NotCarried, InNoCircle),
        new(QuestionKind.NotCarried, BetweenCircles),
    ];

    /// <summary>The HQ or Depot that serves <paramref name="building"/>, or that it is itself; null in no circle.</summary>
    public static BuildingStores? DepotOf(ReasonSearch search, EntityId building) =>
        search.Stores.At(building) is { Depot: not null } depot ? depot : search.Stores.CircleOf(building)?.Depot;

    /// <summary>One idle Worker carries it there, whatever the circles; null when there is none, nothing takes it or no road leads there.</summary>
    public static MatchOrder? CarryByHand(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.From) is not { } from || question.At.IsNone || search.Match.LacksRoad(search.Side, question.From, question.At))
        {
            return null;
        }

        EntityId worker = search.NearestIdle(from.Position, ReasonSearch.IsWorker);
        return worker.IsNone ? null : MatchOrder.Carry(search.Side, [worker], question.At, question.From, question.Good);
    }

    private static Answer? BeingFetched(ReasonSearch search, Question question, DefinitionId good) =>
        search.Stores.At(question.From)?.OutTray?.Leaving(search.Stores.IndexOf(good)) is int leaving and > 0
            ? new Answer(new ReasonStep(ReasonKind.BeingFetched, question.From) { Good = question.Good, Amount = leaving }, Weight: StandstillWeight.Passing)
            : null;

    private static Answer? InNoCircle(ReasonSearch search, Question question)
    {
        EntityId outside = DepotOf(search, question.From) == null ? question.From
            : !question.At.IsNone && DepotOf(search, question.At) == null ? question.At
            : EntityId.None;
        return outside.IsNone ? null : new Answer(new ReasonStep(ReasonKind.InNoCircle, outside)) { Helps = [CarryByHand(search, question)] };
    }

    private static Answer? BetweenCircles(ReasonSearch search, Question question)
    {
        return DepotOf(search, question.From) is not BuildingStores from || DepotOf(search, question.At) is not BuildingStores to || from == to ? null
            : new Answer(new ReasonStep(ReasonKind.BetweenCircles, from.Building) { Other = to.Building, Good = question.Good }) { Helps = [CarryByHand(search, question)] };
    }
}
