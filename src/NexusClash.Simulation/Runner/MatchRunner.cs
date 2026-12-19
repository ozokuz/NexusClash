using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Runner;

/// <summary>
/// Runs a <see cref="Match"/> one whole tick at a time with its order sources (ADR 0009): orders from
/// outside and every source's between-ticks orders, the Side phase, every source's Bot-step orders
/// (sources in the order given, which is Seat order for Bots), the movement phase, then the Fog of war.
/// A source's orders apply at once and it gets each outcome back.
/// </summary>
public sealed class MatchRunner
{
    private readonly List<IOrderSource> _sources;
    private readonly IOrderSink _sink;
    private MatchOrderPhase _phase;

    /// <summary>
    /// A runner for <paramref name="match"/> with <paramref name="sources"/>. Orders go to
    /// <paramref name="sink"/> when given (the game, which redraws what an order changed), else straight to the match.
    /// </summary>
    public MatchRunner(Match match, IReadOnlyList<IOrderSource> sources, IOrderSink? sink = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sources);
        Match = match;
        _sources = [.. sources];
        _sink = sink ?? new MatchSink(this);
    }

    public Match Match { get; }

    /// <summary>The phase whose orders are being asked for now: what a sink stamps the orders it is handed with.</summary>
    public MatchOrderPhase Phase => _phase;

    /// <summary>The order sources, in the order they are asked.</summary>
    public IReadOnlyList<IOrderSource> Sources => _sources;

    /// <summary>
    /// Runs one tick: <paramref name="external"/> orders and the sources' between-ticks orders, the
    /// Side phase, the sources' Bot step, movement, then fog; returns what the tick closed.
    /// </summary>
    public TickResult Step(IReadOnlyList<SubmittedOrder>? external = null)
    {
        _phase = MatchOrderPhase.BetweenTicks;
        if (external != null)
        {
            foreach (SubmittedOrder order in external)
            {
                Match.Submit(order.Issuer, order.Order, order.Tag, MatchOrderPhase.BetweenTicks);
            }
        }

        RunSources(MatchOrderPhase.BetweenTicks);
        Match.RunSidePhase(Match.Outcome.IsOver);
        RunSources(MatchOrderPhase.Bots);
        Match.RunMovementPhase();
        Match.Fog.Tick(TickRate.TickSeconds);
        return Match.AdvanceTick();
    }

    /// <summary>Runs <paramref name="ticks"/> ticks with no outside orders.</summary>
    public void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    /// <summary>Asks every source, in order, for its orders of <paramref name="phase"/>.</summary>
    public void RunSources(MatchOrderPhase phase)
    {
        _phase = phase;
        foreach (IOrderSource source in _sources)
        {
            source.Produce(Match, phase, _sink);
        }
    }

    /// <summary>Submits straight to the match, stamped with the phase being run.</summary>
    private sealed class MatchSink(MatchRunner runner) : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order) =>
            runner.Match.Submit(issuer, order, OrderTag.None, runner._phase);
    }
}
