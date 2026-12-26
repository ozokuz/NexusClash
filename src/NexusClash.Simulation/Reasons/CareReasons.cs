using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why Units get slower and stop: the Goods that are used on them (<see cref="NeedKind.Care"/>) don't get to them. Asked of the HQ, like meals.</summary>
internal static class CareReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, NoCare)];

    private static Answer? NoCare(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsStanding: true } hq || !search.Match.IsHq(hq)
            || search.Match.CareOf(hq.Side) is not NeedRecord need || search.Match.NeedOf(hq.Side, NeedKind.Care) is not NeedState { Missing: > 0 } state || !Match.IsMissing(need, state))
        {
            return null;
        }

        DefinitionId good = need.Choices[0].Good;
        BuildingState? place = null;
        foreach (BuildingState building in search.Match.Buildings)
        {
            place ??= building.Side == hq.Side && building.IsOperational && search.Match.Definitions.GetBuilding(building.Definition).CareBatch > 0 ? building : null;
        }

        ReasonStep step = new(ReasonKind.NoCare, hq.Id) { Good = good, Amount = state.Missing, OutOf = state.Want, Other = place?.Id ?? EntityId.None };
        return new Answer(step, place == null || search.Stores.At(place.Id)?.InTray?.Held(search.Stores.IndexOf(good)) > 0 ? null : new Question(QuestionKind.Lacks, place.Id, good));
    }
}
