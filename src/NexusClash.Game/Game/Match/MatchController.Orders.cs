using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Every order a Side gives passes through <see cref="Submit"/> (ADR 0009): the match checks and
/// applies it, and this controller then updates the views it touched. Each applied order is raised
/// as <see cref="OrderRecorded"/>, stamped with the tick and phase it applied on, so a Replay can
/// record it. Playing a Replay, the match takes its orders from an <see cref="IMatchOrderFeed"/>
/// instead: its Bots don't think, and it ignores any LAN session.
/// </summary>
public sealed partial class MatchController
{
    private IMatchOrderFeed? _orderFeed;
    private bool _inTick;
    private bool _inBotStep;
    private bool _simulationHalted;

    private BotOrderSink? _botOrders;

    /// <summary>Where the seated Bots' orders go: through <see cref="Submit(SideId, MatchOrder, OrderTag)"/>, so they show like any other.</summary>
    public IOrderSink BotOrders => _botOrders ??= new BotOrderSink(this);

    /// <summary>Raised for every order the match applies while it runs, stamped with its tick.</summary>
    public event Action<AppliedOrder>? OrderRecorded;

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

    /// <summary>Submits <paramref name="order"/> as its own Side's: the player's, a Bot's or a recorded one.</summary>
    public OrderOutcome Submit(MatchOrder order, OrderTag tag = default)
    {
        ArgumentNullException.ThrowIfNull(order);
        return Submit(order.Side, order, tag);
    }

    /// <summary>
    /// Submits <paramref name="order"/> from <paramref name="issuer"/> (a LAN Guest's Side, as the Host
    /// authenticated it) to the match, which checks and applies it; then shows what it changed.
    /// </summary>
    public OrderOutcome Submit(SideId issuer, MatchOrder order, OrderTag tag = default)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (!IsInitialized)
        {
            InitializeMatch();
        }

        if (_simulation == null)
        {
            return OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder);
        }

        if (_inTick && !_inBotStep)
        {
            GD.PushWarning($"{order.Kind} order given inside a tick outside the Bot step; a Replay can't place it exactly.");
        }

        List<Robot> robots = ResolveRobots(order.Robots);
        foreach (Robot robot in robots)
        {
            robot.AdoptStagedPose();
        }

        OrderOutcome outcome = _simulation.Submit(issuer, order, tag, _inBotStep ? MatchOrderPhase.Bots : MatchOrderPhase.BetweenTicks);
        if (outcome.Applied)
        {
            ShowApplied(order, outcome, robots);
            if (!_inTick)
            {
                // Inside a tick the view is taken once the tick ends.
                RefreshView();
            }
        }

        return outcome;
    }

    /// <summary>Applies a recorded <paramref name="order"/> through the same path that first applied it.</summary>
    public void ApplyOrder(MatchOrder order) => Submit(order);

    /// <summary>Raises <see cref="OrderRecorded"/> for an order the match applied (wired to the match's own event).</summary>
    private void OnOrderApplied(AppliedOrder applied) => OrderRecorded?.Invoke(applied);

    /// <summary>The views an applied order changed, brought up to date, and what the match still leaves to the game.</summary>
    private void ShowApplied(MatchOrder order, OrderOutcome outcome, List<Robot> robots)
    {
        TryGetBuildingByNetId(order.Target, out Building? building);
        switch (order.Kind)
        {
            case MatchOrderKind.PlaceBuilding:
                AddPlacedSite(order.Side, (BuildingType)order.Value, outcome.Created);
                break;
            case MatchOrderKind.EnqueueRobot or MatchOrderKind.CancelWaitingRobot or MatchOrderKind.PauseRobotFactory:
                NotifyRobotCapChanges();
                building?.RobotFactory?.NotifyProductionChanged();
                break;
            case MatchOrderKind.PauseAutomaticFactory:
                building?.AutomaticFactory?.NotifyProductionChanged();
                break;
            case MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct:
                if (building != null && building.BoundState is BuildingState state)
                {
                    building.SyncView(state);
                }

                ApplyBuildingRemovalsOutsideTick();
                break;
        }

        foreach (Robot robot in robots)
        {
            if (GodotObject.IsInstanceValid(robot) && robot.SimulationState is RobotState state)
            {
                robot.SyncView(state);
            }
        }

        PlayTickEvents();
    }

    /// <summary>The view of Construction site <paramref name="site"/> the match just started.</summary>
    private void AddPlacedSite(SideId side, BuildingType type, EntityId site)
    {
        if (_simulation == null || Config == null || !_simulation.TryGetBuilding(site, out BuildingState state))
        {
            return;
        }

        Node container = BuildingsContainer ?? (Node)this;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{side}_{type}",
            state.Position.ToGodot(),
            side,
            type,
            Config,
            container,
            startUnderConstruction: true);
        building.Bind(_simulation, site);
        RegisterBuilding(building);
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

    private sealed class BotOrderSink(MatchController match) : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order) => match.Submit(issuer, order);
    }
}
