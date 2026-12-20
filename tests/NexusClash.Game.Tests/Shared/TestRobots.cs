using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A match's Robots as the match itself holds them, by entity id. The Host draws a node only for
/// a Robot its viewer sees, so a test that reaches a Robot out of sight (a LAN Guest's, an enemy in
/// the fog) goes through the match.
/// </summary>
public static class TestRobots
{
    /// <summary>The live Robots of <paramref name="side"/>, in entity-id order, seen or not.</summary>
    public static List<RobotState> Of(MatchController match, SideId side) =>
        [.. match.Simulation!.Robots.Where(robot => robot.IsAlive && robot.Side == side).OrderBy(robot => robot.Id)];

    /// <summary>Robot <paramref name="id"/> as the match holds it now.</summary>
    public static RobotState State(MatchController match, EntityId id)
    {
        AssertFound(match.Simulation!.TryGetRobot(id, out RobotState state), id);
        return state;
    }

    /// <summary>Where Robot <paramref name="id"/> stands in the match.</summary>
    public static Vector3 PositionOf(MatchController match, EntityId id) => State(match, id).Position.ToGodot();

    /// <summary>A move order for <paramref name="side"/>'s Robots <paramref name="ids"/>, as the selection would send it.</summary>
    public static MatchOrder Move(SideId side, EntityId[] ids, Vector3 target, float spacing = 1f, float stoppingDistance = 0.5f) =>
        MatchOrder.GroupMove(MatchOrderKind.Move, side, ids, target.ToNumerics(), spacing, stoppingDistance);

    /// <summary>An order of <paramref name="kind"/> for <paramref name="side"/>'s Robots <paramref name="ids"/> that joins their Order queues.</summary>
    public static MatchOrder Queued(
        MatchOrderKind kind, SideId side, EntityId[] ids, EntityId target, Vector3 point, float spacing = 1f, float stoppingDistance = 0.5f) =>
        MatchOrder.ForRobots(kind, side, ids, target) with
        {
            Point = point.ToNumerics(),
            Spacing = spacing,
            StoppingDistance = stoppingDistance,
            Value = MatchOrder.QueuedFlag,
        };

    private static void AssertFound(bool found, EntityId id)
    {
        if (!found)
        {
            throw new KeyNotFoundException($"The match holds no Robot {id.Value}.");
        }
    }
}
