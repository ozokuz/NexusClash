using System.Collections.Immutable;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// The building and Robot types an order's <see cref="MatchOrder.Value"/> names, by their stable
/// wire numbers (the game's BuildingType and RobotType): Replays and LAN carry these numbers.
/// </summary>
public static class OrderDefinitions
{
    private static readonly ImmutableArray<string> _buildings =
        ["hq", "wood_station", "ore_station", "crystal_station", "metal_factory", "robot_factory", "munitions_factory", "turret"];

    private static readonly ImmutableArray<string> _robots = ["worker", "combat_robot"];

    /// <summary>The building definition with wire number <paramref name="value"/>; false for an unknown number.</summary>
    public static bool TryGetBuilding(int value, out DefinitionId id) => TryGet(_buildings, value, out id);

    /// <summary>The Robot definition with wire number <paramref name="value"/>; false for an unknown number.</summary>
    public static bool TryGetRobot(int value, out DefinitionId id) => TryGet(_robots, value, out id);

    /// <summary>The wire number of building definition <paramref name="id"/>; -1 for an unknown one.</summary>
    public static int BuildingNumberOf(DefinitionId id) => _buildings.IndexOf(id.Value);

    /// <summary>The wire number of Robot definition <paramref name="id"/>; -1 for an unknown one.</summary>
    public static int RobotNumberOf(DefinitionId id) => _robots.IndexOf(id.Value);

    private static bool TryGet(ImmutableArray<string> ids, int value, out DefinitionId id)
    {
        if (value < 0 || value >= ids.Length)
        {
            id = default;
            return false;
        }

        id = new DefinitionId(ids[value]);
        return true;
    }
}
