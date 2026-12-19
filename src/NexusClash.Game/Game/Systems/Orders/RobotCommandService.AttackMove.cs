using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Attack-move Order: Robots spread over group slots at a point, Combat robots fighting on the way.</summary>
public static partial class RobotCommandService
{
    /// <summary>
    /// Sends <paramref name="robots"/> to <paramref name="targetPosition"/> as an Attack-move: Combat robots
    /// fight visible enemies in weapon range on the way, then carry on; Workers only move.
    /// </summary>
    public static MoveOrderResult IssueAttackMoveOrder(
        IReadOnlyList<Robot>? robots,
        Vector3 targetPosition,
        float spacing = -1f,
        float? stoppingDistance = null) =>
        IssueGroupMove(robots, targetPosition, spacing, stoppingDistance, MatchOrders.AttackMove);
}
