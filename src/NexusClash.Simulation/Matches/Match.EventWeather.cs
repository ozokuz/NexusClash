using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Map events by the clock of the Weather: each has its Call in one phase of a cycle, its Rumour goes round in the Storm before, when there is time to read, and it may end with a phase. The clock says when all that is,
/// so whoever changes the clock asks for it again (<see cref="FollowWeather"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>True when events go by the Weather in this match.</summary>
    private bool HasCallsByWeather => _weather != null && EventRules is { Times.FirstCycle: > 0 };

    /// <summary>The first tick of <paramref name="phase"/> in cycle <paramref name="cycle"/>, as the clock runs now. In the past for one that began already.</summary>
    private long StartOf(WeatherPhase phase, int cycle)
    {
        WeatherState weather = _weather!;
        long now = _tick + weather.TicksLeft - TicksOf(weather.Phase);
        int since = ((cycle - weather.Number) * CycleTicks) + OffsetOf(phase) - OffsetOf(weather.Phase);
        return now + since + (cycle > weather.Number ? _longerStormTicks : 0);
    }

    private int OffsetOf(WeatherPhase phase) => phase switch
    {
        WeatherPhase.Calm => 0,
        WeatherPhase.Omen => TicksOf(WeatherPhase.Calm),
        _ => TicksOf(WeatherPhase.Calm) + TicksOf(WeatherPhase.Omen),
    };

    /// <summary>The number of the cycle that <paramref name="tick"/> is in, as the clock runs now.</summary>
    private int CycleAt(long tick) => _weather!.Number + 1 + (int)System.Math.Floor((tick - StartOf(WeatherPhase.Calm, _weather.Number + 1)) / (double)CycleTicks);

    /// <summary>The Call of <paramref name="record"/> in the first cycle whose turn it is and for which there still is a Rumour; null when something louder fills all of the time for it.</summary>
    private long? CallInCycle(MapEventsRecord rules, MapEventRecord record)
    {
        long quiet = TicksOf(rules.QuietSeconds);
        int cycle = rules.Times.FirstCycle + (_playedEvents.Count * SimMath.Max(1, rules.Times.EveryCycles));
        while (RumourBefore(record, StartOf(record.Opens, cycle)) < _tick + LongestHeadStart())
        {
            cycle++;
        }

        return QuietCallIn(record, cycle, quiet);
    }

    /// <summary>The first quiet tick after <paramref name="record"/>'s phase of <paramref name="cycle"/> begins, in its first half.</summary>
    private long? QuietCallIn(MapEventRecord record, int cycle, long quiet)
    {
        long first = StartOf(record.Opens, cycle) + quiet;
        long last = first + (TicksOf(record.Opens) / 2);
        List<(long From, long To)> loud = [.. LoudTimes(first - quiet, last + quiet)];
        for (long callAt = first; callAt <= last; callAt += TicksOf(1))
        {
            if (!loud.Exists(each => callAt > each.From - quiet && callAt < each.To + quiet))
            {
                return callAt;
            }
        }

        return null;
    }

    /// <summary>When the Rumour of an event with its Call at <paramref name="callAt"/> goes round: soon after the Storm before that broke. In the first cycle there was none, and it goes round its own time before the Call.</summary>
    private long RumourOf(MapEventRecord record, long callAt)
    {
        if (!HasCallsByWeather)
        {
            return callAt - TicksOf(record.RumourSeconds);
        }

        return RumourBefore(record, callAt);
    }

    private long RumourBefore(MapEventRecord record, long callAt)
    {
        int cycle = CycleAt(callAt);
        return cycle > 1 ? StartOf(WeatherPhase.Storm, cycle - 1) + TicksOf(EventRules!.QuietSeconds) : callAt - TicksOf(record.RumourSeconds);
    }

    /// <summary>When an event with its Call at <paramref name="callAt"/> is over at the latest: a moment before the phase that ends it, so that both are heard, or together with it where they belong together.</summary>
    private long CloseOf(MapEventRecord record, long callAt)
    {
        long byItself = callAt + TicksOf(record.StaySeconds);
        if (!HasCallsByWeather || record.Ends == EventEnding.InTime)
        {
            return byItself;
        }

        int cycle = CycleAt(callAt);
        return SimMath.Min(byItself, record.Ends switch
        {
            EventEnding.WithCalm => StartOf(WeatherPhase.Omen, cycle) - TicksOf(EventRules!.QuietSeconds),
            EventEnding.WithOmen => StartOf(WeatherPhase.Storm, cycle),
            _ => StartOf(WeatherPhase.Calm, cycle + 1),
        });
    }

    /// <summary>The clock of the Weather was put somewhere else: what nobody has heard of is planned anew, and what everybody knows of moves along with its phase.</summary>
    private void FollowWeather()
    {
        if (!HasCallsByWeather || _event is not MapEventRun run)
        {
            return;
        }

        MapEventRecord record = EventRules!.Get(run.Event);
        if (run.Contest == null && _tick < run.RumourAt - LongestHeadStart())
        {
            _event = null;
            _planEventAt = _tick;
        }
        else if (run.Contest == null)
        {
            int cycle = _weather!.Number;
            while (StartOf(record.Opens, cycle) + TicksOf(EventRules.QuietSeconds) < _tick)
            {
                cycle++;
            }

            long callAt = StartOf(record.Opens, cycle) + TicksOf(EventRules.QuietSeconds);
            run.Move(callAt, CloseOf(record, callAt));
        }
        else if (record.Ends != EventEnding.InTime)
        {
            run.Move(run.CallAt, SimMath.Min(run.CallAt + TicksOf(record.StaySeconds), EndOfPhaseFor(record)));
        }
    }

    /// <summary>When the phase that ends an open <paramref name="record"/> begins, which is in the cycle it was called in; now when that is over already.</summary>
    private long EndOfPhaseFor(MapEventRecord record) => SimMath.Max(_tick, record.Ends switch
    {
        EventEnding.WithCalm => StartOf(WeatherPhase.Omen, _weather!.Number),
        EventEnding.WithOmen => StartOf(WeatherPhase.Storm, _weather!.Number),
        _ => StartOf(WeatherPhase.Calm, _weather!.Number + 1),
    });
}
