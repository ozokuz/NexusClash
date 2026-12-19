using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's Attack-move Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public MoveOrderResult ExecuteAttackMoveOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        Vector3 targetPoint,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new MoveOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError, Array.Empty<Vector3>());
        }

        float spacing = GroupSpacing.Configured(match);
        MoveOrderResult result = RobotCommandService.IssueAttackMoveOrder(_validatedRobots, targetPoint, spacing);

        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            _sendFeedback(LanFeedbackChannel.Notice, string.IsNullOrEmpty(result.FailureReason) ? "Destination unreachable" : result.FailureReason);
        }

        return result;
    }
}
