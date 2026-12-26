using System.Collections.Generic;
using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Reasons;

/// <summary>Why an HQ with a Bill on it doesn't grow yet.</summary>
internal static class TierReasons
{
    public static ImmutableArray<ReasonRule> Rules { get; } = [new(QuestionKind.StandsStill, BillLacks)];

    private static Answer? BillLacks(ReasonSearch search, Question question)
    {
        if (search.BuildingAt(question.At) is not { IsStanding: true } hq || search.Match.TierStateOf(hq.Side) is not SideTier { IsUpgrading: true } state
            || state.Hq != hq.Id || search.Stores.At(hq.Id)?.Bill is not GoodsStore bill)
        {
            return null;
        }

        List<GoodAmount> missing = [];
        foreach (GoodAmount due in search.Match.DueFor(hq.Side))
        {
            missing.Add(new GoodAmount(due.Good, due.Amount - bill.Held(search.Stores.IndexOf(due.Good))));
        }

        return WorkReasons.Lacking(search, hq, [.. missing], ReasonKind.BillLacks);
    }
}
