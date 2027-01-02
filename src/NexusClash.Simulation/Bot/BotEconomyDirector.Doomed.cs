using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Bot;

/// <summary>What a Bot takes down before the ground under it burns.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>From the Omen on it deconstructs what stands where the Storm burns everything, and gets its refund for it.</summary>
    public static void TickDoomed(BotWorld w)
    {
        if (w.Match.Weather is not { Phase: WeatherPhase.Omen })
        {
            return;
        }

        BuildingState[] doomed = [.. w.Buildings.Where(building => building is { IsAlive: true, IsDeconstructing: false } && building.Id != w.Hq?.Id
            && w.Match.IsGroundDoomed(building.Position, building.Footprint.X * 0.5f, building.Footprint.Y * 0.5f))];
        foreach (BuildingState building in doomed)
        {
            w.Deconstruct(building);
        }
    }
}
