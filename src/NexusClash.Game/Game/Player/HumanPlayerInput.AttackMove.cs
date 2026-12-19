using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>Attack-move from the local player, and right-click orders given on the Minimap.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>
    /// RMB on the Minimap at <paramref name="worldPoint"/>: a move, or an Attack-move with Ctrl;
    /// queued with Shift.
    /// </summary>
    public void HandleMinimapOrder(Vector3 worldPoint, bool attackMove, bool queued = false)
    {
        if (!_selection.HasRobotSelection || IsSpectating)
        {
            return;
        }

        if (ActiveMatch?.Map?.Terrain is { } terrain)
        {
            worldPoint = terrain.OnGround(worldPoint.ToNumerics()).ToGodot();
        }

        IssueRightClickOrder(attackMove ? MatchOrderKind.AttackMove : MatchOrderKind.Move, null, worldPoint, queued, null);
    }

    public MoveOrderResult IssueAttackMoveOrderForLocalPlayer(IReadOnlyList<Robot> robots, Vector3 worldPoint)
    {
        if (robots == null || robots.Count == 0)
        {
            return new MoveOrderResult(0, 0, "No Robots selected", Array.Empty<Vector3>());
        }

        if (IsSpectating)
        {
            return new MoveOrderResult(0, robots.Count, SpectatingRefusal, Array.Empty<Vector3>());
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new MoveOrderResult(0, robots.Count, "Match not ready", Array.Empty<Vector3>());
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendAttackMoveOrderToHost(robots, worldPoint);
            return new MoveOrderResult(robots.Count, 0, string.Empty, Array.Empty<Vector3>());
        }

        float spacing = GroupSpacing.Configured(ActiveMatch);

        MoveOrderResult result = RobotCommandService.IssueAttackMoveOrder(robots, worldPoint, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            OrderRefused?.Invoke(string.IsNullOrEmpty(result.FailureReason) ? "Destination unreachable" : result.FailureReason);
        }

        return result;
    }
}
