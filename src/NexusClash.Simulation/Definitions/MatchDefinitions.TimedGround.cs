using System;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about ground that opens and closes.</summary>
public sealed partial class MatchDefinitions
{
    private const int MostMasks = 1 << MapGeneration.MapTerrain.MostMarks;

    private void ValidateTimedGround(EnvironmentRecord environment)
    {
        foreach (TimedGroundRecord timed in environment.Modes.Select(mode => mode.TimedGround).Append(environment.TimedGround).OfType<TimedGroundRecord>())
        {
            if (timed.Turns.Count == 0 || timed.Turns.Any(turn => turn.Seconds <= 0 || turn.Closed is < 0 or >= MostMasks)
                || timed is not { WarnSeconds: >= 0, HarmPercent: >= 0 and <= 100, SpareSeconds: >= 0 } || timed.Stilts is { Seconds: < 0 } or { Withstands: <= 0 or >= MostMasks } || timed.Land is { IsSound: false }
                || timed.Keel is { LeansBelowPercent: < 0 or > 100 } || (timed.Keel != null && timed.Land?.Islands == null)
                || timed.Burn is { RenewPercent: < 0 } or { HeatReach: < 0f } or { FlowSeconds: < 0 } or { AlarmSeconds: < 0 } or { Gates: { Seconds: <= 0 } or { Reach: <= 0f } })
            {
                throw new ArgumentException($"The clock of the ground in Environment \"{environment.Id}\" has no turn, or a number that makes no sense.");
            }
        }

        if ((environment.Storm?.Hazards ?? []).Any(hazard => hazard.Flood is FloodRecord flood && (flood.Closed is <= 0 or >= MostMasks || flood.OmenClosed is < 0 or >= MostMasks || flood.LingerSeconds < 0))
            || ((environment.Storm?.Hazards ?? []).Any(hazard => hazard.Flood != null) && environment.TimedGround == null && environment.Modes.All(mode => mode.TimedGround == null)))
        {
            throw new ArgumentException($"A Flood of Environment \"{environment.Id}\" has no ground to close.");
        }
    }

    /// <summary>What stilts cost in <paramref name="world"/>. Checked here, as the definitions of one match keep every Environment but not every Good.</summary>
    private GoodAmounts StiltsOf(EnvironmentRecord? world)
    {
        GoodAmounts cost = world?.TimedGround?.Stilts?.Cost ?? [];
        foreach (GoodAmount amount in cost)
        {
            RequireGood(amount.Good, $"the stilts of Environment \"{world?.Id}\"");
        }

        return cost;
    }
}
