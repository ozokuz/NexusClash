using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Validates and queues a Guest's queued Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public QueueOrderResult ExecuteQueuedOrder(
        MatchController match,
        SideId senderSide,
        MatchOrderKind kind,
        IReadOnlyList<int> robotNetIds,
        int targetNetId,
        Vector3 point,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new QueueOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        if (!QueueableOrders.IsQueueable(kind))
        {
            return Refuse(QueueableOrders.NotQueueableRefusal, sendFeedbackToGuest);
        }

        SideEntity? target = null;
        if (targetNetId > 0 && (!match.TryGetEntityByNetId(targetNetId, out target) || target == null || !target.IsAlive))
        {
            return Refuse("Invalid target", sendFeedbackToGuest);
        }

        string targetError = kind switch
        {
            MatchOrderKind.Move or MatchOrderKind.AttackMove => string.Empty,
            MatchOrderKind.Attack when target == null || MatchController.AreAllied(match, target.Side, senderSide) => "Cannot attack friendly entity",
            MatchOrderKind.Attack when match.FogOfWar != null && match.FogOfWar.IsInitialized && !match.FogOfWar.CanSideTargetEntity(senderSide, target)
                => "Target not visible",
            MatchOrderKind.Attack => string.Empty,
            MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo or MatchOrderKind.Rearm
                when target != null && target.Side != senderSide => "Cannot order Robots to an enemy building",
            MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo when target == null => "Invalid target",
            _ => string.Empty,
        };
        if (targetError.Length > 0)
        {
            return Refuse(targetError, sendFeedbackToGuest);
        }

        float spacing = GroupSpacing.Configured(match);
        QueueOrderResult result = RobotCommandService.EnqueueOrder(_validatedRobots, kind, target, point, match, spacing);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            _sendFeedback(LanFeedbackChannel.Notice, string.IsNullOrEmpty(result.FailureReason) ? "Cannot queue order" : result.FailureReason);
        }

        return result;
    }

    private QueueOrderResult Refuse(string reason, bool sendFeedbackToGuest)
    {
        if (sendFeedbackToGuest)
        {
            _sendFeedback(LanFeedbackChannel.Notice, reason);
        }

        return new QueueOrderResult(0, _validatedRobots.Count, reason);
    }
}
