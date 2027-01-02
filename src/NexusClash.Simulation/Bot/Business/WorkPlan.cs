using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Who does what, and what that brings a minute. Workers are given out one at a time, each to the job where it adds most after those before it: as the
/// first load of Ore makes the next one cheaper, the Workers spread over what the Market and the own factories want.
/// </summary>
internal sealed class WorkPlan
{
    private readonly MarketOutlook _outlook;
    private readonly double[] _paces;
    private readonly int[] _changedAt;
    private int[] _hands = [];
    private double[] _gains = [];
    private int[] _gainedAt = [];
    private int _changes;

    public WorkPlan(MarketOutlook outlook)
    {
        _outlook = outlook;
        _paces = new double[outlook.Count];
        _changedAt = new int[outlook.Count];
    }

    public IReadOnlyList<Job> Jobs { get; private set; } = [];

    /// <summary>What all of it brings a minute, in Credits.</summary>
    public double Value { get; private set; }

    /// <summary>What the ways of all of it cost a minute.</summary>
    public double Freight
    {
        get
        {
            double freight = 0d;
            for (int i = 0; i < Jobs.Count; i++)
            {
                freight += Jobs[i].Freight * _hands[i];
            }

            return freight;
        }
    }

    /// <summary>What the last Worker given out adds; 0 once there is no work left for one.</summary>
    public double LastHand { get; private set; }

    /// <summary>How many Workers do each of <see cref="Jobs"/>.</summary>
    public ReadOnlySpan<int> Hands => _hands.AsSpan(0, Jobs.Count);

    /// <summary>How many pieces of the Good at <paramref name="index"/> are left over a minute; below zero when they have to be bought.</summary>
    public double PaceOf(int index) => _paces[index];

    /// <summary>Starts anew with <paramref name="jobs"/> that nobody does yet, and what is used up whatever anyone does.</summary>
    public void Open(IReadOnlyList<Job> jobs, IReadOnlyList<Pace> always)
    {
        Jobs = jobs;
        if (_hands.Length < jobs.Count)
        {
            _hands = new int[jobs.Count + 8];
            _gains = new double[_hands.Length];
            _gainedAt = new int[_hands.Length];
        }

        Array.Clear(_hands);
        Array.Clear(_paces);
        Array.Clear(_changedAt);
        Array.Fill(_gainedAt, -1);
        _changes = 0;
        LastHand = 0d;
        Value = 0d;
        foreach (Pace pace in always)
        {
            Value += _outlook.ValueOf(pace.Good, _paces[pace.Good] + pace.PerMinute) - _outlook.ValueOf(pace.Good, _paces[pace.Good]);
            _paces[pace.Good] += pace.PerMinute;
        }
    }

    /// <summary>Gives out <paramref name="workers"/>, by the number of their Side, where they add most.</summary>
    public void Fill(ReadOnlySpan<int> workers)
    {
        Span<int> left = stackalloc int[workers.Length];
        workers.CopyTo(left);
        while (true)
        {
            int best = -1;
            double most = 0d;
            for (int i = 0; i < Jobs.Count; i++)
            {
                Job job = Jobs[i];
                if (_hands[i] >= job.Most || (!job.RunsItself && left[(int)job.Side] <= 0))
                {
                    continue;
                }

                double gain = NextGainOf(i);
                if (gain > most)
                {
                    (best, most) = (i, gain);
                }
            }

            if (best < 0)
            {
                LastHand = 0d;
                return;
            }

            Add(best, 1);
            if (!Jobs[best].RunsItself)
            {
                left[(int)Jobs[best].Side]--;
                LastHand = most;
                if (left.IndexOfAnyExcept(0) < 0)
                {
                    RunTheRest();
                    return;
                }
            }
        }
    }

    /// <summary>What <paramref name="hands"/> more, or fewer when below zero, at <paramref name="job"/> add a minute.</summary>
    public double GainOf(Job job, int hands)
    {
        double gain = -(job.Freight + job.Toll) * hands;
        foreach (Pace pace in job.Paces)
        {
            double now = _paces[pace.Good];
            gain += _outlook.ValueOf(pace.Good, now + (pace.PerMinute * hands)) - _outlook.ValueOf(pace.Good, now);
        }

        return gain;
    }

    /// <summary>Puts <paramref name="hands"/> more, or fewer when below zero, to the job at <paramref name="index"/>.</summary>
    public void Add(int index, int hands)
    {
        Job job = Jobs[index];
        Value += GainOf(job, hands);
        _changes++;
        foreach (Pace pace in job.Paces)
        {
            _changedAt[pace.Good] = _changes;
            _paces[pace.Good] += pace.PerMinute * hands;
        }

        _hands[index] += hands;
    }

    /// <summary>What one more adds at the job at <paramref name="index"/>, worked out anew only once the pace of one of its Goods has changed.</summary>
    private double NextGainOf(int index)
    {
        Job job = Jobs[index];
        bool isCurrent = _gainedAt[index] >= 0;
        foreach (Pace pace in job.Paces)
        {
            isCurrent &= _changedAt[pace.Good] <= _gainedAt[index];
        }

        if (!isCurrent)
        {
            _gains[index] = GainOf(job, 1);
            _gainedAt[index] = _changes;
        }

        return _gains[index];
    }

    /// <summary>Starts what needs nobody and is still worth it.</summary>
    private void RunTheRest()
    {
        for (int i = 0; i < Jobs.Count; i++)
        {
            if (Jobs[i].RunsItself && _hands[i] < Jobs[i].Most && GainOf(Jobs[i], 1) > 0d)
            {
                Add(i, 1);
            }
        }
    }
}
