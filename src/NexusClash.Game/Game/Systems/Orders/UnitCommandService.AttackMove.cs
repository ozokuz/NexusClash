using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Attack-move Order: Units spread over group slots at a point, Combat units fighting on the way.</summary>
public static partial class UnitCommandService
{
    /// <summary>
    /// Sends <paramref name="units"/> to <paramref name="targetPosition"/> as an Attack-move: Combat units
    /// fight visible enemies in weapon range on the way, then carry on; Workers only move.
    /// </summary>
    public static MoveOrderResult IssueAttackMoveOrder(
        IReadOnlyList<Unit>? units,
        Vector3 targetPosition,
        float spacing = -1f,
        float? stoppingDistance = null) =>
        IssueGroupMove(units, targetPosition, spacing, stoppingDistance, MatchOrders.AttackMove);
}
