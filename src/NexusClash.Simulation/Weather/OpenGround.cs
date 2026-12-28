using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Weather;

/// <summary>Where a Weather Vane has the open sky it needs: on High ground, or with no trees close by.</summary>
internal static class OpenGround
{
    /// <summary>False for a <paramref name="building"/> that needs open ground and would have none at <paramref name="position"/>.</summary>
    /// <param name="deposits">The Deposits the Side knows of that aren't empty, each with how high it reaches.</param>
    public static bool Suits(BuildingRecord building, WeatherRecord? weather, MapTerrain? terrain, Vector3 position, IEnumerable<(float Height, Vector3 Position)> deposits)
    {
        if (building.ForecastSeconds == 0 || weather == null || terrain?.LevelAt(position) > 0)
        {
            return true;
        }

        foreach ((float height, Vector3 at) in deposits)
        {
            if (height > 0f && UnitMover.FlatDistance(at, position) <= weather.VaneOpenRadius)
            {
                return false;
            }
        }

        return true;
    }
}
