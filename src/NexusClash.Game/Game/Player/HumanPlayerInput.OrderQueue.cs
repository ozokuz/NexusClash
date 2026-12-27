using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>Right-click Orders given with <see cref="GameActions.AddModifier"/> join the selected Units' Order queues.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>Raised when an Order is refused where the player clicked, with that screen position.</summary>
    public event System.Action<string, Vector2>? OrderRefusedAtCursor;

    /// <summary>Gives the selected Units the right-click Order of <paramref name="kind"/>, queued when <paramref name="queued"/>.</summary>
    private void IssueRightClickOrder(MatchOrderKind kind, SideEntity? target, Vector3 point, bool queued, Vector2? cursorPos)
    {
        IReadOnlyList<Unit> units = _selection.SelectedUnits;
        SetRetrainJob(null);
        PingOrder(kind, target, point);
        if (queued)
        {
            IssueQueuedOrderForLocalPlayer(units, kind, target, point, cursorPos);
            return;
        }

        var building = target as Building;
        switch (kind)
        {
            case MatchOrderKind.Attack when target != null:
                IssueAttackOrderForLocalPlayer(units, target);
                break;
            case MatchOrderKind.DeliverCargo when building != null:
                IssueDeliverCargoOrderForLocalPlayer(units, building);
                break;
            case MatchOrderKind.Build when building != null:
                IssueBuildOrderForLocalPlayer(units, building);
                break;
            case MatchOrderKind.AssignWorker when building != null:
                IssueAssignWorkerOrderForLocalPlayer(units, building);
                break;
            case MatchOrderKind.Rearm:
                IssueRearmOrderForLocalPlayer(units, building);
                break;
            case MatchOrderKind.AttackMove:
                IssueAttackMoveOrderForLocalPlayer(units, point);
                break;
            default:
                IssueMoveOrderForLocalPlayer(units, point);
                break;
        }
    }

    /// <summary>
    /// Appends an Order of <paramref name="kind"/> to each of <paramref name="units"/>' Order queues.
    /// A refusal (such as queuing after Assign to Station) shows at <paramref name="cursorPos"/>, or at the mouse.
    /// </summary>
    public QueueOrderResult IssueQueuedOrderForLocalPlayer(
        IReadOnlyList<Unit> units, MatchOrderKind kind, SideEntity? target, Vector3 point, Vector2? cursorPos = null)
    {
        if (units == null || units.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No Units selected");
        }

        if (IsSpectating)
        {
            return new QueueOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new QueueOrderResult(0, units.Count, "Match not ready");
        }

        // Refuse at the cursor what the match would refuse for every Unit, with the same message.
        if (!AnyCanTake(units, kind, out string refusal))
        {
            OrderRefusedAtCursor?.Invoke(refusal, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
            return new QueueOrderResult(0, units.Count, refusal);
        }

        float spacing = GroupSpacing.Configured(ActiveMatch);
        QueueOrderResult result = UnitCommandService.EnqueueOrder(units, kind, target, point, ActiveMatch, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot queue order" : result.FailureReason;
            OrderRefusedAtCursor?.Invoke(message, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
        }

        return result;
    }

    private bool AnyCanTake(IReadOnlyList<Unit> units, MatchOrderKind kind, out string refusal)
    {
        refusal = QueueableOrders.NotQueueableRefusal;
        foreach (Unit unit in units)
        {
            if (!GodotObject.IsInstanceValid(unit))
            {
                continue;
            }

            // What follows a Retrain is for the job the Unit will have by then.
            UnitDefinition? after = unit.ShownDetail?.JobAfterOrders is { } job ? ActiveMatch?.Config.Units.Find(job) : unit.Definition;
            UnitRecord? played = after != null ? ActiveMatch?.Definitions?.GetUnit(after.DefinitionId) : null;
            if (!QueueableOrders.CanTake(after, kind, out string reason, raids: GoodsLieInStores && played?.Stealing != null, hasPack: played?.Pack != null))
            {
                refusal = reason;
                continue;
            }

            // Nothing can follow a looping order (Assign to Station, Crew) already given or queued.
            if (unit.EndsWithLoopingOrder)
            {
                refusal = UnitCommandService.QueueAfterLoopingOrderRefusal;
                continue;
            }

            return true;
        }

        return false;
    }
}
