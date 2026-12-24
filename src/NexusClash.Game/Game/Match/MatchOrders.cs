using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Builds the match's <see cref="MatchOrder"/>s from the game's Robot and building views.</summary>
public static class MatchOrders
{
    public static MatchOrder Move(IReadOnlyList<Robot> robots, Vector3 target, float spacing, float stoppingDistance) =>
        MatchOrder.GroupMove(MatchOrderKind.Move, SideOf(robots), IdsOf(robots), target.ToNumerics(), spacing, stoppingDistance);

    public static MatchOrder AttackMove(IReadOnlyList<Robot> robots, Vector3 target, float spacing, float stoppingDistance) =>
        MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideOf(robots), IdsOf(robots), target.ToNumerics(), spacing, stoppingDistance);

    public static MatchOrder ForRobots(MatchOrderKind kind, IReadOnlyList<Robot> robots, SideEntity? target) =>
        MatchOrder.ForRobots(kind, SideOf(robots), IdsOf(robots), target != null && GodotObject.IsInstanceValid(target) ? target.Id : EntityId.None);

    /// <summary>An order of <paramref name="kind"/> for <paramref name="robots"/> that joins their Order queues.</summary>
    public static MatchOrder Queued(
        MatchOrderKind kind, IReadOnlyList<Robot> robots, SideEntity? target, Vector3 point, float spacing, float stoppingDistance) =>
        ForRobots(kind, robots, target) with
        {
            Point = point.ToNumerics(),
            Spacing = spacing,
            StoppingDistance = stoppingDistance,
            Value = MatchOrder.QueuedFlag,
        };

    /// <summary>The Auto-rearm toggle for <paramref name="robots"/>: <see cref="MatchOrder.Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(IReadOnlyList<Robot> robots, bool enabled) =>
        MatchOrder.SetAutoRearm(SideOf(robots), IdsOf(robots), enabled);

    public static MatchOrder PlaceBuilding(SideId side, DefinitionId type, BuildPlacement placement) =>
        MatchOrder.PlaceBuilding(side, type, placement);

    public static MatchOrder ForBuilding(MatchOrderKind kind, Building building, int value) =>
        MatchOrder.ForBuilding(kind, building.Side, building.Id, value);

    /// <summary>A Robot of <paramref name="type"/> joins <paramref name="factory"/>'s queue.</summary>
    public static MatchOrder EnqueueRobot(Building factory, RobotType type) =>
        MatchOrder.EnqueueRobot(factory.Side, factory.Id, DefinitionIds.Of(type));

    private static SideId SideOf(IReadOnlyList<Robot> robots)
    {
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot))
            {
                return robot.Side;
            }
        }

        return SideId.Cyan;
    }

    /// <summary>The entity ids of the Robots still there, in order; a freed Robot would have been skipped anyway.</summary>
    private static EntityId[] IdsOf(IReadOnlyList<Robot> robots)
    {
        List<EntityId> ids = new(robots.Count);
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot))
            {
                ids.Add(robot.Id);
            }
        }

        return [.. ids];
    }
}
