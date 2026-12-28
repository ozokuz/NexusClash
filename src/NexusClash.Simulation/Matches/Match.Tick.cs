using System;
using System.Collections.Generic;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The one tick path (ADR 0009). <see cref="Submit"/> queues an order with its tag; the next
/// <see cref="Step"/> applies the queued orders first, in the order they came, then asks the order
/// sources for their between-ticks orders, runs the Side phase, asks the sources for their Bot-step
/// orders, runs the movement phase (which ends at the tick's one removal point), then Fog of war,
/// and closes the tick. Orders still queued are part of every keyframe and of the state hash.
/// </summary>
public sealed partial class Match
{
    private readonly List<SubmittedOrder> _pendingOrders = new();
    private MatchOrderPhase _phase;
    private bool _inStep;

    /// <summary>The orders queued for the next tick, in the order they came.</summary>
    public IReadOnlyList<SubmittedOrder> PendingOrders => _pendingOrders;

    /// <summary>
    /// Queues <paramref name="order"/> from <paramref name="issuer"/> for the next tick boundary. The
    /// match checks it when it applies; the outcome, carrying <paramref name="tag"/>, comes back in
    /// that tick's <see cref="TickResult"/>.
    /// </summary>
    public void Submit(SideId issuer, MatchOrder order, OrderTag tag = default)
    {
        ArgumentNullException.ThrowIfNull(order);
        _pendingOrders.Add(new SubmittedOrder(issuer, order, tag));
    }

    /// <summary>Runs one whole tick with <paramref name="sources"/> (asked in the order given, Seat order for Bots) and returns what it closed.</summary>
    public TickResult Step(IReadOnlyList<IOrderSource>? sources = null)
    {
        if (_inStep)
        {
            throw new InvalidOperationException("A tick is already running.");
        }

        ISimulationProfiler? profiler = _profiler;
        long tick = _tick;
        profiler?.BeginTick(tick);
        try
        {
            RefreshCover();
            RefreshRuins();
            _inStep = true;
            _depositTurns = 0;
            _shownDebtLimits.Clear();
            _phase = MatchOrderPhase.BetweenTicks;
            SubmittedOrder[] pending = [.. _pendingOrders];
            _pendingOrders.Clear();
            foreach (SubmittedOrder order in pending)
            {
                Apply(order.Issuer, order.Order, order.Tag);
            }

            RunSources(sources, MatchOrderPhase.BetweenTicks);
            RunSidePhase(_outcome.IsOver);
            RunSources(sources, MatchOrderPhase.Bots);
            RunMovementPhase();
            if (profiler == null)
            {
                Fog.Tick(TickRate.TickSeconds);
            }
            else
            {
                profiler.BeginSection(SimulationProfileSection.FogOfWar);
                try
                {
                    Fog.Tick(TickRate.TickSeconds);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.FogOfWar);
                }
            }

            return CloseTick();
        }
        finally
        {
            profiler?.EndTick(tick);
            _inStep = false;
        }
    }

    private void RunSources(IReadOnlyList<IOrderSource>? sources, MatchOrderPhase phase)
    {
        if (sources == null)
        {
            return;
        }

        _phase = phase;
        SourceSink sink = new(this);
        ISimulationProfiler? profiler = _profiler;
        if (profiler == null || phase != MatchOrderPhase.Bots)
        {
            foreach (IOrderSource source in sources)
            {
                source.Produce(this, phase, sink);
            }

            return;
        }

        foreach (IOrderSource source in sources)
        {
            if (source is MatchBot)
            {
                profiler.BeginSection(SimulationProfileSection.BotAi);
                try
                {
                    source.Produce(this, phase, sink);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.BotAi);
                }
            }
            else
            {
                source.Produce(this, phase, sink);
            }
        }
    }

    private TickResult CloseTick()
    {
        long tick = _tick;
        _tick++;
        TickResult result = new(tick, [.. _appliedOrders], [.. _orderOutcomes], [.. _tickEvents]);
        _appliedOrders.Clear();
        _orderOutcomes.Clear();
        _tickEvents.Clear();
        return result;
    }

    /// <summary>Forgets what the abandoned timeline gathered: a restored match starts its next tick clean.</summary>
    private void ForgetTickInProgress()
    {
        _appliedOrders.Clear();
        _orderOutcomes.Clear();
        _tickEvents.Clear();
        _searchedWaysAt = null;
    }

    /// <summary>The queued orders, in order: issuer, tag, then the order's fields.</summary>
    private void WalkPendingOrders(IStateWalker walker)
    {
        int count = _pendingOrders.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _pendingOrders.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            SubmittedOrder pending = walker.IsReading ? default : _pendingOrders[i];
            int issuer = (int)pending.Issuer;
            walker.Walk(ref issuer);
            int tag = (int)pending.Tag.Value;
            walker.Walk(ref tag);
            MatchOrder order = WalkOrder(walker, pending.Order);
            if (walker.IsReading)
            {
                _pendingOrders.Add(new SubmittedOrder((SideId)issuer, order, new OrderTag((uint)tag)));
            }
        }
    }

    private static MatchOrder WalkOrder(IStateWalker walker, MatchOrder? order)
    {
        int kind = order == null ? 0 : (int)order.Kind;
        int side = order == null ? 0 : (int)order.Side;
        int target = order?.Target.Value ?? 0;
        System.Numerics.Vector3 point = order?.Point ?? default;
        float spacing = order?.Spacing ?? 0f;
        float stopping = order?.StoppingDistance ?? 0f;
        int value = order?.Value ?? 0;
        walker.Walk(ref kind);
        walker.Walk(ref side);
        walker.Walk(ref target);
        walker.Walk(ref point);
        walker.Walk(ref spacing);
        walker.Walk(ref stopping);
        walker.Walk(ref value);
        string definition = order?.Definition?.Value ?? string.Empty;
        walker.Walk(ref definition);
        int gridX = order?.Placement.GridX ?? 0;
        int gridZ = order?.Placement.GridZ ?? 0;
        int rotation = order == null ? 0 : (int)order.Placement.Rotation;
        walker.Walk(ref gridX);
        walker.Walk(ref gridZ);
        walker.Walk(ref rotation);
        int unitCount = order?.Units.Count ?? 0;
        walker.Walk(ref unitCount);
        var units = new EntityId[unitCount];
        for (int i = 0; i < unitCount; i++)
        {
            int id = order == null ? 0 : order.Units[i].Value;
            walker.Walk(ref id);
            units[i] = new EntityId(id);
        }

        long price = order?.Price.Hundredths ?? 0;
        if (((MatchOrderKind)kind).HasPrice())
        {
            walker.Walk(ref price);
        }

        NexusClash.Simulation.Offers.OfferTerms? offer = ((MatchOrderKind)kind).HasOffer() ? NexusClash.Simulation.Offers.OfferTerms.Walk(walker, order?.Offer) : null;

        return walker.IsReading
            ? new MatchOrder(
                (MatchOrderKind)kind, (SideId)side, units, new EntityId(target), point, spacing, stopping, value,
                definition.Length == 0 ? null : new DefinitionId(definition),
                new Buildings.BuildPlacement(gridX, gridZ, (Buildings.BuildRotation)rotation))
            { Price = new Economy.Credits(price), Offer = offer }
            : order!;
    }

    /// <summary>Applies an order source's orders at once, stamped with the phase being run.</summary>
    private sealed class SourceSink(Match match) : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order) => match.Apply(issuer, order, OrderTag.None);
    }
}
