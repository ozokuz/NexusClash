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
        /// <summary>The rules for <paramref name="config"/>: its map tuning, HQ footprint, Worker reach and Deposit count ranges.</summary>
        public static MapGenerationRules FromConfig(MatchConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            config.GetClusterDepositRange(RawResourceType.Wood, out int woodMin, out int woodMax);
            config.GetClusterDepositRange(RawResourceType.Ore, out int oreMin, out int oreMax);
            config.GetClusterDepositRange(RawResourceType.Crystal, out int crystalMin, out int crystalMax);
            return config.MapGeneration with
            {
                Format = config.Format,
                HqFootprint = config.Buildings.Hq.FootprintSize.ToNumerics(),
                InteractionReach = config.Robots.Worker.InteractionReach,
                StationFootprint = LargestStationFootprint(config).ToNumerics(),
                StationReach = config.ResourceStationDepositRange,
                WoodDeposits = new DepositCountRange(woodMin, woodMax),
                OreDeposits = new DepositCountRange(oreMin, oreMax),
                CrystalDeposits = new DepositCountRange(crystalMin, crystalMax)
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
