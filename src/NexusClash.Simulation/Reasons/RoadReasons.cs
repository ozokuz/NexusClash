using System.Collections.Immutable;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Reasons;

/// <summary>Whether roads let anybody carry the Good, for a Faction that carries on roads only.</summary>
internal static class RoadReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.NotCarried, NoRoad)];

    /// <summary>It offers no Order: where a road goes is the player's to choose.</summary>
    private static Answer? NoRoad(ReasonSearch search, Question question) =>
        search.Match.LacksRoad(search.Side, question.From, question.At) ? new Answer(new ReasonStep(ReasonKind.NoRoad, question.From) { Other = question.At }) : null;
}
