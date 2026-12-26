using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of the Tiers of a Side.</summary>
public static partial class Observer
{
    private static SideTierView? TierViewOf(Match match, SideId side, bool mine)
    {
        if (match.TierStateOf(side) is not SideTier state)
        {
            return null;
        }

        return new SideTierView(mine ? state.Tier : state.Heard)
        {
            ClosedSeconds = state.TicksClosed * TickRate.TickSeconds,
            ClosedAt = state.IsClosed && match.TryGetBuilding(state.Hq, out BuildingState hq) ? hq.Position : null,
            Learned = mine ? match.LearnedBy(side) : [],
            Upgrade = mine ? TierUpgradeOf(match, side, state) : null,
        };
    }

    private static TierUpgradeView TierUpgradeOf(Match match, SideId side, SideTier state)
    {
        TierRecord? next = match.NextTierOf(side);
        List<int> choices = [];
        for (int line = 0; line < (next?.Bill.Count ?? 0); line++)
        {
            choices.Add(state.ChoiceOf(line));
        }

        List<TierNeedView> needs = [];
        foreach (TierNeedRecord need in next == null ? [] : Match.NeedsOf(next))
        {
            // What isn't asked for in this match leaves no trace.
            if (match.ProvidedFor(side, need) is int provided)
            {
                needs.Add(new TierNeedView(need.Kind, match.WantedFor(side, need), provided, match.IsMet(side, need)));
            }
        }

        return new TierUpgradeView(state.Hq, state.IsUpgrading, [.. choices], [.. needs]);
    }
}
