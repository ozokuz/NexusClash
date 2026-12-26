using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>How near one Side is to one Breakthrough. It is told of everything that happens of the deed's kind, and works out from that, in the way the <see cref="DeedRecord"/> says, how much counts.</summary>
internal sealed class DeedCounter(DeedRecord deed)
{
    /// <summary>What counts together. Without a time to do it in there is one for each <paramref name="Of"/> or <paramref name="What"/> at most, which bounds how many there are.</summary>
    /// <param name="Of">Whose it is, where all has to be of one; 0 otherwise.</param>
    /// <param name="What">What tells it from others.</param>
    /// <param name="Amount">How much; the seconds so far for something that is held.</param>
    /// <param name="At">The tick it was last reported at.</param>
    private readonly record struct Entry(int Of, int What, int Amount, long At);

    private readonly List<Entry> _entries = [];
    private int _progress;

    /// <summary>True from the end of the Storm in which it was done: only then is it known what still stands.</summary>
    private bool _hasSurvived;

    public DeedRecord Deed => deed;

    /// <summary>How far it is now, up to <see cref="DeedRecord.Goal"/>.</summary>
    public int Progress => _progress;

    public bool IsDone => _progress >= deed.Goal && (deed.Span != DeedSpan.StormSurvived || _hasSurvived);

    /// <summary>Counts <paramref name="amount"/> of what happened at <paramref name="tick"/>.</summary>
    public void Count(long tick, int amount, int of, int what)
    {
        int group = deed.IsOfOne ? of : 0;
        if (deed.Span == DeedSpan.Held)
        {
            Hold(tick, amount, group);
            return;
        }

        if (deed.SecondsApart > 0 && IsTooSoon(tick, of, what))
        {
            return;
        }

        bool isAlone = deed.SecondsApart > 0;
        // What has to outlive the Storm is remembered one by one.
        int key = deed.Tally == DeedTally.Different || deed.Span == DeedSpan.StormSurvived ? what : isAlone ? of : 0;
        int at = isAlone ? -1 : _entries.FindIndex(entry => entry.Of == group && entry.What == key && (deed.Span != DeedSpan.Within || deed.Tally == DeedTally.Different || entry.At == tick));
        int before = at >= 0 ? _entries[at].Amount : 0;
        var counted = new Entry(group, key, deed.Tally switch
        {
            DeedTally.Different => 1,
            DeedTally.Most => SimMath.Max(before, amount),
            _ => (int)SimMath.Min((long)int.MaxValue, (long)before + amount),
        }, tick);
        if (at >= 0)
        {
            _entries[at] = counted;
        }
        else
        {
            _entries.Add(counted);
        }

        if (deed.Span == DeedSpan.Within)
        {
            Forget(tick);
        }

        _progress = Best();
    }

    /// <summary>Whatever was held and not reported at <paramref name="tick"/> has ended; what happened too long ago no longer counts.</summary>
    public void EndSecond(long tick)
    {
        if (deed.Span == DeedSpan.Held)
        {
            _entries.RemoveAll(entry => entry.At != tick);
        }
        else if (deed.Span == DeedSpan.Within)
        {
            Forget(tick);
        }
        else
        {
            return;
        }

        _progress = Best();
    }

    /// <summary>A Storm is over: what has to be done in one starts anew, unless what still <paramref name="stands"/> is enough.</summary>
    public void EndStorm(Predicate<int> stands)
    {
        if (deed.Span == DeedSpan.StormSurvived)
        {
            _entries.RemoveAll(entry => !stands(entry.What));
            _progress = Best();
            _hasSurvived = _progress >= deed.Goal;
        }

        if (deed.Span is DeedSpan.Storm or DeedSpan.StormSurvived && !IsDone)
        {
            _entries.Clear();
            _progress = 0;
        }
    }

    /// <summary>What was counted of <paramref name="of"/> is worth nothing any more.</summary>
    public void Forget(int of)
    {
        _entries.RemoveAll(entry => entry.Of == of);
        _progress = Best();
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _progress);
        int count = _entries.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _entries.Clear();
            _entries.AddRange(new Entry[count]);
        }

        for (int i = 0; i < count; i++)
        {
            (int of, int what, int amount, long at) = _entries[i];
            walker.Walk(ref of);
            walker.Walk(ref what);
            walker.Walk(ref amount);
            walker.Walk(ref at);
            _entries[i] = new Entry(of, what, amount, at);
        }
    }

    private void Hold(long tick, int amount, int of)
    {
        if (amount < deed.Amount)
        {
            return;
        }

        int at = _entries.FindIndex(entry => entry.Of == of);
        if (at < 0)
        {
            _entries.Add(new Entry(of, 0, 1, tick));
        }
        else if (_entries[at].At != tick)
        {
            _entries[at] = _entries[at] with { Amount = _entries[at].Amount + 1, At = tick };
        }

        _progress = Best();
    }

    /// <summary>True when the same one was reported a moment ago, which then is this moment: it has to be left in peace.</summary>
    private bool IsTooSoon(long tick, int of, int what)
    {
        int group = deed.IsOfOne ? of : 0;
        int key = deed.Tally == DeedTally.Different ? what : of;
        int last = _entries.FindLastIndex(entry => entry.Of == group && entry.What == key);
        if (last < 0 || tick - _entries[last].At >= (long)deed.SecondsApart * TickRate.TicksPerSecond)
        {
            return false;
        }

        _entries[last] = _entries[last] with { At = tick };
        return true;
    }

    private void Forget(long tick) => _entries.RemoveAll(entry => tick - entry.At >= (long)deed.Seconds * TickRate.TicksPerSecond);

    /// <summary>The most that counts together.</summary>
    private int Best()
    {
        long best = 0;
        for (int first = 0; first < _entries.Count; first++)
        {
            // Each group once, from its first entry. All are in one unless they have to be of one.
            int of = _entries[first].Of;
            if (_entries.FindIndex(entry => entry.Of == of) != first)
            {
                continue;
            }

            long sum = 0;
            for (int i = first; i < _entries.Count; i++)
            {
                sum = _entries[i].Of != of ? sum : deed.Tally == DeedTally.Most || deed.Span == DeedSpan.Held ? SimMath.Max(sum, _entries[i].Amount) : sum + _entries[i].Amount;
            }

            best = SimMath.Max(best, sum);
        }

        return (int)SimMath.Min(best, deed.Goal);
    }
}
