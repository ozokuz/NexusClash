using System;
using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Orders;

/// <summary>
/// One order a Side gives, by entity ids so it can be applied again to the same match played anew
/// (a Replay, ADR 0009). <see cref="Target"/> is the id of the station, site, factory or attack
/// target (0 for none); <see cref="Value"/> is the building or Robot type (<see cref="OrderDefinitions"/>),
/// the waiting index or the on/off flag, by <see cref="Kind"/>. An order for Robots given with Shift
/// carries <see cref="QueuedFlag"/> in <see cref="Value"/>: it joins each Robot's Order queue instead
/// of replacing its current Order.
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

    /// <summary>An order for <paramref name="robots"/> of <paramref name="side"/> on <paramref name="target"/> (0 for none).</summary>
    public static MatchOrder ForRobots(MatchOrderKind kind, SideId side, IReadOnlyList<int> robots, int target = 0) =>
        new(kind, side, robots, target);

    /// <summary>A Move or Attack-move of <paramref name="robots"/> to <paramref name="point"/>.</summary>
    public static MatchOrder GroupMove(
        MatchOrderKind kind, SideId side, IReadOnlyList<int> robots, Vector3 point, float spacing, float stoppingDistance) =>
        new(kind, side, robots, 0, point, spacing, stoppingDistance);

    /// <summary>The Auto-rearm toggle for <paramref name="robots"/>: <see cref="Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(SideId side, IReadOnlyList<int> robots, bool enabled) =>
        new(MatchOrderKind.SetAutoRearm, side, robots, Value: enabled ? 1 : 0);

    /// <summary>A Construction site of building type <paramref name="buildingType"/> (<see cref="OrderDefinitions"/>) near <paramref name="point"/>.</summary>
    public static MatchOrder PlaceBuilding(SideId side, int buildingType, Vector3 point) =>
        new(MatchOrderKind.PlaceBuilding, side, Array.Empty<int>(), 0, point, Value: buildingType);

    /// <summary>An order of <paramref name="kind"/> on building <paramref name="building"/>.</summary>
    public static MatchOrder ForBuilding(MatchOrderKind kind, SideId side, int building, int value = 0) =>
        new(kind, side, Array.Empty<int>(), building, Value: value);

    public static MatchOrder Surrender(SideId side) => new(MatchOrderKind.Surrender, side, Array.Empty<int>());
}

/// <summary>An order the match applied: after <see cref="Tick"/> ticks, in <see cref="Phase"/>. What a Replay logs.</summary>
public readonly record struct AppliedOrder(long Tick, MatchOrderPhase Phase, MatchOrder Order);
