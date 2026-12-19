using System;
using System.Collections.Generic;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The one way in for orders (ADR 0009): local input, LAN Guests (through the Host, which only says
/// which Side a peer controls), Bots and Replays all call <see cref="Submit"/>. It checks the order
/// (the match has not ended, the issuer is not Defeated, owns every Robot and building it names, sees
/// its target, can afford it, may place there), applies it at once, and answers with a tagged
/// <see cref="OrderOutcome"/>. Applied orders and every outcome are collected for the tick's
/// <see cref="TickResult"/>. Orders a Robot later takes off its own queue follow from the queued
/// order already applied, so they are never submitted again.
/// </summary>
public sealed partial class Match
{
    private readonly List<AppliedOrder> _appliedOrders = new();
    private readonly List<OrderOutcome> _orderOutcomes = new();

    /// <summary>Match result questions validation still asks the game (until #19); none means no end and no Defeats.</summary>
    public IInterimOrderQueries? OrderQueries { get; set; }

    /// <summary>Raised for every order <see cref="Submit"/> applied, as it applies: what a Replay records.</summary>
    public event Action<AppliedOrder>? OrderApplied;

    /// <summary>
    /// Checks <paramref name="order"/> from <paramref name="issuer"/> and, when accepted, applies it now,
    /// stamped with the current tick and <paramref name="phase"/>.
    /// </summary>
    public OrderOutcome Submit(SideId issuer, MatchOrder order, OrderTag tag = default, MatchOrderPhase phase = MatchOrderPhase.BetweenTicks)
    {
        ArgumentNullException.ThrowIfNull(order);
        OrderRejection rejection = ValidateIssuer(issuer, order);
        OrderOutcome outcome = rejection != OrderRejection.None
            ? OrderOutcome.Refuse(tag, order.Kind, rejection, order.Robots.Count)
            : ValidateAndApply(issuer, order, tag);
        _orderOutcomes.Add(outcome);
        if (outcome.Applied)
        {
            AppliedOrder applied = new(_tick, phase, order);
            _appliedOrders.Add(applied);
            OrderApplied?.Invoke(applied);
        }

        return outcome;
    }

    private OrderRejection ValidateIssuer(SideId issuer, MatchOrder order)
    {
        if (OrderQueries != null && OrderQueries.HasMatchEnded)
        {
            return OrderRejection.MatchEnded;
        }

        if (order.Side != issuer)
        {
            return OrderRejection.NotOwned;
        }

        return OrderQueries != null && OrderQueries.IsDefeated(issuer) ? OrderRejection.SideDefeated : OrderRejection.None;
    }

    private OrderOutcome ValidateAndApply(SideId issuer, MatchOrder order, OrderTag tag)
    {
        if (order.IsQueued)
        {
            return SubmitQueued(issuer, order, tag);
        }

        return order.Kind switch
        {
            MatchOrderKind.Move or MatchOrderKind.AttackMove => SubmitGroupMove(issuer, order, tag),
            MatchOrderKind.AssignWorker or MatchOrderKind.DeliverCargo or MatchOrderKind.Build => SubmitWorkerOrder(issuer, order, tag),
            MatchOrderKind.Attack => SubmitAttack(issuer, order, tag),
            MatchOrderKind.Rearm => SubmitRearm(issuer, order, tag),
            MatchOrderKind.SetAutoRearm => SubmitSetAutoRearm(issuer, order, tag),
            MatchOrderKind.PlaceBuilding => SubmitPlaceBuilding(issuer, order, tag),
            MatchOrderKind.EnqueueRobot or MatchOrderKind.CancelWaitingRobot
                or MatchOrderKind.PauseRobotFactory or MatchOrderKind.PauseAutomaticFactory => SubmitFactoryOrder(issuer, order, tag),
            MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish => SubmitRemoval(issuer, order, tag),

            // The Defeat itself is the game's until the match result moves in (#19).
            MatchOrderKind.Surrender => new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1),
            _ => OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder),
        };
    }

    /// <summary>
    /// The live Robots <paramref name="order"/> names, each once, in order; <see cref="OrderRejection.NotOwned"/>
    /// when any of them is another Side's, <see cref="OrderRejection.NoRobots"/> when none is left.
    /// Dead or unknown ids are skipped: a Robot may die between the order and its tick.
    /// </summary>
    private OrderRejection ResolveOwnRobots(SideId issuer, MatchOrder order, out List<RobotState> robots)
    {
        robots = new List<RobotState>(order.Robots.Count);
        foreach (int id in order.Robots)
        {
            if (!_robotsById.TryGetValue(new EntityId(id), out RobotState? robot) || !robot.IsAlive)
            {
                continue;
            }

            if (robot.Side != issuer)
            {
                return OrderRejection.NotOwned;
            }

            if (!robots.Contains(robot))
            {
                robots.Add(robot);
            }
        }

        return robots.Count > 0 ? OrderRejection.None : OrderRejection.NoRobots;
    }

    /// <summary>Counts each Robot's answer into one outcome: the last refusal is the reason given.</summary>
    private sealed class RobotTally(OrderTag tag, MatchOrderKind kind)
    {
        private int _accepted;
        private int _refused;
        private OrderRejection _last;

        public void Accept() => _accepted++;

        public void Refuse(OrderRejection rejection)
        {
            _refused++;
            _last = rejection;
        }

        public void Add(OrderRejection rejection)
        {
            if (rejection == OrderRejection.None)
            {
                Accept();
            }
            else
            {
                Refuse(rejection);
            }
        }

        public OrderOutcome Outcome() => new(tag, kind, _last, EntityId.None, _accepted, _refused);
    }
}
