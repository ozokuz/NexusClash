using System;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>Builds the simulation's <see cref="MapGenerationRules"/> from a match's <see cref="MatchConfig"/>.</summary>
public static class MapGenerationRulesConfig
{
    extension(MapGenerationRules)
    {
        /// <summary>The rules for <paramref name="config"/>: its map tuning, the Raw resources and ground of its Environment in its Match mode, the places that mode keeps free, HQ and Resource Station footprints and Worker reach.</summary>
        public static MapGenerationRules FromConfig(MatchConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            return config.PlayedModeRecord.ApplyTo(config.PlayedEnvironmentRecord.ApplyTo(config.MapGeneration)) with
            {
                Format = config.Format,
                HqFootprint = config.Buildings.Hq.FootprintSize.ToNumerics(),
                InteractionReach = config.Units.Worker.InteractionReach,
                StationFootprint = LargestStationFootprint(config).ToNumerics(),
                StationReach = config.ResourceStationDepositRange
            };
        }
    }

    private static Vector2 LargestStationFootprint(MatchConfig config)
    {
        Vector2 largest = Vector2.Zero;
        foreach (BuildingDefinition building in config.Buildings.All)
        {
            if (building.IsResourceStation)
            {
                largest = largest.Max(building.FootprintSize);
            }
        }

        return largest;
    }
}
