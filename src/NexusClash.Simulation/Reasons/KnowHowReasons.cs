using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why buildings stand still that work in a way research opened.</summary>
internal static class KnowHowReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, FallsIn), new(QuestionKind.StandsStill, FaultyPattern), new(QuestionKind.StandsStill, CrewNextDoor)];

    /// <summary>Whatever else it lacks, this is what it is lost by.</summary>
    private static Answer? FallsIn(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is BuildingState pit && search.Match.SecondsToFallIn(pit) is int left
            && search.Match.Definitions.GetBuilding(pit.Definition).KnowHow?.Pit?.Props is DefinitionId props
            ? new Answer(new ReasonStep(ReasonKind.FallsIn, pit.Id) { Good = props, Amount = left }, new Question(QuestionKind.Lacks, pit.Id, props))
            : null;

    /// <summary>Whoever repairs the one with the fault sets all of them going again.</summary>
    private static Answer? FaultyPattern(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true, KnowHow.FaultAt: { IsNone: false } fault } building
            ? new Answer(new ReasonStep(ReasonKind.FaultyPattern, building.Id) { Other = fault })
            : null;

    /// <summary>The player wanted it so, and the crew comes as soon as it has nothing to do over there.</summary>
    private static Answer? CrewNextDoor(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true, KnowHow: { RestsForPartner: true } tie } building
            ? new Answer(new ReasonStep(ReasonKind.CrewNextDoor, building.Id) { Other = tie.Partner }, Weight: StandstillWeight.Passing)
            : null;
}
