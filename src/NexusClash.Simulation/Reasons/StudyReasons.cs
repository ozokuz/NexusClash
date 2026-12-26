using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why nobody learns anything in a building made for it. That it lacks people, power or a Good is asked of any building.</summary>
internal static class StudyReasons
{
    /// <summary>After what stops its crew.</summary>
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, NothingToStudy)];

    /// <summary>Its player hasn't said what comes next. Nothing is wrong once there is no more to learn.</summary>
    private static Answer? NothingToStudy(ReasonSearch search, Question question) =>
        search.BuildingAt(question.At) is { IsOperational: true } building && search.Match.IsStudyBuilding(building) && search.Match.StudyAt(building) == null
            && search.Match.ResearchOf(building.Side) is SideResearch research && !search.Match.ShownTo(building.Side).Except(research.Known).IsEmpty
            ? new Answer(new ReasonStep(ReasonKind.NothingToStudy, building.Id), Weight: StandstillWeight.Mild)
            : null;
}
