using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>What makes technologies cheaper for a Side, and what forks close to it: its Breakthroughs, the deeds that count for the next ones, and Hearsay.</summary>
internal sealed partial class SideResearch
{
    private readonly int[] _prices = new int[tree.Technologies.Count];

    /// <summary>From which Sides it has heard of each technology, a bit for each.</summary>
    private readonly int[] _heardFrom = new int[tree.Technologies.Count];

    /// <summary>A counter for each technology whose Breakthrough is still of use to it; null for the others.</summary>
    private readonly DeedCounter?[] _counters = new DeedCounter?[tree.Technologies.Count];

    /// <summary>The kinds of deed that some counter waits for. No part of the state: it follows from the counters.</summary>
    private ulong _wanted;
    private ulong _broken;
    private ulong _closed;

    /// <summary>The technologies it has its Breakthrough for.</summary>
    public TechnologySet Broken => new(_broken);

    /// <summary>The ways of forks that are closed to it, as it has begun with the other. What needs one of them is out of its reach as well (<see cref="ResearchTree.OutOfReach"/>).</summary>
    public TechnologySet Closed => new(_closed);

    /// <summary>What it has watched of others lately, and not for long enough yet.</summary>
    public List<HearsayClock> Clocks { get; } = [];

    /// <summary>Which deed of each technology counts in this match, by its number there; null for none. Fixed when the match begins.</summary>
    public int?[] Deeds { get; private set; } = [];

    public DeedRecord? DeedOf(int technology) => Deeds[technology] is int deed ? tree[technology].Breakthrough[deed] : null;

    /// <summary>What was counted of <paramref name="of"/> for a deed of <paramref name="kind"/> is worth nothing any more.</summary>
    public void ForgetDeedOf(DeedKind kind, int of)
    {
        for (int number = 0; number < Deeds.Length; number++)
        {
            if (CounterOf(number) is DeedCounter counter && counter.Deed.Kind == kind)
            {
                counter.Forget(of);
            }
        }
    }

    public DeedCounter? CounterOf(int technology) => _counters[technology];

    public bool Wants(DeedKind kind) => (_wanted >> (int)kind & 1) != 0;

    /// <summary>The first deed of <paramref name="kind"/> that some counter waits for; null for none.</summary>
    public DeedRecord? WantedDeed(DeedKind kind) => Wants(kind) ? System.Array.Find(_counters, counter => counter?.Deed.Kind == kind)?.Deed : null;

    public int HeardFrom(int technology) => BitOperations.PopCount((uint)_heardFrom[technology]);

    public bool HasHeardFrom(int technology, SideId side) => (_heardFrom[technology] >> (int)side & 1) != 0;

    /// <summary>The Knowledge <paramref name="technology"/> takes this Side.</summary>
    public int PriceOf(int technology) => _prices[technology] > 0 ? _prices[technology] : tree[technology].Knowledge;

    public void StartCounting(int?[] deeds)
    {
        Deeds = deeds;
        KeepCounters();
    }

    /// <summary>It has its Breakthrough for <paramref name="technology"/>: of what is left to pay stay so many thousandths.</summary>
    public void BreakThrough(int technology, int perMille)
    {
        _broken = Broken.With(technology).Bits;
        Cheapen(technology, perMille, 1000);
        KeepCounters();
    }

    /// <summary>It has heard of <paramref name="technology"/> from <paramref name="from"/>. Each Side takes as much off the price it had at first, but never what is paid already.</summary>
    public void Hear(int technology, SideId from, int perMille)
    {
        int before = OffFor(technology, perMille);
        _heardFrom[technology] |= 1 << (int)from;
        _prices[technology] = SimMath.Max(LeastPriceOf(technology), PriceOf(technology) - OffFor(technology, perMille) + before);
        Clocks.RemoveAll(clock => clock.Technology == technology && clock.From == from);
    }

    public void Close(int technology)
    {
        _closed = Closed.With(technology).Bits;
        KeepCounters();
    }

    /// <summary>It has lost what it had of <paramref name="technology"/>, or all but a copy: what made it cheaper counts again for all that isn't paid any more. A loss makes nothing dearer.</summary>
    public void PriceAnew(int technology, ResearchRecord rules)
    {
        int before = PriceOf(technology);
        _prices[technology] = 0;
        if (rules.Hearsay is HearsayRecord hearsay)
        {
            _prices[technology] = SimMath.Max(LeastPriceOf(technology), PriceOf(technology) - OffFor(technology, hearsay.PerMille));
        }

        if (Broken.Contains(technology))
        {
            Cheapen(technology, rules.BreakthroughPerMille, 1000);
        }

        _prices[technology] = SimMath.Min(before, PriceOf(technology));
    }

    /// <summary>What all it has heard takes off the first price of <paramref name="technology"/>.</summary>
    private int OffFor(int technology, int perMille) => tree[technology].Knowledge * perMille * HeardFrom(technology) / 1000;

    /// <summary>What is paid for <paramref name="technology"/>, up to whole points: nothing makes it cheaper than that.</summary>
    private int LeastPriceOf(int technology) => SimMath.Max(1, (int)SimMath.Ceiling(SimMath.Min(StudyOf(technology)?.Knowledge ?? 0f, PriceOf(technology)) - 0.001));

    /// <summary>A counter only for what is still of use: no technology that it knows, that is closed to it, or that it has its Breakthrough for.</summary>
    private void KeepCounters()
    {
        TechnologySet over = Known.Or(Broken).Or(tree.OutOfReach(Closed, tree.All));
        _wanted = 0;
        for (int number = 0; number < Deeds.Length; number++)
        {
            _counters[number] = DeedOf(number) is DeedRecord deed && !over.Contains(number) ? _counters[number] ?? new DeedCounter(deed) : null;
            _wanted |= _counters[number] is DeedCounter counter ? 1ul << (int)counter.Deed.Kind : 0ul;
        }
    }

    /// <summary>Takes its part off what is left to pay, up to whole points.</summary>
    private void Cheapen(int technology, int perMille, int of)
    {
        double paid = SimMath.Min(StudyOf(technology)?.Knowledge ?? 0f, PriceOf(technology));
        _prices[technology] = SimMath.Max(1, (int)SimMath.Ceiling(paid + ((PriceOf(technology) - paid) * perMille / of) - 0.001));
    }

    private void WalkPrices(IStateWalker walker)
    {
        walker.Walk(ref _broken);
        walker.Walk(ref _closed);
        for (int number = 0; number < _prices.Length; number++)
        {
            walker.Walk(ref _heardFrom[number]);
            walker.Walk(ref _prices[number]);
        }

        int clocks = Clocks.Count;
        walker.Walk(ref clocks);
        if (walker.IsReading)
        {
            Clocks.Clear();
            Clocks.AddRange(new HearsayClock[clocks]);
            KeepCounters();
        }

        for (int i = 0; i < clocks; i++)
        {
            Clocks[i] = HearsayClock.Walk(walker, Clocks[i]);
        }

        foreach (DeedCounter? counter in _counters)
        {
            counter?.Walk(walker);
        }
    }
}
