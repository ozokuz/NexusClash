using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Weather;

/// <summary>For <paramref name="Ticks"/> the marks in <paramref name="Closed"/> are closed, or what the clock of the ground says when that is null, and those in <paramref name="Gone"/> in any case: ground that never comes back.</summary>
internal readonly record struct GroundSpell(int Ticks, int? Closed, int Gone = 0);

/// <summary>
/// The clock of timed ground together with what Storms do to it. What is closed is a function of the tick and of the Weather, so the next time a mark closes or opens is known in advance. It keeps no state: it
/// only remembers its last answer.
/// </summary>
internal sealed class GroundClock(TimedGroundRecord rules)
{
    /// <summary>How many changes it looks ahead at most. Ground that doesn't change within so many never does.</summary>
    private const int MostChanges = 64;

    private GroundForecast? _last;
    private (long Tick, GroundSpell First, GroundSpell Second) _lastAsked;

    /// <summary>What the ground does from <paramref name="tick"/> on, while the Weather goes on as <paramref name="weather"/> says.</summary>
    public GroundForecast LookAhead(long tick, IEnumerable<GroundSpell> weather)
    {
        using IEnumerator<GroundSpell> spells = weather.GetEnumerator();
        GroundSpell spell = Next(spells, 0);
        GroundSpell second = Next(spells, spell.Gone);
        if (_last != null && _lastAsked == (tick, spell, second))
        {
            return _last;
        }

        _lastAsked = (tick, spell, second);
        (int closedByClock, int clockLeft, int turn) = At(tick);
        int now = (spell.Closed ?? closedByClock) | spell.Gone;
        GroundForecast ahead = new(now);
        int passed = 0;
        bool isSecondNext = true;
        for (int i = 0; i < MostChanges; i++)
        {
            int step = SimMath.Min(spell.Ticks, clockLeft);
            passed += step;
            clockLeft -= step;
            spell = spell with { Ticks = spell.Ticks - step };
            if (clockLeft == 0)
            {
                turn = (turn + 1) % rules.Turns.Count;
                clockLeft = rules.Turns[turn].Seconds * TickRate.TicksPerSecond;
            }

            if (spell.Ticks == 0)
            {
                spell = isSecondNext ? second : Next(spells, spell.Gone);
                isSecondNext = false;
            }

            ahead.Note((spell.Closed ?? rules.Turns[turn].Closed) | spell.Gone, passed, isStorm: spell.Closed != null);
        }

        _last = ahead;
        return ahead;
    }

    /// <summary>The next spell of the Weather; once there is none, the clock has its way for good.</summary>
    private static GroundSpell Next(IEnumerator<GroundSpell> spells, int gone) => spells.MoveNext() ? spells.Current with { Ticks = SimMath.Max(1, spells.Current.Ticks) } : new GroundSpell(int.MaxValue, null, gone);

    private (int Closed, int Left, int Turn) At(long tick)
    {
        int round = 0;
        foreach (GroundTurn turn in rules.Turns)
        {
            round += turn.Seconds * TickRate.TicksPerSecond;
        }

        int at = (int)(((tick % round) + round) % round);
        int index = 0;
        while (at >= rules.Turns[index].Seconds * TickRate.TicksPerSecond)
        {
            at -= rules.Turns[index++].Seconds * TickRate.TicksPerSecond;
        }

        return (rules.Turns[index].Closed, (rules.Turns[index].Seconds * TickRate.TicksPerSecond) - at, index);
    }
}

/// <summary>What timed ground does from a tick on: what is closed then, and when each mark closes and opens next.</summary>
internal sealed class GroundForecast
{
    /// <summary>A time that never comes.</summary>
    public const int Never = int.MaxValue;

    /// <summary>How many of the next changes it keeps: more than a round of the Weather has.</summary>
    private const int MostShown = 8;

    private readonly List<(int Ticks, int Closed, bool IsStorm)> _changes = [];
    private readonly int[] _closesIn = new int[MapTerrain.MostMarks + 1];
    private readonly int[] _closedThen = new int[MapTerrain.MostMarks + 1];
    private readonly int[] _opensIn = new int[MapTerrain.MostMarks + 1];

    public GroundForecast(int closed)
    {
        Closed = closed;
        System.Array.Fill(_closesIn, Never);
        System.Array.Fill(_opensIn, Never);
        Note(closed, 0);
    }

    /// <summary>The marks that are closed at the beginning.</summary>
    public int Closed { get; }

    /// <summary>The next changes in order.</summary>
    public IReadOnlyList<(int Ticks, int Closed, bool IsStorm)> Changes => _changes;

    /// <summary>The marks that are closed after the next change that closes any, and aren't now; 0 when none does.</summary>
    public int NextClosed
    {
        get
        {
            foreach ((_, int closed, _) in _changes)
            {
                if ((closed & ~Closed) != 0)
                {
                    return closed & ~Closed;
                }
            }

            return 0;
        }
    }

    /// <summary>In how many ticks ground with <paramref name="mark"/> closes, 0 while it is closed; <see cref="Never"/> for ground that stays open.</summary>
    public int ClosesIn(int mark) => mark == 0 ? Never : _closesIn[mark];

    /// <summary>All the marks that are closed once <paramref name="mark"/> is.</summary>
    public int ClosedOnceClosed(int mark) => _closedThen[mark];

    /// <summary>In how many ticks ground with <paramref name="mark"/> is open, 0 while it is.</summary>
    public int OpensIn(int mark) => mark == 0 ? 0 : _opensIn[mark];

    /// <summary>In <paramref name="ticks"/> ticks exactly <paramref name="closed"/> is closed, by a Storm or by the clock.</summary>
    internal void Note(int closed, int ticks, bool isStorm = false)
    {
        int before = _changes.Count == 0 ? Closed : _changes[^1].Closed;
        if (closed != before && _changes.Count < MostShown)
        {
            _changes.Add((ticks, closed, isStorm));
        }

        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            bool isClosed = (closed & (1 << (mark - 1))) != 0;
            if (isClosed && _closesIn[mark] == Never)
            {
                (_closesIn[mark], _closedThen[mark]) = (ticks, closed);
            }
            else if (!isClosed && _opensIn[mark] == Never)
            {
                _opensIn[mark] = ticks;
            }
        }
    }
}
