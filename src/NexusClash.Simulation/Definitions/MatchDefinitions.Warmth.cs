using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What freezes in the cold of a world, and the checks of what the definitions say about it, its fires, and the ground its buildings need.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>What the fires of these buildings burn.</summary>
    private HashSet<DefinitionId>? _fuels;

    /// <summary>True for a Station that gathers what fires burn: it has warmth of its own, so a Side without any fuel can always get some.</summary>
    public bool DigsFuel(BuildingRecord building)
    {
        ArgumentNullException.ThrowIfNull(building);
        _fuels ??= [.. Buildings.Select(each => each.Hearth?.Good).OfType<DefinitionId>()];
        return building.StationGood is DefinitionId good && _fuels.Contains(good);
    }

    /// <summary>True for a kind of building that freezes shut in the cold, where people mind it: one where somebody works, without a fire and without fuel at hand.</summary>
    public bool FreezesInTheCold(DefinitionId building) => GetBuilding(building) is { Hearth: null } record && !DigsFuel(record)
        && (record.StationGood != null || record.IsAutomaticFactory || record.IsProductionBuilding || record.Crew != null);

    private void ValidateWarmth(EnvironmentRecord environment)
    {
        foreach (EnvironmentModeRecord mode in environment.Modes)
        {
            bool IsKindThere(DefinitionId kind) => environment.Covers.Concat(mode.Covers).Any(known => known.Id == kind);

            // The opening building may be missing: definitions narrowed to a mode without cold have dropped it.
            if (mode.Warmth is WarmthRecord warmth && (warmth is not { ColdPercent: >= 0 and <= 100, FreezeSeconds: > 0, ThawSeconds: > 0, TouchMetres: >= 0f, OpeningFuel: >= 0 } || !IsKindThere(warmth.Kind)
                || (warmth.OpeningHearth is DefinitionId hearth && Buildings.Any(building => building.Id == hearth && building.Hearth == null))
                || warmth.HearthFromMetres > warmth.HearthToMetres))
            {
                throw new ArgumentException($"The cold of Environment \"{environment.Id}\" in \"{mode.Mode}\" has no such kind of cover, or a number or an opening building that makes no sense.");
            }

            if (mode.Grounds.FirstOrDefault(ground => !IsKindThere(ground.Kind)) is BuildingGroundRecord unknown)
            {
                throw new ArgumentException($"\"{unknown.Building}\" needs \"{unknown.Kind}\" in Environment \"{environment.Id}\", which has no such kind of cover.");
            }
        }
    }

    private void ValidateHearth(BuildingRecord building)
    {
        if (building.Hearth is not HearthRecord hearth)
        {
            return;
        }

        RequireGood(hearth.Good, $"building \"{building.Id}\"");
        if (hearth is not { Seconds: > 0, Batch: > 0 })
        {
            throw new ArgumentException($"Building \"{building.Id}\" has a fire that burns nothing.");
        }
    }
}
