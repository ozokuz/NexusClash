using System;
using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;

namespace NexusClash.Simulation.Runner;

/// <summary>
/// Runs a <see cref="Match"/> one whole tick at a time with its order sources (ADR 0009), and keeps
/// its Replay: the <see cref="Recorder"/> logs every applied order and the state hash every
/// <see cref="StateHashLog.IntervalTicks"/> ticks, the hash after the tick the match ended in, and
/// the Keyframes the Replay file persists.
/// </summary>
public sealed class MatchRunner
{
    private readonly List<IOrderSource> _sources;

    /// <summary>
    /// A runner for <paramref name="match"/> with <paramref name="sources"/>, recording unless
    /// <paramref name="record"/> is false, with a state hash every <paramref name="hashIntervalTicks"/>
    /// and a persisted Keyframe every <paramref name="keyframeIntervalTicks"/>.
    /// </summary>
    public MatchRunner(
        Match match,
        IReadOnlyList<IOrderSource> sources,
        bool record = true,
        int hashIntervalTicks = StateHashLog.DefaultIntervalTicks,
        int keyframeIntervalTicks = ReplayRecorder.DefaultKeyframeIntervalTicks)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sources);
        Match = match;
        _sources = [.. sources];
        Recorder = record ? new ReplayRecorder(match, hashIntervalTicks, keyframeIntervalTicks) : null;
    }

    public Match Match { get; }

    /// <summary>The order sources, in the order they are asked.</summary>
    public IReadOnlyList<IOrderSource> Sources => _sources;

    /// <summary>The match's Replay so far, or null when the runner does not record (a Replay being played).</summary>
    public ReplayRecorder? Recorder { get; }

    /// <summary>
    /// Queues <paramref name="external"/> orders (a player's, a LAN Guest's) for this tick, runs it
    /// and returns what it closed.
    /// </summary>
    public TickResult Step(IReadOnlyList<SubmittedOrder>? external = null)
    {
        if (external != null)
        {
            foreach (SubmittedOrder order in external)
            {
                Match.Submit(order.Issuer, order.Order, order.Tag);
            }
        }

        TickResult result = Match.Step(_sources);
        Recorder?.Record(result);
        return result;
    }

    /// <summary>Runs <paramref name="ticks"/> ticks with no outside orders.</summary>
    public void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Step();
        }
    }
}
