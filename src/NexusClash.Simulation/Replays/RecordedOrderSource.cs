using System;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// Feeds a Replay's recorded orders back in on the tick and phase they were applied (ADR 0009),
/// each from the Seat that gave it. While it plays, the match's Bots stay off: their orders are among these.
/// </summary>
public sealed class RecordedOrderSource : IOrderSource
{
    private readonly Replay _replay;
    private int _next;

    public RecordedOrderSource(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        _replay = replay;
    }

    /// <summary>How many recorded orders have been fed so far.</summary>
    public int Fed => _next;

    public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(sink);

        // Orders are kept in the order they applied, which is by tick and then phase.
        while (_next < _replay.Orders.Count)
        {
            AppliedOrder recorded = _replay.Orders[_next];
            if (recorded.Tick > match.Tick || (recorded.Tick == match.Tick && recorded.Phase > phase))
            {
                break;
            }

            _next++;
            sink.Submit(recorded.Issuer, recorded.Order);
        }
    }

    /// <summary>Starts feeding again from the first order of <paramref name="tick"/>: after the match was restored to a keyframe of that tick.</summary>
    public void RewindTo(long tick)
    {
        _next = 0;
        while (_next < _replay.Orders.Count && _replay.Orders[_next].Tick < tick)
        {
            _next++;
        }
    }
}
