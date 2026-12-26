using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A Hoard as a viewer knows it: everyone knows its level, only the Side itself and Spectators what is in it.</summary>
public static partial class Observer
{
    private static RuleStateView HoardState(Match match, SideId side, SideId? viewer, HoardRecord hoard, bool withStored)
    {
        int stored = match.HoardOf(side);
        int level = hoard.LevelOf(stored);
        RuleMeasure reached = new(HoardStatus.Level, level, hoard.MaxLevel);
        RuleMeasure toNext = new(HoardStatus.Stored, stored, SimMath.Min(level + 1, hoard.MaxLevel) * hoard.WeightPerLevel);
        EntityId hq = match.StartingHqOf(side);
        return new RuleStateView(HoardRecord.Rule, HoardStatus.Hoard)
        {
            Measures = withStored ? [reached, toNext] : [reached],
            ShownAt = viewer is SideId by && !match.Fog.HasDiscovered(by, hq) ? EntityId.None : hq,
        };
    }
}
