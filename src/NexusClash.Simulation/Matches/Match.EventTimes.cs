using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>When a Map event can come: never so that its Rumour, its Call or its Close is lost in something else everybody hears of, and never so late that it decides the match by itself.</summary>
public sealed partial class Match
{
    /// <summary>For how long after its usual time an event looks for a quiet one where no Closing Bell ends the match, in seconds.</summary>
    private const int LongestEventDelaySeconds = 600;

    /// <summary>The tick of the next Call if <paramref name="record"/> is what comes: its usual time, or the first after it at which nothing else is loud. Null when that is too late.</summary>
    private long? CallAtOf(MapEventsRecord rules, MapEventRecord record)
    {
        if (_weather != null && rules.Times.FirstCycle > 0)
        {
            return CallInCycle(rules, record);
        }

        long rumour = TicksOf(record.RumourSeconds);
        long stay = TicksOf(record.StaySeconds);
        long quiet = TicksOf(rules.QuietSeconds);
        long usual = TicksOf(rules.Times.FirstSeconds) + (_playedEvents.Count * TicksOf(rules.Times.EverySeconds));
        long first = SimMath.Max(usual, _tick + LongestHeadStart() + rumour + quiet);
        long last = Mode.Economy?.Buyouts is BuyoutRecord buyouts
            ? TicksOf(buyouts.ClosingBellSeconds - rules.ClearBeforeBellSeconds) - stay
            : first + TicksOf(LongestEventDelaySeconds);
        List<(long From, long To)> loud = [.. LoudTimes(first - rumour - quiet, last + stay + quiet)];
        bool IsQuiet(long tick) => !loud.Exists(each => tick > each.From - quiet && tick < each.To + quiet);
        for (long callAt = first; callAt <= last; callAt += TicksOf(1))
        {
            if (IsQuiet(callAt - rumour) && IsQuiet(callAt) && IsQuiet(callAt + stay))
            {
                return callAt;
            }
        }

        return null;
    }

    /// <summary>When everybody is told of something else between <paramref name="from"/> and <paramref name="to"/>. Whatever else calls on everybody at once belongs here.</summary>
    private IEnumerable<(long From, long To)> LoudTimes(long from, long to)
    {
        foreach (EventTimesRecord? times in new[] { _landings.Count > 0 ? TraderRules?.Times : null, ShockRules?.Times })
        {
            for (int round = 0; times != null && times.AnnouncedAt(round) <= to; round++)
            {
                if (times.ComesAt(round) >= from)
                {
                    yield return (times.AnnouncedAt(round), times.AnnouncedAt(round));
                    yield return (times.ComesAt(round), times.ComesAt(round));
                }
            }
        }

        foreach (GladeState glade in _glades)
        {
            if (glade is { CallAt: long callAt, NoticeAt: long notice })
            {
                yield return (notice, notice);
                yield return (callAt, callAt);
            }
        }

        foreach (LotRecord lot in PatentRules?.Lots ?? [])
        {
            yield return (TicksOf(lot.AtSeconds), TicksOf(lot.AtSeconds + PatentRules!.OpenSeconds));
        }

        if (_weather != null && HasCallsByWeather)
        {
            // The horns of the Weather itself.
            for (int cycle = SimMath.Max(1, CycleAt(from)); StartOf(WeatherPhase.Calm, cycle) <= to; cycle++)
            {
                foreach (WeatherPhase phase in System.Enum.GetValues<WeatherPhase>())
                {
                    yield return (StartOf(phase, cycle), StartOf(phase, cycle));
                }
            }
        }

        if (Mode.Economy?.Buyouts is BuyoutRecord buyouts)
        {
            long bell = TicksOf(buyouts.ClosingBellSeconds - buyouts.BellNoticeSeconds);
            yield return (bell, bell);
        }
    }
}
