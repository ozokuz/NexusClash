using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// One order a Side gives, by entity ids so it can be applied again to the same match played anew
/// (a Replay, ADR 0009). <see cref="Target"/> is the station, site, factory or attack target
/// (<see cref="EntityId.None"/> for none); <see cref="Definition"/> is the building or Robot
/// definition a PlaceBuilding or EnqueueRobot order names, by its stable id; <see cref="Placement"/>
/// is the Build grid cells and quarter turn a PlaceBuilding order names; <see cref="Value"/> is
/// the waiting index or the on/off flag, by <see cref="Kind"/>. An order for Robots given with Shift
/// carries <see cref="QueuedFlag"/> in <see cref="Value"/>: it joins each Robot's Order queue instead
/// of replacing its current Order.
/// </summary>
public sealed record MatchOrder(
    MatchOrderKind Kind,
    SideId Side,
    IReadOnlyList<EntityId> Robots,
    EntityId Target = default,
    Vector3 Point = default,
    float Spacing = 0f,
    float StoppingDistance = 0f,
    int Value = 0,
    DefinitionId? Definition = null,
    BuildPlacement Placement = default)
{
    /// <summary>The <see cref="Value"/> bit of an order for Robots that joins their Order queues.</summary>
    public const int QueuedFlag = 1 << 30;

    /// <summary>True for an order that joins its Robots' Order queues.</summary>
    public bool IsQueued => (Value & QueuedFlag) != 0;

    /// <summary>An order for <paramref name="robots"/> of <paramref name="side"/> on <paramref name="target"/> (none by default).</summary>
    public static MatchOrder ForRobots(MatchOrderKind kind, SideId side, IReadOnlyList<EntityId> robots, EntityId target = default) =>
        new(kind, side, robots, target);

    /// <summary>A Move or Attack-move of <paramref name="robots"/> to <paramref name="point"/>.</summary>
    public static MatchOrder GroupMove(
        MatchOrderKind kind, SideId side, IReadOnlyList<EntityId> robots, Vector3 point, float spacing, float stoppingDistance) =>
        new(kind, side, robots, EntityId.None, point, spacing, stoppingDistance);

    /// <summary>The Auto-rearm toggle for <paramref name="robots"/>: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(SideId side, IReadOnlyList<EntityId> robots, bool enabled) =>
        new(MatchOrderKind.SetAutoRearm, side, robots, Value: enabled ? 1 : 0);

    /// <summary>A Construction site of building definition <paramref name="building"/> at <paramref name="placement"/> on the Build grid.</summary>
    public static MatchOrder PlaceBuilding(SideId side, DefinitionId building, BuildPlacement placement) =>
        new(MatchOrderKind.PlaceBuilding, side, Array.Empty<EntityId>(), Definition: building, Placement: placement);

    /// <summary>An order of <paramref name="kind"/> on building <paramref name="building"/>.</summary>
    public static MatchOrder ForBuilding(MatchOrderKind kind, SideId side, EntityId building, int value = 0) =>
        new(kind, side, Array.Empty<EntityId>(), building, Value: value);

    /// <summary>Robot definition <paramref name="robot"/> joins Robot Factory <paramref name="factory"/>'s queue.</summary>
    public static MatchOrder EnqueueRobot(SideId side, EntityId factory, DefinitionId robot) =>
        new(MatchOrderKind.EnqueueRobot, side, Array.Empty<EntityId>(), factory, Definition: robot);

    public static MatchOrder Surrender(SideId side) => new(MatchOrderKind.Surrender, side, Array.Empty<EntityId>());

    /// <summary>Debug: a Robot of definition <paramref name="robot"/> appears beside <paramref name="side"/>'s building <paramref name="building"/>.</summary>
    public static MatchOrder DebugSpawnRobot(SideId side, EntityId building, DefinitionId robot) =>
        new(MatchOrderKind.DebugSpawnRobot, side, Array.Empty<EntityId>(), building, Definition: robot);

    /// <summary>Debug: <paramref name="side"/>'s own Robot or building <paramref name="entity"/> is destroyed, as a fatal hit destroys it.</summary>
    public static MatchOrder DebugDestroy(SideId side, EntityId entity) =>
        new(MatchOrderKind.DebugDestroy, side, Array.Empty<EntityId>(), entity);

    /// <summary>Debug: <paramref name="side"/>'s Team has explored the whole Map and found every Deposit.</summary>
    public static MatchOrder DebugExploreMap(SideId side) => new(MatchOrderKind.DebugExploreMap, side, Array.Empty<EntityId>());

    /// <summary>Debug: <paramref name="side"/> gains <paramref name="amount"/> of every Good, side-wide.</summary>
    public static MatchOrder DebugAddGoods(SideId side, int amount) =>
        new(MatchOrderKind.DebugAddGoods, side, Array.Empty<EntityId>(), Value: amount);
}

/// <summary>An order the match applied: after <see cref="Tick"/> ticks, in <see cref="Phase"/>. What a Replay logs.</summary>
public readonly record struct AppliedOrder(long Tick, MatchOrderPhase Phase, MatchOrder Order);
