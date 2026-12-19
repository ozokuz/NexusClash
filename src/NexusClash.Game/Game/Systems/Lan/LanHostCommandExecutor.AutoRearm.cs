using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's Auto-rearm toggle Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public AutoRearmOrderResult ExecuteSetAutoRearm(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        bool enabled,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new AutoRearmOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        AutoRearmOrderResult result = RobotCommandService.IssueSetAutoRearmOrder(_validatedRobots, enabled, match);
        if (sendFeedbackToGuest && !result.AnyAccepted)
        {
            _sendFeedback(LanFeedbackChannel.Notice, string.IsNullOrEmpty(result.FailureReason) ? "Cannot change Auto-rearm" : result.FailureReason);
        }

        return result;
    }
}
