using System;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about the hurt and their beds, about keeping watch and about gates.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateHurt(MatchModeRecord mode)
    {
        if (mode.Hurt is not (null or { WalkSpeed: > 0f and <= 1f, RestSeconds: > 0, OpenSpeed: > 0f, FightPercent: >= 0 and < 100, QuietSeconds: >= 0f, LookSeconds: > 0f, BedsTried: > 0 })
            || mode.Hurt?.Causes.Any(cause => cause == HurtCause.None || !Enum.IsDefined(cause)) == true)
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" hurts people so that they never get well, or by nothing.");
        }
    }

    private void ValidateCare(BuildingRecord building)
    {
        if (building.Care is not CareRecord care)
        {
            return;
        }

        string owner = $"building \"{building.Id}\"";
        if (care is not { Beds: > 0, Speed: > 0f, RemedyKept: >= 0, Remedy: null or { Amount: > 0 } } || (care.OnlyWounded && (care.ForRobots || care.Remedy != null)))
        {
            throw new ArgumentException($"{owner} has no bed, or nobody gets well in one.");
        }

        if (care.Remedy is { } remedy)
        {
            RequireGood(remedy.Good, owner);
        }
    }

    private static void ValidateWatchAndGate(BuildingRecord building)
    {
        if (building.Watch is not (null or { SightRange: > 0f, LevelsUp: >= 0, WarnSeconds: > 0f }))
        {
            throw new ArgumentException($"building \"{building.Id}\" keeps watch without seeing anything.");
        }

        if (building.Gate is { } gate && (gate is not { PassWidth: > 0f, CartSeconds: >= 0f, ClearRoom: >= 0f } || gate.PassWidth >= building.WidthCells || building.WidthCells % 2 == 0 || building.WidthCells <= building.DepthCells))
        {
            throw new ArgumentException($"building \"{building.Id}\" has a gate that leaves nothing standing beside it, or no road through its middle.");
        }
    }
}
