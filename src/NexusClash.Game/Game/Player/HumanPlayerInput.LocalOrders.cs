using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Screens;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>The local player's orders, given to its selected robots from clicks and hotkeys.</summary>
public sealed partial class HumanPlayerInput
{
    public MoveOrderResult IssueMoveOrderForLocalPlayer(IReadOnlyList<Robot> robots, Vector3 worldPoint)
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

        float spacing = GroupSpacing.Configured(ActiveMatch);

        MoveOrderResult result = RobotCommandService.IssueMoveOrder(robots, worldPoint, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(result.FailureReason)
                ? "Destination unreachable"
                : result.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return result;
    }

    public void IssueResourceStationRightClickForLocalPlayer(IReadOnlyList<Robot> robots, Building station, bool altHeld)
    {
        if (altHeld)
        {
            IssueDeliverCargoOrderForLocalPlayer(robots, station);
        }
        else
        {
            IssueAssignWorkerOrderForLocalPlayer(robots, station);
        }
    }

    public AssignWorkerOrderResult IssueAssignWorkerOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0 || station == null)
        {
            return new AssignWorkerOrderResult(0, 0, "Cannot assign Workers");
        }

        if (IsSpectating)
        {
            return new AssignWorkerOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AssignWorkerOrderResult(0, robots.Count, "Match not ready");
        }

        AssignWorkerOrderResult assignResult = RobotCommandService.IssueAssignWorkerOrder(robots, station);
        if (!assignResult.AnyAccepted || assignResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(assignResult.FailureReason)
                ? "Cannot assign Workers"
                : assignResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return assignResult;
    }

    public BuildOrderResult IssueBuildOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building site)
    {
        if (robots == null || robots.Count == 0 || site == null)
        {
            return new BuildOrderResult(0, 0, "Cannot build site");
        }

        if (IsSpectating)
        {
            return new BuildOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new BuildOrderResult(0, robots.Count, "Match not ready");
        }

        BuildOrderResult buildResult = RobotCommandService.IssueBuildOrder(robots, site);
        if (!buildResult.AnyAccepted || buildResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(buildResult.FailureReason)
                ? "Cannot build site"
                : buildResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return buildResult;
    }

    public DeliverCargoOrderResult IssueDeliverCargoOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building station)
    {
        if (robots == null || robots.Count == 0 || station == null)
        {
            return new DeliverCargoOrderResult(0, 0, "Cannot deliver cargo");
        }

        if (IsSpectating)
        {
            return new DeliverCargoOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new DeliverCargoOrderResult(0, robots.Count, "Match not ready");
        }

        DeliverCargoOrderResult deliverResult = RobotCommandService.IssueDeliverCargoOrder(robots, station);
        if (!deliverResult.AnyAccepted || deliverResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(deliverResult.FailureReason)
                ? "Cannot deliver cargo"
                : deliverResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return deliverResult;
    }

    public AttackOrderResult IssueAttackOrderForLocalPlayer(IReadOnlyList<Robot> robots, SideEntity target, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0 || target == null)
        {
            return new AttackOrderResult(0, 0, "Cannot attack target");
        }

        if (IsSpectating)
        {
            return new AttackOrderResult(0, robots.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AttackOrderResult(0, robots.Count, "Match not ready");
        }

        AttackOrderResult attackResult = RobotCommandService.IssueAttackOrder(robots, target, match ?? ActiveMatch);
        if (!attackResult.AnyAccepted || attackResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(attackResult.FailureReason)
                ? "Cannot attack target"
                : attackResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return attackResult;
    }

    public bool IssueRearmOrderForLocalPlayer(IReadOnlyList<Robot> robots, Building? munitionsFactory, MatchController? match = null)
    {
        if (robots == null || robots.Count == 0 || IsSpectating)
        {
            return false;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        RearmOrderResult rearmResult = RobotCommandService.IssueRearmOrder(robots, munitionsFactory, match ?? ActiveMatch);
        if (!rearmResult.AnyAccepted || rearmResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(rearmResult.FailureReason)
                ? "Cannot rearm"
                : rearmResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return rearmResult.AnyAccepted;
    }

    private bool RearmSelectedCombatRobots(MatchController match, bool queued)
    {
        if (!_selection.HasRobotSelection)
        {
            return false;
        }

        IReadOnlyList<Robot> selected = _selection.SelectedRobots;
        bool hasCombatRobot = false;
        for (int i = 0; i < selected.Count; i++)
        {
            Robot r = selected[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Type == RobotType.CombatRobot)
            {
                hasCombatRobot = true;
                break;
            }
        }

        if (!hasCombatRobot)
        {
            return false;
        }

        return queued
            ? IssueQueuedOrderForLocalPlayer(selected, MatchOrderKind.Rearm, null, Vector3.Zero).AnyAccepted
            : IssueRearmOrderForLocalPlayer(selected, null, match);
    }
}
