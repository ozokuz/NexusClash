using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>Right-click Orders given with Shift join the selected Robots' Order queues.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>Raised when an Order is refused where the player clicked, with that screen position.</summary>
    public event System.Action<string, Vector2>? OrderRefusedAtCursor;

    /// <summary>Gives the selected Robots the right-click Order of <paramref name="kind"/>, queued when <paramref name="queued"/>.</summary>
    private void IssueRightClickOrder(MatchOrderKind kind, SideEntity? target, Vector3 point, bool queued, Vector2? cursorPos)
    {
        IReadOnlyList<Robot> robots = _selection.SelectedRobots;
        PingOrder(kind, target, point);
        if (queued)
        {
            IssueQueuedOrderForLocalPlayer(robots, kind, target, point, cursorPos);
            return;
        }

        var building = target as Building;
        switch (kind)
        {
            case MatchOrderKind.Attack when target != null:
                IssueAttackOrderForLocalPlayer(robots, target);
                break;
            case MatchOrderKind.DeliverCargo when building != null:
                IssueDeliverCargoOrderForLocalPlayer(robots, building);
                break;
            case MatchOrderKind.Build when building != null:
                IssueBuildOrderForLocalPlayer(robots, building);
                break;
            case MatchOrderKind.AssignWorker when building != null:
                IssueAssignWorkerOrderForLocalPlayer(robots, building);
                break;
            case MatchOrderKind.Rearm:
                IssueRearmOrderForLocalPlayer(robots, building);
                break;
            case MatchOrderKind.AttackMove:
                IssueAttackMoveOrderForLocalPlayer(robots, point);
                break;
            default:
                IssueMoveOrderForLocalPlayer(robots, point);
                break;
        }
    }

    /// <summary>
    /// Appends an Order of <paramref name="kind"/> to each of <paramref name="robots"/>' Order queues.
    /// A refusal (such as queuing after Assign to Station) shows at <paramref name="cursorPos"/>, or at the mouse.
    /// </summary>
    public QueueOrderResult IssueQueuedOrderForLocalPlayer(
        IReadOnlyList<Robot> robots, MatchOrderKind kind, SideEntity? target, Vector3 point, Vector2? cursorPos = null)
    {
        if (robots == null || robots.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No Robots selected");
        }

        if (IsSpectating)
        {
            return new QueueOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new QueueOrderResult(0, robots.Count, "Match not ready");
        }

        // Refuse at the cursor what the match would refuse for every Robot, with the same message.
        if (!AnyCanTake(robots, kind, out string refusal))
        {
            OrderRefusedAtCursor?.Invoke(refusal, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return new QueueOrderResult(0, robots.Count, refusal);
        }

        if (lan != null && lan.IsLanGuest)
        {
            ActiveMatch?.LanSync?.SendQueuedOrderToHost(robots, kind, target, point);
            return new QueueOrderResult(robots.Count, 0, string.Empty);
        }

        float spacing = GroupSpacing.Configured(ActiveMatch);
        QueueOrderResult result = RobotCommandService.EnqueueOrder(robots, kind, target, point, ActiveMatch, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot queue order" : result.FailureReason;
            OrderRefusedAtCursor?.Invoke(message, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
        }

        return result;
    }

    private static bool AnyCanTake(IReadOnlyList<Robot> robots, MatchOrderKind kind, out string refusal)
    {
        refusal = QueueableOrders.NotQueueableRefusal;
        foreach (Robot robot in robots)
        {
            if (!GodotObject.IsInstanceValid(robot))
            {
                continue;
            }

            if (!QueueableOrders.CanTake(robot.Type, kind, out string reason))
            {
                refusal = reason;
                continue;
            }

            // Nothing can follow a looping order (Assign to Station) already given or queued.
            if (robot.IsBound && !robot.IsRemoteView && robot.Simulation!.EndsWithLoopingOrder(robot.Id))
            {
                refusal = RobotCommandService.QueueAfterLoopingOrderRefusal;
                continue;
            }

            return true;
        }

        return false;
    }
}
