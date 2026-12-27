using System;
using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// Every order a Side gives passes through <see cref="Submit(SideId, MatchOrder, Action{OrderOutcome}?)"/>
/// (ADR 0009): the match queues it with a fresh tag and checks and applies it on the next tick
/// boundary; the tick's <see cref="TickResult"/> brings its outcome back to the caller. On a LAN
/// Guest the same call sends the order to the Host (<see cref="LanMatchSync.SendOrderToHost"/>),
/// whose outcome comes back under the same tag through <see cref="AnswerForwardedOrder"/>. Each applied
/// order is raised as <see cref="OrderRecorded"/>. Playing a Replay, the match takes its orders from
/// the Replay's order source instead: its Bots don't think, and it ignores any LAN session.
/// </summary>
public sealed partial class MatchController
{
    private readonly Dictionary<uint, Action<OrderOutcome>> _answers = new();
    private IOrderSource? _recordedOrders;
    private IReadOnlyList<SideId> _recordedSidesKnowingEnemyHqs = [];
    private uint _nextOrderTag = 1;
    private bool _inTick;
    private bool _simulationHalted;

    /// <summary>Raised with the worded reason when an order this match's player gave was refused.</summary>
    public event Action<string>? OrderRefused;

    /// <summary>Raised for every order the match applied in a tick, stamped with its tick and phase.</summary>
    public event Action<AppliedOrder>? OrderRecorded;

    /// <summary>True while the match plays recorded orders (a Replay) instead of taking new ones.</summary>
    public bool IsPlayingRecordedOrders => _recordedOrders != null;

    /// <summary>True while a tick runs.</summary>
    public bool IsInTick => _inTick;

    /// <summary>True once <see cref="HaltSimulation"/> stopped the match for good.</summary>
    public bool IsSimulationHalted => _simulationHalted;

    /// <summary>
    /// Plays the orders <paramref name="recorded"/> gives instead of taking new ones, on a match
    /// whose Fog of war starts with <paramref name="sidesKnowingEnemyHqs"/> knowing the enemy
    /// starting HQs as the recorded match did and whose neutral things and events follow
    /// <paramref name="eventSeed"/> and <paramref name="usedCentres"/>; call before the match initializes. No Bot is seated.
    /// </summary>
    public void PlayOrdersFrom(IOrderSource recorded, IReadOnlyList<SideId> sidesKnowingEnemyHqs, int eventSeed, IReadOnlyList<DefinitionId>? usedCentres = null)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(sidesKnowingEnemyHqs);
        _recordedOrders = recorded;
        _recordedSidesKnowingEnemyHqs = sidesKnowingEnemyHqs;
        RecordedEventSeed = eventSeed;
        _recordedUsedCentres = usedCentres ?? [];
        SetBotEnabled(false);
    }

    /// <summary>
    /// True when the debug menu's orders may be given: the match runs here, plays no Replay and has
    /// no LAN session, so no human Guest plays it.
    /// </summary>
    public bool AllowsDebugOrders => _simulation != null && !IsPlayingRecordedOrders && !(ActiveLanSession?.IsLanMatch ?? false);

    /// <summary>
    /// Gives debug order <paramref name="order"/> and runs the tick it applies in, so the tool acts at
    /// once; the Replay records it like any order. Returns its outcome, or null when
    /// <see cref="AllowsDebugOrders"/> is false or a tick runs.
    /// </summary>
    public OrderOutcome? GiveDebugOrder(MatchOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (!order.Kind.IsDebug() || !AllowsDebugOrders || _inTick)
        {
            return null;
        }

        OrderOutcome? outcome = null;
        Submit(order, answer => outcome = answer);
        RunTicks(1);
        return outcome;
    }

    /// <summary>Stops the simulation for good, even within a run of ticks: no further tick runs.</summary>
    public void HaltSimulation() => _simulationHalted = true;

    /// <summary>
    /// Submits <paramref name="order"/> from the local player's Seat when it gives Orders for its Side, else from the Seat of that Side; <paramref name="answered"/> hears its outcome
    /// once its tick ran.
    /// </summary>
    public OrderTag Submit(MatchOrder order, Action<OrderOutcome>? answered = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        return Submit(Controls(order.Side) ? SeatSide : order.Side, order, answered);
    }

    /// <summary>
    /// Queues <paramref name="order"/> from the Seat of <paramref name="issuer"/> (a LAN Guest's, as the Host
    /// authenticated it) for the next tick; <paramref name="answered"/> hears the match's outcome once
    /// that tick ran. Returns the tag the outcome carries. A Replay being played takes no orders, and
    /// a LAN match no debug orders: both are refused at once.
    /// </summary>
    public OrderTag Submit(SideId issuer, MatchOrder order, Action<OrderOutcome>? answered = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (!IsInitialized)
        {
            InitializeMatch();
        }

        OrderTag tag = new(_nextOrderTag++);
        if (IsPlayingRecordedOrders || (order.Kind.IsDebug() && (ActiveLanSession?.IsLanMatch ?? false)))
        {
            answered?.Invoke(OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder));
            return tag;
        }

        if (IsLanGuestView)
        {
            if (_lanSync?.SendOrderToHost(new TaggedOrder(tag, order)) != true)
            {
                answered?.Invoke(OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder));
            }
            else if (answered != null)
            {
                _answers[tag.Value] = answered;
            }

            return tag;
        }

        if (_simulation == null)
        {
            answered?.Invoke(OrderOutcome.Refuse(tag, order.Kind, OrderRejection.InvalidOrder));
            return tag;
        }

        if (answered != null)
        {
            _answers[tag.Value] = answered;
        }

        _simulation.Submit(issuer, order, tag);
        return tag;
    }

    /// <summary>Reports a refused order's worded <paramref name="reason"/> to the player; nothing when it is empty.</summary>
    public void ReportRefusal(string reason)
    {
        if (!string.IsNullOrEmpty(reason))
        {
            OrderRefused?.Invoke(reason);
        }
    }

    /// <summary>On a LAN Guest: the Host's outcome of an order this match sent it, handed to whoever waits for it.</summary>
    public void AnswerForwardedOrder(OrderOutcome outcome)
    {
        if (outcome.Tag.Value != 0 && _answers.Remove(outcome.Tag.Value, out Action<OrderOutcome>? answered))
        {
            answered(outcome);
        }
    }

    /// <summary>Hands every outcome of the tick <paramref name="result"/> closed to whoever waits for it, and records the applied orders.</summary>
    private void AnswerOrders(TickResult result)
    {
        foreach (AppliedOrder applied in result.Applied)
        {
            OrderRecorded?.Invoke(applied);
        }

        foreach (OrderOutcome outcome in result.Outcomes)
        {
            if (outcome.Tag.Value != 0 && _answers.Remove(outcome.Tag.Value, out Action<OrderOutcome>? answered))
            {
                answered(outcome);
            }
        }
    }
}
