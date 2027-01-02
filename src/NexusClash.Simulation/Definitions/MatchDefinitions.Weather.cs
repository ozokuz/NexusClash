using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of what the definitions say about the Weather: the cycle, what a Storm brings, and the buildings that answer it.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateWeather(MatchModeRecord mode) => ValidateWeather(mode.Weather, $"Match mode \"{mode.Id}\"");

    private void ValidateWeather(WeatherRecord? cycle, string owner)
    {
        if (cycle is not (null or { CalmSeconds: > 0, OmenSeconds: > 0, StormSeconds: > 0, Storms: >= 0, HqPlaces: >= 0, FleePercent: >= 0 and <= 100, StrikesShown: >= 0, VaneMarkSeconds: >= 0, VaneMarkRadius: >= 0f, VaneOpenRadius: >= 0f, DetourFactor: >= 1f })
            || cycle is { } weather && (EarliestForecastSeconds >= weather.CalmSeconds || weather.VaneMarkSeconds > weather.CalmSeconds))
        {
            throw new ArgumentException($"{owner} has a Weather cycle with a time or a distance that makes no sense.");
        }
    }

    private static void ValidateStorm(EnvironmentRecord environment)
    {
        if (environment.Storm is not StormRecord storm)
        {
            return;
        }

        string owner = $"The Storm of Environment \"{environment.Id}\"";
        if (storm is not { FirstPercent: > 0, StepPercent: >= 0, Hazards.Count: > 0, Round: > 0 } || storm.Hazards.Any(hazard => hazard.Turns.Any(turn => turn < 1 || turn > storm.Round)) || storm.MostPercent < storm.FirstPercent)
        {
            throw new ArgumentException($"{owner} brings nothing, or gets weaker.");
        }

        HashSet<DefinitionId> named = [];
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (!named.Add(hazard.Id) || hazard is not { HarmPerMinute: >= 0, LivingHarmPerMinute: >= 0, FromPercent: >= 0 and < 100, LivingWalkPercent: > 0 and <= 100, WatchPercent: >= 0 and <= 100, SightPercent: > 0 and <= 100, HearthPercent: > 0 and <= 100, Surge: null or { EverySeconds: > 0, Harm: >= 0 } }
                || hazard.Edge is not (null or { Reach: > 0f, HarmPerMinute: > 0 })
                || hazard.Mud is not (null or { Road: not RoadKind.None, CartSpeed: > 0f and <= 1f, DrySeconds: >= 0 })
                || hazard.Strikes is not (null or { EverySeconds: > 0f, Reach: > 0f, LoneRadius: >= 0f, BuildingHarm: >= 0, DepositHarm: >= 0, FireReach: >= 0f, FirePercent: >= 0 and <= 100, FireMost: >= 0, FireSeconds: >= 0f })
                || hazard.Gale is not (null or { WalkPercent: >= 0 and < 100, RangePercent: > 0 and <= 100, LoosePercent: >= 0 and <= 100 }))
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

        if (building.Exposure is { Height: <= 0f })
        {
            throw new ArgumentException($"{owner} stands in the open without a height.");
        }
    }
}
