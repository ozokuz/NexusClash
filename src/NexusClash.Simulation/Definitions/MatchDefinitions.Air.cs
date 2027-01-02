using System;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about air, and what a world has no use for.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateAir(EnvironmentRecord environment)
    {
        foreach (EnvironmentModeRecord mode in environment.Modes)
        {
            // The opening building may be missing: definitions narrowed to a mode without air have dropped it.
            if (mode.Air is AirRecord air && (air is not { TankSeconds: > 0, FillSeconds: > 0, SpareSeconds: >= 0, HarmPerMinute: > 0, TooFarPercent: > 0, SourcesTried: > 0 } || !environment.Covers.Concat(mode.Covers).Any(kind => kind.Id == air.Kind)
                || (air.OpeningPost is DefinitionId post && Buildings.Any(building => building.Id == post && building.AirSupply == null))
                || air.PostFromMetres > air.PostToMetres))
            {
                throw new ArgumentException($"The air of Environment \"{environment.Id}\" in \"{mode.Mode}\" is no kind of cover there, or has a number or an opening building that makes no sense.");
            }
        }
    }

    private void ValidateAirSupply(BuildingRecord building)
    {
        if (building.AirSupply is AirSupplyRecord supply)
        {
            RequireGood(supply.Good, $"building \"{building.Id}\"");
            if (supply is not { Seconds: > 0, Batch: > 0 })
            {
                throw new ArgumentException($"Building \"{building.Id}\" makes no air of what it uses.");
            }
        }
    }

    /// <summary>True for a building that does nothing in <paramref name="world"/>: one that makes air where nobody of the match lacks it, one that keeps a fire where nobody of it freezes, one that takes strikes where none come down, one that catches what no Storm there brings, and one that meddles with Storms, keeps them off or needs them to grow where none come.</summary>
    private bool IsUselessIn(EnvironmentRecord? world, BuildingRecord building, bool someoneBreathes, bool someoneFreezes) =>
        (building.IsForCover && world != null && !building.Covers.Any(cover => world.Covers.Any(kind => kind.Id == cover.Kind)))
        || (building.AirSupply != null && (world?.Air == null || !someoneBreathes))
        || (building.Hearth != null && (world?.Warmth == null || !someoneFreezes))
        || ((building.KnowHow?.Engine != null || building.KnowHow?.Roof != null || building.KnowHow?.Crop != null) && world != null && world.Storm == null)
        || (building.KnowHow?.Catcher is CatcherRecord catcher ? world != null && !catcher.CatchesIn(world.Storm) : building.Exposure is { IsGrounded: true } && world != null && world.Storm?.Hazards.Any(hazard => hazard.Strikes != null) != true);
}
