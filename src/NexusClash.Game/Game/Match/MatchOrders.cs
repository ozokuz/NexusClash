using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Builds the match's <see cref="MatchOrder"/>s from the game's Unit and building views.</summary>
public static class MatchOrders
{
    public static MatchOrder Move(IReadOnlyList<Unit> units, Vector3 target, float spacing, float stoppingDistance) =>
        MatchOrder.GroupMove(MatchOrderKind.Move, SideOf(units), IdsOf(units), target.ToNumerics(), spacing, stoppingDistance);

    public static MatchOrder AttackMove(IReadOnlyList<Unit> units, Vector3 target, float spacing, float stoppingDistance) =>
        MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideOf(units), IdsOf(units), target.ToNumerics(), spacing, stoppingDistance);

    public static MatchOrder ForUnits(MatchOrderKind kind, IReadOnlyList<Unit> units, SideEntity? target) =>
        MatchOrder.ForUnits(kind, SideOf(units), IdsOf(units), target != null && GodotObject.IsInstanceValid(target) ? target.Id : EntityId.None);

    /// <summary>An order of <paramref name="kind"/> for <paramref name="units"/> that joins their Order queues.</summary>
    public static MatchOrder Queued(
        MatchOrderKind kind, IReadOnlyList<Unit> units, SideEntity? target, Vector3 point, float spacing, float stoppingDistance) =>
        ForUnits(kind, units, target) with
        {
            Point = point.ToNumerics(),
            Spacing = spacing,
            StoppingDistance = stoppingDistance,
            Value = MatchOrder.QueuedFlag,
        };

    /// <summary>The Order for <paramref name="units"/> to become a <paramref name="job"/> at <paramref name="building"/>.</summary>
    public static MatchOrder Retrain(IReadOnlyList<Unit> units, Building building, DefinitionId job, bool queued)
    {
        var order = MatchOrder.Retrain(SideOf(units), IdsOf(units), building.Id, job);
        return queued ? order with { Value = MatchOrder.QueuedFlag } : order;
    }

    /// <summary>The Order for <paramref name="units"/> to go into <paramref name="building"/> and work it.</summary>
    public static MatchOrder Crew(IReadOnlyList<Unit> units, Building building, bool queued)
    {
        MatchOrder order = ForUnits(MatchOrderKind.Crew, units, building);
        return queued ? order with { Value = MatchOrder.QueuedFlag } : order;
    }

    /// <summary>The Order for <paramref name="units"/> to wait in <paramref name="building"/> until the Storm is over.</summary>
    public static MatchOrder TakeShelter(IReadOnlyList<Unit> units, Building building) => ForUnits(MatchOrderKind.TakeShelter, units, building);

    /// <summary>The Order for <paramref name="units"/> to carry off Pile <paramref name="pile"/>.</summary>
    public static MatchOrder GatherPile(IReadOnlyList<Unit> units, EntityId pile, bool queued)
    {
        var order = MatchOrder.ForUnits(MatchOrderKind.GatherPile, SideOf(units), IdsOf(units), pile);
        return queued ? order with { Value = MatchOrder.QueuedFlag } : order;
    }

    /// <summary>The Order for <paramref name="units"/> to carry Goods to <paramref name="to"/>, from <paramref name="from"/> or else from wherever they lie nearest.</summary>
    public static MatchOrder Carry(IReadOnlyList<Unit> units, EntityId to, EntityId from, bool queued)
    {
        var order = MatchOrder.Carry(SideOf(units), IdsOf(units), to, from);
        return queued ? order with { Value = MatchOrder.QueuedFlag } : order;
    }

    /// <summary>The Auto-rearm toggle for <paramref name="units"/>: <see cref="MatchOrder.Value"/> is 1 for on, 0 for off.</summary>
    public static MatchOrder SetAutoRearm(IReadOnlyList<Unit> units, bool enabled) =>
        MatchOrder.SetAutoRearm(SideOf(units), IdsOf(units), enabled);

    public static MatchOrder PlaceBuilding(SideId side, DefinitionId type, BuildPlacement placement, IReadOnlyList<EntityId>? workers = null) =>
        MatchOrder.PlaceBuilding(side, type, placement, workers);

    public static MatchOrder ForBuilding(MatchOrderKind kind, Building building, int value) =>
        MatchOrder.ForBuilding(kind, building.Side, building.Id, value);

    /// <summary>A Unit of <paramref name="type"/> joins <paramref name="factory"/>'s queue.</summary>
    public static MatchOrder EnqueueUnit(Building factory, DefinitionId type) =>
        MatchOrder.EnqueueUnit(factory.Side, factory.Id, type);

    private static SideId SideOf(IReadOnlyList<Unit> units)
    {
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit))
            {
                return unit.Side;
            }
        }

        return SideId.Cyan;
    }

    /// <summary>The entity ids of the Units still there, in order; a freed Unit would have been skipped anyway.</summary>
    private static EntityId[] IdsOf(IReadOnlyList<Unit> units)
    {
        List<EntityId> ids = new(units.Count);
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit))
            {
                ids.Add(unit.Id);
            }
        }

        return [.. ids];
    }
}
