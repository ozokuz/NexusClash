using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>What a <see cref="MatchOrder"/> tells its Side's Robots or buildings to do. Stored in Replays: append only.</summary>
public enum MatchOrderKind : byte
{
    Move = 1,
    AssignWorker = 2,
    Build = 3,
    DeliverCargo = 4,
    Attack = 5,
    Rearm = 6,
    PlaceBuilding = 7,
    EnqueueRobot = 8,
    CancelWaitingRobot = 9,
    PauseRobotFactory = 10,
    PauseAutomaticFactory = 11,
    Surrender = 12,
    Deconstruct = 13,
    CancelDeconstruct = 14,
    Demolish = 15,
    AttackMove = 16,
    SetAutoRearm = 17,
}

/// <summary>
/// Where in the simulation an order was applied (ADR 0009): between ticks (a player's or a Guest's
/// order) or in a tick's Bot step (a Bot's order). Stored in Replays: append only.
/// </summary>
public enum MatchOrderPhase : byte
{
    BetweenTicks = 0,
    Bots = 1,
}

/// <summary>
/// One order a Side gave, by NetIds so it can be applied again to the same match played anew (a
/// Replay, ADR 0009). <see cref="Target"/> is the NetId of the station, site, factory or attack
/// target (0 for none); <see cref="Value"/> is the building or Robot type, the waiting index or the
/// paused flag, by <see cref="Kind"/>. An order for Robots given with Shift carries <see cref="QueuedFlag"/>
/// in <see cref="Value"/>: it joins each Robot's Order queue instead of replacing its current Order.
/// </summary>
public sealed record MatchOrder(
    MatchOrderKind Kind,
    SideId Side,
    IReadOnlyList<int> Robots,
    int Target = 0,
    Vector3 Point = default,
    float Spacing = 0f,
    float StoppingDistance = 0f,
    int Value = 0)
{
    /// <summary>The <see cref="Value"/> bit of an order for Robots that joins their Order queues.</summary>
    public const int QueuedFlag = 1 << 30;

    /// <summary>True for an order that joins its Robots' Order queues.</summary>
    public bool IsQueued => (Value & QueuedFlag) != 0;

    public static MatchOrder Move(IReadOnlyList<Robot> robots, Vector3 target, float spacing, float stoppingDistance) =>
        new(MatchOrderKind.Move, SideOf(robots), NetIdsOf(robots), 0, target, spacing, stoppingDistance);

    public static MatchOrder AttackMove(IReadOnlyList<Robot> robots, Vector3 target, float spacing, float stoppingDistance) =>
        new(MatchOrderKind.AttackMove, SideOf(robots), NetIdsOf(robots), 0, target, spacing, stoppingDistance);

    public static MatchOrder ForRobots(MatchOrderKind kind, IReadOnlyList<Robot> robots, SideEntity? target) =>
        new(kind, SideOf(robots), NetIdsOf(robots), target != null && GodotObject.IsInstanceValid(target) ? target.NetId : 0);

    /// <summary>The Auto-rearm toggle for <paramref name="robots"/>: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(IReadOnlyList<Robot> robots, bool enabled) =>
        new(MatchOrderKind.SetAutoRearm, SideOf(robots), NetIdsOf(robots), Value: enabled ? 1 : 0);

    public static MatchOrder PlaceBuilding(SideId side, BuildingType type, Vector3 position) =>
        new(MatchOrderKind.PlaceBuilding, side, Array.Empty<int>(), 0, position, Value: (int)type);

    public static MatchOrder ForBuilding(MatchOrderKind kind, Building building, int value) =>
        new(kind, building.Side, Array.Empty<int>(), building.NetId, Value: value);

    public static MatchOrder Surrender(SideId side) => new(MatchOrderKind.Surrender, side, Array.Empty<int>());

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

    /// <summary>The NetIds of the Robots still there, in order; a freed Robot would have been skipped anyway.</summary>
    private static int[] NetIdsOf(IReadOnlyList<Robot> robots)
    {
        List<int> ids = new(robots.Count);
        foreach (Robot robot in robots)
        {
            if (robot != null && GodotObject.IsInstanceValid(robot))
            {
                ids.Add(robot.NetId);
            }
        }

        return [.. ids];
    }
}

/// <summary>An order stamped with the tick it was applied on: after <see cref="Tick"/> ticks, in <see cref="Phase"/>.</summary>
public readonly record struct RecordedOrder(long Tick, MatchOrderPhase Phase, MatchOrder Order);
