using System.Collections.Immutable;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why nobody comes to an HQ and its people work slowly: they have nothing to eat, or soon won't have.</summary>
internal static class FoodReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } =
    [
        new(QuestionKind.StandsStill, NoFood),
        ReasonRule.OfGood(QuestionKind.Unfed, SupplyReasons.OnItsWay),
        ReasonRule.OfGood(QuestionKind.Unfed, SupplyReasons.LiesElsewhere),
        ReasonRule.OfGood(QuestionKind.Unfed, SupplyReasons.MadeSomewhere),
        ReasonRule.OfGood(QuestionKind.Unfed, SupplyReasons.NoStation),
        new(QuestionKind.Unfed, SupplyReasons.NobodyMakes),
    ];

    private static Answer? NoFood(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsStanding: true } hq || !search.Match.IsHq(hq)
            || search.Match.FoodOf(hq.Side) is not FoodState food || food.Seconds >= search.Match.Mode.People!.LowFoodSeconds || food.Eaters == 0)
        {
            return null;
        }

        return new Answer(new ReasonStep(ReasonKind.NoFood, hq.Id) { Amount = food.Seconds }, BehindIt(search, hq.Id)) { IsUrgent = food.Meals == 0 };
    }

    /// <summary>Of all it eats, asks about the first that there is some of or that a building of the Side makes; about the best when there is none.</summary>
    private static Question? BehindIt(ReasonSearch search, EntityId hq)
    {
        Question? best = null;
        foreach (GoodAmount choice in search.Match.FactionOf(search.Side).NeedFor(NeedKind.Food)!.Choices)
        {
            Question about = new(QuestionKind.Unfed, hq, choice.Good);
            if (search.AnswerTo(about) is { Step.Kind: not (ReasonKind.NoStation or ReasonKind.NobodyMakes) })
            {
                return about;
            }

            best ??= about;
        }

        return best;
    }
}
