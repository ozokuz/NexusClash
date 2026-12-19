using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Runs a Guest's commands on the LAN Host. The Host only authenticates which Side the Guest plays
/// (<c>senderSide</c>); every rule check is the match's, through <see cref="MatchController.Submit(SideId, MatchOrder, OrderTag)"/>.
/// Refusals go back to the Guest worded from the outcome.
/// </summary>
internal sealed partial class LanHostCommandExecutor
{
    private readonly Action<LanFeedbackChannel, string> _sendFeedback;
    private readonly Action<bool, PlacementRejection, string, Vector3, bool> _sendPlacementOutcome;
    private readonly Action _sendSnapshot;

    public LanHostCommandExecutor(
        Action<LanFeedbackChannel, string> sendFeedbackAction,
        Action<bool, PlacementRejection, string, Vector3, bool> sendPlacementOutcomeAction,
        Action sendSnapshotAction)
    {
        _sendFeedback = sendFeedbackAction;
        _sendPlacementOutcome = sendPlacementOutcomeAction;
        _sendSnapshot = sendSnapshotAction;
    }

    public MoveOrderResult ExecuteMoveOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        Vector3 targetPoint,
        bool sendFeedbackToGuest) =>
        ExecuteGroupMove(MatchOrderKind.Move, match, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);

    public bool ExecutePlaceBuilding(
        MatchController match,
        SideId senderSide,
        BuildingType buildingType,
        Vector3 worldPosition,
        bool keepPlacing,
        [NotNullWhen(true)] out Building? placedBuilding,
        out PlacementValidationResult validation,
        bool sendOutcomeToGuest)
    {
        bool accepted = BuildingPlacementService.TryPlaceBuilding(
            senderSide, buildingType, worldPosition, out placedBuilding, out validation, match);

        if (sendOutcomeToGuest)
        {
            _sendPlacementOutcome(accepted, validation.Reason, validation.Message, validation.PlacementPosition, keepPlacing);
            if (accepted)
            {
                _sendSnapshot();
            }
        }

        return accepted;
    }

    public AssignWorkerOrderResult ExecuteAssignWorker(
        MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest)
    {
        OrderOutcome outcome = SubmitForRobots(MatchOrderKind.AssignWorker, match, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest, out string reason);
        return new AssignWorkerOrderResult(outcome.Accepted, outcome.Refused, reason);
    }

    public BuildOrderResult ExecuteBuildOrder(
        MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, int siteNetId, bool sendFeedbackToGuest)
    {
        OrderOutcome outcome = SubmitForRobots(MatchOrderKind.Build, match, senderSide, robotNetIds, siteNetId, sendFeedbackToGuest, out string reason);
        return new BuildOrderResult(outcome.Accepted, outcome.Refused, reason);
    }

    public DeliverCargoOrderResult ExecuteDeliverCargo(
        MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest)
    {
        OrderOutcome outcome = SubmitForRobots(MatchOrderKind.DeliverCargo, match, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest, out string reason);
        return new DeliverCargoOrderResult(outcome.Accepted, outcome.Refused, reason);
    }

    public AttackOrderResult ExecuteAttackOrder(
        MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, int targetNetId, bool sendFeedbackToGuest)
    {
        OrderOutcome outcome = SubmitForRobots(MatchOrderKind.Attack, match, senderSide, robotNetIds, targetNetId, sendFeedbackToGuest, out string reason);
        return new AttackOrderResult(outcome.Accepted, outcome.Refused, reason);
    }

    public RearmOrderResult ExecuteRearmOrder(
        MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, int munitionsFactoryNetId, bool sendFeedbackToGuest)
    {
        OrderOutcome outcome = SubmitForRobots(
            MatchOrderKind.Rearm, match, senderSide, robotNetIds, Math.Max(0, munitionsFactoryNetId), sendFeedbackToGuest, out string reason);
        return new RearmOrderResult(outcome.Accepted, outcome.Refused, reason);
    }

    public bool ExecuteToggleFactoryPause(MatchController match, SideId senderSide, int buildingNetId, bool sendFeedbackToGuest)
    {
        match.TryGetBuilding(new EntityId(buildingNetId), out Building? building);
        bool automatic = building != null && building.IsAutomaticFactory && building.AutomaticFactory != null;
        bool paused = automatic ? building!.AutomaticFactory!.IsPaused : building?.RobotFactory?.IsPaused ?? false;
        MatchOrderKind kind = automatic ? MatchOrderKind.PauseAutomaticFactory : MatchOrderKind.PauseRobotFactory;
        return SubmitForBuilding(kind, match, senderSide, buildingNetId, paused ? 0 : 1, sendFeedbackToGuest);
    }

    public bool ExecuteRobotFactoryEnqueue(MatchController match, SideId senderSide, int buildingNetId, RobotType robotType, bool sendFeedbackToGuest) =>
        SubmitForBuilding(MatchOrderKind.EnqueueRobot, match, senderSide, buildingNetId, (int)robotType, sendFeedbackToGuest);

    public bool ExecuteRobotFactoryCancelWaiting(MatchController match, SideId senderSide, int buildingNetId, int waitingIndex, bool sendFeedbackToGuest) =>
        SubmitForBuilding(MatchOrderKind.CancelWaitingRobot, match, senderSide, buildingNetId, waitingIndex, sendFeedbackToGuest);

    private MoveOrderResult ExecuteGroupMove(
        MatchOrderKind kind, MatchController match, SideId senderSide, IReadOnlyList<int> robotNetIds, Vector3 targetPoint, bool sendFeedbackToGuest)
    {
        var order = MatchOrder.GroupMove(
            kind, senderSide, [.. robotNetIds ?? []], targetPoint.ToNumerics(), GroupSpacing.Configured(match), 0.5f);
        OrderOutcome outcome = SubmitAndReport(match, senderSide, order, null, LanFeedbackChannel.Notice, sendFeedbackToGuest, out string reason);
        return new MoveOrderResult(outcome.Accepted, outcome.Refused, reason, Array.Empty<Vector3>());
    }

    private OrderOutcome SubmitForRobots(
        MatchOrderKind kind,
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int>? robotNetIds,
        int targetNetId,
        bool sendFeedbackToGuest,
        out string reason)
    {
        match.TryGetBuilding(new EntityId(targetNetId), out Building? target);
        var order = MatchOrder.ForRobots(kind, senderSide, [.. robotNetIds ?? []], targetNetId);
        return SubmitAndReport(match, senderSide, order, target, LanFeedbackChannel.Notice, sendFeedbackToGuest, out reason);
    }

    private bool SubmitForBuilding(MatchOrderKind kind, MatchController match, SideId senderSide, int buildingNetId, int value, bool sendFeedbackToGuest)
    {
        match.TryGetBuilding(new EntityId(buildingNetId), out Building? building);
        var order = MatchOrder.ForBuilding(kind, senderSide, buildingNetId, value);
        LanFeedbackChannel channel = kind is MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish
            ? LanFeedbackChannel.Cursor
            : LanFeedbackChannel.Notice;
        OrderOutcome outcome = SubmitAndReport(match, senderSide, order, building, channel, sendFeedbackToGuest, out _);
        if (outcome.Applied && sendFeedbackToGuest)
        {
            _sendSnapshot();
        }

        return outcome.Applied;
    }

    /// <summary>Submits <paramref name="order"/> as <paramref name="senderSide"/>'s and tells the Guest what was refused.</summary>
    private OrderOutcome SubmitAndReport(
        MatchController match,
        SideId senderSide,
        MatchOrder order,
        Building? target,
        LanFeedbackChannel channel,
        bool sendFeedbackToGuest,
        out string reason)
    {
        OrderOutcome outcome = match.Submit(senderSide, order);
        reason = OrderRejectionText.Format(outcome, target, order.IsQueued);
        if (sendFeedbackToGuest && reason.Length > 0)
        {
            _sendFeedback(channel, reason);
        }

        return outcome;
    }
}
