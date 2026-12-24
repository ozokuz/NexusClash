using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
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

/// <summary>The local player's orders, given to its selected units from clicks and hotkeys.</summary>
public sealed partial class HumanPlayerInput
{
    public MoveOrderResult IssueMoveOrderForLocalPlayer(IReadOnlyList<Unit> units, Vector3 worldPoint)
    {
        if (units == null || units.Count == 0)
        {
            return new MoveOrderResult(0, 0, "No Units selected");
        }

        if (IsSpectating)
        {
            return new MoveOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new MoveOrderResult(0, units.Count, "Match not ready");
        }

        float spacing = GroupSpacing.Configured(ActiveMatch);

        MoveOrderResult result = UnitCommandService.IssueMoveOrder(units, worldPoint, spacing);
        if (!result.AnyAccepted || result.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(result.FailureReason)
                ? "Destination unreachable"
                : result.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return result;
    }

    public void IssueResourceStationRightClickForLocalPlayer(IReadOnlyList<Unit> units, Building station, bool altHeld)
    {
        if (altHeld)
        {
            IssueDeliverCargoOrderForLocalPlayer(units, station);
        }
        else
        {
            IssueAssignWorkerOrderForLocalPlayer(units, station);
        }
    }

    public AssignWorkerOrderResult IssueAssignWorkerOrderForLocalPlayer(IReadOnlyList<Unit> units, Building station)
    {
        if (units == null || units.Count == 0 || station == null)
        {
            return new AssignWorkerOrderResult(0, 0, "Cannot assign Workers");
        }

        if (IsSpectating)
        {
            return new AssignWorkerOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AssignWorkerOrderResult(0, units.Count, "Match not ready");
        }

        AssignWorkerOrderResult assignResult = UnitCommandService.IssueAssignWorkerOrder(units, station);
        if (!assignResult.AnyAccepted || assignResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(assignResult.FailureReason)
                ? "Cannot assign Workers"
                : assignResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return assignResult;
    }

    public BuildOrderResult IssueBuildOrderForLocalPlayer(IReadOnlyList<Unit> units, Building site)
    {
        if (units == null || units.Count == 0 || site == null)
        {
            return new BuildOrderResult(0, 0, "Cannot build site");
        }

        if (IsSpectating)
        {
            return new BuildOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new BuildOrderResult(0, units.Count, "Match not ready");
        }

        BuildOrderResult buildResult = UnitCommandService.IssueBuildOrder(units, site);
        if (!buildResult.AnyAccepted || buildResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(buildResult.FailureReason)
                ? "Cannot build site"
                : buildResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return buildResult;
    }

    public DeliverCargoOrderResult IssueDeliverCargoOrderForLocalPlayer(IReadOnlyList<Unit> units, Building station)
    {
        if (units == null || units.Count == 0 || station == null)
        {
            return new DeliverCargoOrderResult(0, 0, "Cannot deliver cargo");
        }

        if (IsSpectating)
        {
            return new DeliverCargoOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new DeliverCargoOrderResult(0, units.Count, "Match not ready");
        }

        DeliverCargoOrderResult deliverResult = UnitCommandService.IssueDeliverCargoOrder(units, station);
        if (!deliverResult.AnyAccepted || deliverResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(deliverResult.FailureReason)
                ? "Cannot deliver cargo"
                : deliverResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return deliverResult;
    }

    public AttackOrderResult IssueAttackOrderForLocalPlayer(IReadOnlyList<Unit> units, SideEntity target, MatchController? match = null)
    {
        if (units == null || units.Count == 0 || target == null)
        {
            return new AttackOrderResult(0, 0, "Cannot attack target");
        }

        if (IsSpectating)
        {
            return new AttackOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new AttackOrderResult(0, units.Count, "Match not ready");
        }

        AttackOrderResult attackResult = UnitCommandService.IssueAttackOrder(units, target, match ?? ActiveMatch);
        if (!attackResult.AnyAccepted || attackResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(attackResult.FailureReason)
                ? "Cannot attack target"
                : attackResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return attackResult;
    }

    public bool IssueRearmOrderForLocalPlayer(IReadOnlyList<Unit> units, Building? munitionsFactory, MatchController? match = null)
    {
        if (units == null || units.Count == 0 || IsSpectating)
        {
            return false;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        RearmOrderResult rearmResult = UnitCommandService.IssueRearmOrder(units, munitionsFactory, match ?? ActiveMatch);
        if (!rearmResult.AnyAccepted || rearmResult.RejectedCount > 0)
        {
            string message = string.IsNullOrEmpty(rearmResult.FailureReason)
                ? "Cannot rearm"
                : rearmResult.FailureReason;
            OrderRefused?.Invoke(message);
        }

        return rearmResult.AnyAccepted;
    }

    private bool RearmSelectedCombatUnits(MatchController match, bool queued)
    {
        if (!_selection.HasUnitSelection)
        {
            return false;
        }

        IReadOnlyList<Unit> selected = _selection.SelectedUnits;
        bool hasCombatUnit = false;
        for (int i = 0; i < selected.Count; i++)
        {
            Unit r = selected[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.HasMagazine)
            {
                hasCombatUnit = true;
                break;
            }
        }

        if (!hasCombatUnit)
        {
            return false;
        }

        return queued
            ? IssueQueuedOrderForLocalPlayer(selected, MatchOrderKind.Rearm, null, Vector3.Zero).AnyAccepted
            : IssueRearmOrderForLocalPlayer(selected, null, match);
    }
}
