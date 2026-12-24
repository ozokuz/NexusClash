using System;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>Builds the simulation's <see cref="MapGenerationRules"/> from a match's <see cref="MatchConfig"/>.</summary>
public static class MapGenerationRulesConfig
{
    extension(MapGenerationRules)
    {
        /// <summary>The rules for <paramref name="config"/>: its map tuning, HQ and Resource Station footprints and Worker reach.</summary>
        public static MapGenerationRules FromConfig(MatchConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            return config.MapGeneration with
            {
                Format = config.Format,
                HqFootprint = config.GetBuildingFootprint(BuildingType.HQ).ToNumerics(),
                InteractionReach = config.WorkerInteractionReach,
                StationFootprint = LargestStationFootprint(config).ToNumerics(),
                StationReach = config.ResourceStationDepositRange
            };
        }
    }

    private static Vector2 LargestStationFootprint(MatchConfig config)
    {
        Vector2 largest = Vector2.Zero;
        foreach (BuildingType type in Enum.GetValues<BuildingType>())
        {
            if (BuildingCatalog.TryGetStationGood(type, out _))
            {
                largest = largest.Max(config.GetBuildingFootprint(type));
            }
        }

        return largest;
    }
}
