using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why buildings stand still that work in a way research opened.</summary>
internal static class KnowHowReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, CrewNextDoor)];

    /// <summary>The player wanted it so, and the crew comes as soon as it has nothing to do over there.</summary>
    private static Answer? CrewNextDoor(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true, KnowHow: { RestsForPartner: true } tie } building
            ? new Answer(new ReasonStep(ReasonKind.CrewNextDoor, building.Id) { Other = tie.Partner }, Weight: StandstillWeight.Passing)
            : null;
}
