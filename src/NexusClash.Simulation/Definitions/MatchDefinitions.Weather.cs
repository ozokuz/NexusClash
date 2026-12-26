using System;
using System.Collections.Generic;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about the Weather: the cycle, what a Storm brings, and the buildings that answer it.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateWeather(MatchModeRecord mode)
    {
        if (mode.Weather is not (null or { CalmSeconds: > 0, OmenSeconds: > 0, StormSeconds: > 0, HqPlaces: >= 0, StrikesShown: >= 0, VaneSeconds: >= 0, VaneMarkSeconds: >= 0, VaneMarkRadius: >= 0f, VaneOpenRadius: >= 0f })
            || mode.Weather is { } weather && (weather.VaneSeconds >= weather.CalmSeconds || weather.VaneMarkSeconds > weather.CalmSeconds))
        {
            throw new ArgumentException($"Match mode \"{mode.Id}\" has a Weather cycle with a time or a distance that makes no sense.");
        }
    }

    private static void ValidateStorm(EnvironmentRecord environment)
    {
        if (environment.Storm is not StormRecord storm)
        {
            return;
        }

        string owner = $"The Storm of Environment \"{environment.Id}\"";
        if (storm is not { FirstPercent: > 0, StepPercent: >= 0, Hazards.Count: > 0 } || storm.MostPercent < storm.FirstPercent)
        {
            throw new ArgumentException($"{owner} brings nothing, or gets weaker.");
        }

        HashSet<DefinitionId> named = [];
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (!named.Add(hazard.Id) || hazard.HarmPerMinute < 0
                || hazard.Mud is not (null or { Road: not RoadKind.None, CartSpeed: > 0f and <= 1f, DrySeconds: >= 0 })
                || hazard.Strikes is not (null or { EverySeconds: > 0f, Reach: > 0f, LoneRadius: >= 0f, BuildingHarm: >= 0, DepositHarm: >= 0 }))
            {
                throw new ArgumentException($"{owner} has Hazard \"{hazard.Id}\" twice, or with a number that makes no sense.");
            }
        }
    }

    private void ValidateWeather(BuildingRecord building)
    {
        string owner = $"building \"{building.Id}\"";
        if (building.Shelter is not (null or { Places: > 0, BiggerPlaces: >= 0, BiggerSeconds: >= 0 })
            || (building.Shelter is { BiggerPlaces: > 0 } bigger && (bigger.BiggerPlaces <= bigger.Places || bigger.BiggerSeconds == 0)))
        {
            throw new ArgumentException($"{owner} shelters nobody, or no more people once it is Bigger.");
        }

        foreach (GoodAmount cost in building.Shelter?.BiggerCost ?? [])
        {
            RequireGood(cost.Good, owner);
        }

        if (building.Exposure is { Height: <= 0f } || (building.IsWeatherVane && building.Crew == null))
        {
            throw new ArgumentException($"{owner} stands in the open without a height, or is a Weather Vane without a crew.");
        }
    }
}
