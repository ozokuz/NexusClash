using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Stands in for the game's Robots and sight: Robots as points, a blind Side, and which builders are at work.</summary>
internal sealed class BuildingTestQueries : IInterimNodeQueries
{
    public List<Vector3> Robots { get; } = new();
    public HashSet<SideId> BlindSides { get; } = new();
    public HashSet<EntityId> IdleBuilders { get; } = new();

    public bool AnyRobotIn(Vector3 center, float halfX, float halfZ, float padding)
    {
        foreach (Vector3 robot in Robots)
        {
            if (System.Math.Abs(robot.X - center.X) <= halfX + padding && System.Math.Abs(robot.Z - center.Z) <= halfZ + padding)
            {
                return true;
            }
        }

        return false;
    }

    public bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ) => !BlindSides.Contains(side);

    public bool IsActivelyBuilding(EntityId robot, EntityId site) => !IdleBuilders.Contains(robot);
}
