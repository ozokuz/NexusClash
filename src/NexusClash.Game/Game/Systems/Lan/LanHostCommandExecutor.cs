using NexusClash.Simulation.Buildings;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Validates ownership and executes Guest commands authoritatively on the LAN Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    private readonly List<Robot> _validatedRobots = new();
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
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new MoveOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError, Array.Empty<Vector3>());
        }

        float spacing = GroupSpacing.Configured(match);
        MoveOrderResult result = RobotCommandService.IssueMoveOrder(_validatedRobots, targetPoint, spacing);

        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Destination unreachable" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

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
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        int stationNetId,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new AssignWorkerOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        if (!match.TryGetBuildingByNetId(stationNetId, out Building? station) || station == null || !station.IsAlive)
        {
            const string reason = "Invalid Resource Station";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new AssignWorkerOrderResult(0, _validatedRobots.Count, reason);
        }

        if (station.Side != senderSide)
        {
            const string reason = "Cannot assign to enemy building";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new AssignWorkerOrderResult(0, _validatedRobots.Count, reason);
        }

        AssignWorkerOrderResult result = RobotCommandService.IssueAssignWorkerOrder(_validatedRobots, station);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot assign Workers" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

    public BuildOrderResult ExecuteBuildOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        int siteNetId,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new BuildOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        if (!match.TryGetBuildingByNetId(siteNetId, out Building? site) || site == null || !site.IsAlive)
        {
            const string reason = "Invalid Construction site";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new BuildOrderResult(0, _validatedRobots.Count, reason);
        }

        if (site.Side != senderSide)
        {
            const string reason = "Cannot build enemy building";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new BuildOrderResult(0, _validatedRobots.Count, reason);
        }

        BuildOrderResult result = RobotCommandService.IssueBuildOrder(_validatedRobots, site);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot build site" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

    public DeliverCargoOrderResult ExecuteDeliverCargo(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        int stationNetId,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new DeliverCargoOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        if (!match.TryGetBuildingByNetId(stationNetId, out Building? station) || station == null || !station.IsAlive)
        {
            const string reason = "Invalid Resource Station";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new DeliverCargoOrderResult(0, _validatedRobots.Count, reason);
        }

        if (station.Side != senderSide)
        {
            const string reason = "Cannot deliver to enemy building";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new DeliverCargoOrderResult(0, _validatedRobots.Count, reason);
        }

        DeliverCargoOrderResult result = RobotCommandService.IssueDeliverCargoOrder(_validatedRobots, station);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot deliver cargo" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

    public bool ExecuteToggleFactoryPause(MatchController match, SideId senderSide, int buildingNetId, bool sendFeedbackToGuest)
    {
        if (!TryValidateOwnedOperationalFactory(match, senderSide, buildingNetId, requireRobotFactory: false, out Building? building, out string error))
        {
            if (sendFeedbackToGuest && !string.IsNullOrEmpty(error))
            {
                _sendFeedback(LanFeedbackChannel.Notice, error);
            }

            return false;
        }

        if (building!.IsAutomaticFactory && building.AutomaticFactory != null)
        {
            building.AutomaticFactory.TogglePaused();
        }
        else if (building.IsRobotFactory && building.RobotFactory != null)
        {
            building.RobotFactory.TogglePaused(match);
        }
        else
        {
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, "Invalid Factory");
            }

            return false;
        }

        if (sendFeedbackToGuest)
        {
            _sendSnapshot();
        }

        return true;
    }

    public bool ExecuteRobotFactoryEnqueue(MatchController match, SideId senderSide, int buildingNetId, RobotType robotType, bool sendFeedbackToGuest)
    {
        if (robotType != RobotType.Worker && robotType != RobotType.CombatRobot)
        {
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, "Invalid Robot type");
            }

            return false;
        }

        if (!TryValidateOwnedOperationalFactory(match, senderSide, buildingNetId, requireRobotFactory: true, out Building? building, out string error))
        {
            if (sendFeedbackToGuest && !string.IsNullOrEmpty(error))
            {
                _sendFeedback(LanFeedbackChannel.Notice, error);
            }

            return false;
        }

        bool accepted = building!.RobotFactory!.EnqueueRobot(robotType, match);
        if (accepted && sendFeedbackToGuest)
        {
            _sendSnapshot();
        }

        return accepted;
    }

    public bool ExecuteRobotFactoryCancelWaiting(MatchController match, SideId senderSide, int buildingNetId, int waitingIndex, bool sendFeedbackToGuest)
    {
        if (!TryValidateOwnedOperationalFactory(match, senderSide, buildingNetId, requireRobotFactory: true, out Building? building, out string error))
        {
            if (sendFeedbackToGuest && !string.IsNullOrEmpty(error))
            {
                _sendFeedback(LanFeedbackChannel.Notice, error);
            }

            return false;
        }

        bool removed = building!.RobotFactory!.RemoveWaitingEntry(waitingIndex, match);
        if (removed && sendFeedbackToGuest)
        {
            _sendSnapshot();
        }

        return removed;
    }

    public AttackOrderResult ExecuteAttackOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        int targetNetId,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new AttackOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        if (!match.TryGetEntityByNetId(targetNetId, out SideEntity? target) || target == null || !target.IsAlive)
        {
            const string reason = "Invalid target";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new AttackOrderResult(0, _validatedRobots.Count, reason);
        }

        if (target.Side == senderSide)
        {
            const string reason = "Cannot attack friendly entity";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new AttackOrderResult(0, _validatedRobots.Count, reason);
        }

        if (match.FogOfWar != null && match.FogOfWar.IsInitialized && !match.FogOfWar.CanSideTargetEntity(senderSide, target))
        {
            const string reason = "Target not visible";
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Notice, reason);
            }

            return new AttackOrderResult(0, _validatedRobots.Count, reason);
        }

        AttackOrderResult result = RobotCommandService.IssueAttackOrder(_validatedRobots, target, match);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot attack target" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

    public RearmOrderResult ExecuteRearmOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        int munitionsFactoryNetId,
        bool sendFeedbackToGuest)
    {
        if (!ValidateOwnedRobots(match, senderSide, robotNetIds, sendFeedbackToGuest, out int unauthorizedCount, out string ownershipError))
        {
            return new RearmOrderResult(0, Mathf.Max(1, unauthorizedCount), ownershipError);
        }

        Building? targetFactory = null;
        if (munitionsFactoryNetId > 0)
        {
            if (!match.TryGetBuildingByNetId(munitionsFactoryNetId, out targetFactory)
                || targetFactory == null || !targetFactory.IsAlive || targetFactory.Type != BuildingType.MunitionsFactory)
            {
                const string reason = "Not a Munitions Factory";
                if (sendFeedbackToGuest)
                {
                    _sendFeedback(LanFeedbackChannel.Notice, reason);
                }

                return new RearmOrderResult(0, _validatedRobots.Count, reason);
            }

            if (targetFactory.Side != senderSide)
            {
                const string reason = "Cannot rearm at enemy building";
                if (sendFeedbackToGuest)
                {
                    _sendFeedback(LanFeedbackChannel.Notice, reason);
                }

                return new RearmOrderResult(0, _validatedRobots.Count, reason);
            }
        }

        RearmOrderResult result = RobotCommandService.IssueRearmOrder(_validatedRobots, targetFactory, match);
        if (sendFeedbackToGuest && (!result.AnyAccepted || result.RejectedCount > 0))
        {
            string message = string.IsNullOrEmpty(result.FailureReason) ? "Cannot rearm" : result.FailureReason;
            _sendFeedback(LanFeedbackChannel.Notice, message);
        }

        return result;
    }

    private bool ValidateOwnedRobots(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int>? robotNetIds,
        bool sendFeedbackToGuest,
        out int unauthorizedCount,
        out string failureReason)
    {
        _validatedRobots.Clear();
        unauthorizedCount = 0;
        failureReason = string.Empty;

        if (robotNetIds != null)
        {
            for (int i = 0; i < robotNetIds.Count; i++)
            {
                if (match.TryGetRobotByNetId(robotNetIds[i], out Robot? robot)
                    && robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive)
                {
                    if (robot.Side == senderSide)
                    {
                        if (!_validatedRobots.Contains(robot))
                        {
                            _validatedRobots.Add(robot);
                        }
                    }
                    else
                    {
                        unauthorizedCount++;
                    }
                }
            }
        }

        if (_validatedRobots.Count > 0)
        {
            return true;
        }

        failureReason = unauthorizedCount > 0 ? "Cannot command enemy Robots" : "No valid Robots selected";
        if (sendFeedbackToGuest)
        {
            _sendFeedback(LanFeedbackChannel.Notice, failureReason);
        }

        return false;
    }

    private static bool TryValidateOwnedOperationalFactory(
        MatchController match,
        SideId senderSide,
        int buildingNetId,
        bool requireRobotFactory,
        out Building? building,
        out string error)
    {
        building = null;
        error = string.Empty;

        if (!match.TryGetBuildingByNetId(buildingNetId, out Building? candidate) || candidate == null || !candidate.IsAlive)
        {
            error = "Invalid Factory";
            return false;
        }

        if (candidate.Side != senderSide)
        {
            error = "Cannot control enemy Factory";
            return false;
        }

        if (!candidate.IsOperational)
        {
            error = "Factory not operational";
            return false;
        }

        if (requireRobotFactory)
        {
            if (!candidate.IsRobotFactory || candidate.RobotFactory == null)
            {
                error = "Invalid Robot Factory";
                return false;
            }
        }
        else if (!candidate.IsFactory)
        {
            error = "Invalid Factory";
            return false;
        }

        building = candidate;
        return true;
    }
}
