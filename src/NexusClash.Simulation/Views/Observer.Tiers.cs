using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tiers;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of the Tiers of a Side.</summary>
public static partial class Observer
{
    private static SideTierView? TierViewOf(Match match, SideId side, bool mine, SideId? viewer)
    {
        if (match.TierStateOf(side) is not SideTier state)
        {
            return null;
        }

        SideTier? grown = match.ColonyOf(side)?.Growth;
        bool knowsColony = mine || grown is not { IsClosed: true } || viewer is not SideId rival || match.Fog.HasDiscovered(rival, grown.Hq);
        return TierViewOf(match, state, mine ? state.Tier : state.Heard, mine ? TierUpgradeOf(match, side, state, null) : null) with
        {
            Learned = mine ? match.TaughtTo(side) : [],
            Colony = match.ColonyOf(side) is ColonyState colony
                ? (TierViewOf(match, colony.Growth, colony.Growth.Tier, mine ? TierUpgradeOf(match, side, colony.Growth, match.LifeAt(colony)) : null) is var seen && knowsColony ? seen : seen with { ClosedAt = null }) with
                {
                    OpenHere = mine && colony.Open is int open ? match.RightsOf(side).Research![open].Id : null,
                }
                : null,
        };
    }

    private static SideTierView TierViewOf(Match match, SideTier state, int tier, TierUpgradeView? upgrade) =>
        new(tier)
        {
            ClosedSeconds = state.TicksClosed * TickRate.TickSeconds,
            ClosedAt = state.IsClosed && match.TryGetBuilding(state.Hq, out BuildingState hq) ? hq.Position : null,
            Upgrade = upgrade,
        };

    private static TierUpgradeView TierUpgradeOf(Match match, SideId side, SideTier state, ColonyLife? colony)
    {
        TierRecord? next = match.NextTierOf(side, state);
        List<int> choices = [];
        for (int line = 0; line < (next?.Bill.Count ?? 0); line++)
        {
            choices.Add(state.ChoiceOf(line));
        }

        List<TierNeedView> needs = [];
        foreach (TierNeedRecord need in next == null ? [] : Match.NeedsOf(next))
        {
            // What isn't asked for in this match leaves no trace.
            if (match.StandingOn(side, need, colony) is NeedState standing)
            {
                needs.Add(new TierNeedView(need.Kind, standing.Want, standing.Have, standing.Missing == 0));
            }
        }

        return new TierUpgradeView(state.Hq, state.IsUpgrading, [.. choices], [.. needs]);
    }
}
