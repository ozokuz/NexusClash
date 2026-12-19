using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Orders;

namespace NexusClash.Match;

/// <summary>
/// Every order a Side gives passes through here (ADR 0009): the order paths report it with
/// <see cref="RecordOrder"/>, stamped with the tick and phase it applied on, so a Replay can record
/// it. Playing a Replay, the match takes its orders from an <see cref="IMatchOrderFeed"/> instead:
/// its Bots don't think, and it ignores any LAN session.
/// </summary>
public sealed partial class MatchController
{
    private IMatchOrderFeed? _orderFeed;
    private bool _inTick;
    private bool _inBotStep;
    private bool _simulationHalted;

    /// <summary>Raised for every order a Side gives while the match runs, stamped with its tick.</summary>
    public event Action<RecordedOrder>? OrderRecorded;

    /// <summary>True while the match plays recorded orders (a Replay) instead of taking new ones.</summary>
    public bool IsPlayingRecordedOrders => _orderFeed != null;

    /// <summary>True while a tick runs; orders given now outside the Bot step can't be recorded exactly, so the Bot waits for its step.</summary>
    public bool IsInTick => _inTick;

    /// <summary>True once <see cref="HaltSimulation"/> stopped the match for good.</summary>
    public bool IsSimulationHalted => _simulationHalted;

    /// <summary>
    /// Plays the orders <paramref name="feed"/> gives instead of taking new ones; call before the
    /// match initializes. Seated Bots stay idle.
    /// </summary>
    public void PlayOrdersFrom(IMatchOrderFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        _orderFeed = feed;
        SetBotEnabled(false);
    }

    /// <summary>Stops the simulation for good, even within a run of ticks: no further tick runs.</summary>
    public void HaltSimulation() => _simulationHalted = true;

    /// <summary>Called by every order path as it applies <paramref name="order"/>.</summary>
    public void RecordOrder(MatchOrder order)
    {
        if (OrderRecorded == null || HasMatchEnded || _orderRecordingSuppressed > 0)
        {
            return;
        }

        if (_inTick && !_inBotStep)
        {
            GD.PushWarning($"{order.Kind} order given inside a tick outside the Bot step; a Replay can't place it exactly.");
        }

        OrderRecorded.Invoke(new RecordedOrder(_currentTick, _inBotStep ? MatchOrderPhase.Bots : MatchOrderPhase.BetweenTicks, order));
    }

    /// <summary>Applies a recorded <paramref name="order"/> through the same path that first applied it.</summary>
    public void ApplyOrder(MatchOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        List<Robot> robots = ResolveRobots(order.Robots);
        TryGetEntityByNetId(order.Target, out SideEntity? target);
        var building = target as Building;
        if (order.IsQueued)
        {
            ApplyQueuedOrder(order, robots, target);
            return;
        }

        switch (order.Kind)
        {
            case MatchOrderKind.Move:
                RobotCommandService.IssueMoveOrder(robots, order.Point, order.Spacing, order.StoppingDistance);
                break;
            case MatchOrderKind.AttackMove:
                RobotCommandService.IssueAttackMoveOrder(robots, order.Point, order.Spacing, order.StoppingDistance);
                break;
            case MatchOrderKind.AssignWorker when building != null:
                RobotCommandService.IssueAssignWorkerOrder(robots, building);
                break;
            case MatchOrderKind.Build when building != null:
                RobotCommandService.IssueBuildOrder(robots, building);
                break;
            case MatchOrderKind.DeliverCargo when building != null:
                RobotCommandService.IssueDeliverCargoOrder(robots, building);
                break;
            case MatchOrderKind.Attack:
                RobotCommandService.IssueAttackOrder(robots, target, this);
                break;
            case MatchOrderKind.Rearm when order.Target == 0 || building != null:
                RobotCommandService.IssueRearmOrder(robots, building, this);
                break;
            case MatchOrderKind.SetAutoRearm:
                RobotCommandService.IssueSetAutoRearmOrder(robots, order.Value != 0, this);
                break;
            case MatchOrderKind.PlaceBuilding:
                BuildingPlacementService.TryPlaceBuilding(order.Side, (BuildingType)order.Value, order.Point, out _, out _, this);
                break;
            case MatchOrderKind.EnqueueRobot:
                building?.RobotFactory?.EnqueueRobot((RobotType)order.Value, this);
                break;
            case MatchOrderKind.CancelWaitingRobot:
                building?.RobotFactory?.RemoveWaitingEntry(order.Value, this);
                break;
            case MatchOrderKind.PauseRobotFactory:
                building?.RobotFactory?.SetPaused(order.Value != 0, this);
                break;
            case MatchOrderKind.PauseAutomaticFactory:
                building?.AutomaticFactory?.SetPaused(order.Value != 0);
                break;
            case MatchOrderKind.Surrender:
                Surrender(order.Side);
                break;
            case MatchOrderKind.Deconstruct:
                BuildingRemovalService.TryDeconstruct(building, this, out _);
                break;
            case MatchOrderKind.CancelDeconstruct:
                BuildingRemovalService.TryCancelDeconstruct(building, this, out _);
                break;
            case MatchOrderKind.Demolish:
                BuildingRemovalService.TryDemolish(building, this, out _);
                break;
        }
    }

    private List<Robot> ResolveRobots(IReadOnlyList<int> netIds)
    {
        List<Robot> robots = new(netIds.Count);
        foreach (int netId in netIds)
        {
            if (TryGetRobotByNetId(netId, out Robot? robot) && robot != null)
            {
                robots.Add(robot);
            }
        }

        return robots;
    }

    private void FeedOrders(MatchOrderPhase phase) => _orderFeed?.FeedOrders(this, phase);
}
