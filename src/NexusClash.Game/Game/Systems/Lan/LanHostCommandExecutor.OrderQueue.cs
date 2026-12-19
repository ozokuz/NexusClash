using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's queued (Shift) Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public QueueOrderResult ExecuteQueuedOrder(
        MatchController match,
        SideId senderSide,
        MatchOrderKind kind,
        IReadOnlyList<int> robotIds,
        int targetId,
        Vector3 point,
        bool sendFeedbackToGuest)
    {
        match.TryGetBuilding(new EntityId(targetId), out Building? target);
        MatchOrder order = MatchOrder.ForRobots(kind, senderSide, [.. robotIds ?? []], targetId) with
        {
            Point = point.ToNumerics(),
            Spacing = GroupSpacing.Configured(match),
            StoppingDistance = 0.5f,
            Value = MatchOrder.QueuedFlag,
        };
        OrderOutcome outcome = SubmitAndReport(match, senderSide, order, target, LanFeedbackChannel.Notice, sendFeedbackToGuest, out string reason);
        return new QueueOrderResult(outcome.Accepted, outcome.Refused, reason);
    }
}
